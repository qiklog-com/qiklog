using System.Globalization;
using QikLog.Core;
using QikLog.Core.Tail;

namespace QikLog.Cli.Tail;

/// <summary>What the app has to do after a key or click.</summary>
internal abstract record ViewAction
{
    public sealed record Quit : ViewAction;

    public sealed record Copy(string Text) : ViewAction;

    public sealed record OpenUrl(string Url) : ViewAction;
}

/// <summary>A drawn screen: one entry per terminal row.</summary>
internal sealed record Frame(IReadOnlyList<string> Lines);

/// <summary>
/// The interactive tail: lines grouped into request cards that open and close, a detail
/// window, a filter and live follow. Pure: it takes lines, keys and clicks, and draws text,
/// so tests can drive it without a terminal. Grouping and headers come from
/// <see cref="TailGrouping"/>, the same code the web tail uses.
/// </summary>
internal sealed partial class TailView(LinkTarget target, Palette palette, Func<DateTimeOffset, DateTimeOffset>? toLocal = null)
{
    private const int MaxRows = 5000;
    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds(500);

    private readonly Func<DateTimeOffset, DateTimeOffset> _toLocal = toLocal ?? (t => t.ToLocalTime());
    private readonly Dictionary<string, bool> _toggled = new(StringComparer.Ordinal);
    private List<TailRow> _rows = [];
    private List<Item> _items = [];
    private long _nextKey;
    private string? _selected;
    private int _top;
    private bool _reveal;
    private int _unseen;
    private string _filter = "";
    private string? _typing;
    private Modal? _modal;
    private string? _flash;
    private (string Target, DateTimeOffset At)? _lastClick;
    private List<string?> _targets = [];
    private (int Left, int Top, int Width, int Height)? _box;

    public bool Following { get; private set; } = true;
    public FeedStatus Status { get; set; } = FeedStatus.Connecting;

    /// <summary>Show every folded SQL statement, stack trace and multi-line message (v or ctrl+o).</summary>
    public bool Verbose { get; private set; }

    public string? Selected => _selected;
    public int LineCount => _rows.Count;

    // ---- Lines in

    public void Apply(FeedEvent e)
    {
        switch (e)
        {
            case FeedEvent.Snapshot s:
                var (rows, added) = TailRows.Reconcile(_rows, s.Entries, () => _nextKey++);
                SetRows(rows, _rows.Count == 0 ? 0 : added);
                break;
            case FeedEvent.Pushed p:
                SetRows([.. _rows, new TailRow(_nextKey++, p.Entry)], 1);
                break;
            case FeedEvent.Status st:
                Status = st.Value;
                break;
        }
    }

    private void SetRows(List<TailRow> rows, int added)
    {
        _rows = rows.Count > MaxRows ? rows[^MaxRows..] : rows;
        Rebuild();
        if (!Following)
            _unseen += added;
    }

    private void Rebuild()
    {
        var was = IndexOfSelected();
        IEnumerable<TailRow> visible = _rows;
        if (_filter.Length > 0)
        {
            // A request stays whole when any of its lines matches.
            var keep = _rows.Where(Matches).Select(r => r.Trace).OfType<string>().ToHashSet(StringComparer.Ordinal);
            visible = _rows.Where(r => Matches(r) || (r.Trace is not null && keep.Contains(r.Trace)));
        }

        _items = TailGrouping.Build(Merge(visible), r => r.Trace)
            .Select(item => item switch
            {
                TailItem<TailRow>.Group g => Item.ForGroup(g.Trace, g.Rows),
                TailItem<TailRow>.Single s => Item.ForSingle(s.Row),
                _ => throw new InvalidOperationException()
            })
            .ToList();

        if (Following)
            _selected = _items.LastOrDefault()?.Key;
        else if (_items.All(i => i.Key != _selected))
            _selected = _items.Count == 0 ? null : _items[Math.Min(was, _items.Count - 1)].Key;
    }

    /// <summary>
    /// A log link stores a multi-line body as one line each, so an EF Core command and its SQL,
    /// or an exception and its frames, arrive as separate lines with the same time. They are put
    /// back together here so they fold as one message. Frames get back the indent .NET gives them.
    /// </summary>
    internal static IEnumerable<TailRow> Merge(IEnumerable<TailRow> rows)
    {
        TailRow? held = null;
        List<string>? parts = null;
        foreach (var row in rows)
        {
            if (held is not null && row.Trace == held.Trace && row.Entry.Timestamp == held.Entry.Timestamp
                && row.Entry.Level == held.Entry.Level)
            {
                var text = row.Entry.Message;
                parts!.Add(text.StartsWith("at ", StringComparison.Ordinal) ? "   " + text : text);
                continue;
            }

            if (held is not null)
                yield return Joined(held, parts!);
            held = row;
            parts = [row.Entry.Message];
        }

        if (held is not null)
            yield return Joined(held, parts!);

        static TailRow Joined(TailRow first, List<string> parts) =>
            parts.Count == 1 ? first : first with { Entry = first.Entry with { Message = string.Join('\n', parts) } };
    }

    private bool Matches(TailRow row) =>
        row.Entry.Message.Contains(_filter, StringComparison.OrdinalIgnoreCase)
        || (row.Trace?.Contains(_filter, StringComparison.OrdinalIgnoreCase) ?? false);

    private int IndexOfSelected() => Math.Max(0, _items.FindIndex(i => i.Key == _selected));

    private Item? SelectedItem => _items.FirstOrDefault(i => i.Key == _selected);

    private bool IsOpen(Item item) => _toggled.TryGetValue(item.Key, out var open) ? open : item.StartsOpen;

    // ---- Keys and clicks

    public ViewAction? Handle(InputEvent input, int width, int height, DateTimeOffset now)
    {
        _flash = null;
        if (input is InputEvent.Mouse mouse)
            return Click(mouse, width, height, now);
        var key = ((InputEvent.Key)input).Name;

        if (key == "ctrl+c")
            return new ViewAction.Quit();
        if (_typing is not null)
        {
            TypeFilter(key);
            return null;
        }

        if (_modal is not null)
            return ModalKey(key, height);

        switch (key)
        {
            case "q":
                return new ViewAction.Quit();
            case "up" or "k":
                Move(-1);
                break;
            case "down" or "j":
                Move(1);
                break;
            case "pgup" or "ctrl+b" or "ctrl+u":
                Move(-Math.Max(1, (height - 2) / 2));
                break;
            case "pgdn" or "ctrl+f" or "ctrl+d" :
                Move(Math.Max(1, (height - 2) / 2));
                break;
            case "home" or "g":
                Move(-_items.Count);
                break;
            case "end" or "G" or "f":
                Follow();
                break;
            case "enter" or "tab":
                Toggle(SelectedItem);
                break;
            case "right" or "l":
                SetOpen(SelectedItem, true);
                break;
            case "left" or "h":
                SetOpen(SelectedItem, false);
                break;
            case " " or "d":
                if (SelectedItem is { } item)
                    _modal = new Modal.Detail(item.Key);
                break;
            case "v" or "ctrl+o":
                Verbose = !Verbose;
                break;
            case "e":
                NextError(1);
                break;
            case "E":
                NextError(-1);
                break;
            case "/":
                _typing = _filter;
                break;
            case "esc":
                if (_filter.Length > 0)
                    SetFilter("");
                break;
            case "y" or "c":
                return CopySelected();
            case "o":
                return new ViewAction.OpenUrl(target.WebUrl);
            case "?":
                _modal = new Modal.Help();
                break;
        }

        return null;
    }

    public void Flash(string text) => _flash = text;

    private void TypeFilter(string key)
    {
        switch (key)
        {
            case "enter":
                _typing = null;
                break;
            case "esc":
                _typing = null;
                SetFilter("");
                break;
            case "backspace":
                _typing = _typing!.Length > 0 ? _typing[..^1] : "";
                SetFilter(_typing);
                break;
            default:
                // One typed character. Named keys (up, tab, ctrl+x) are longer.
                if (key.EnumerateRunes().Count() == 1 && Terminal.Clean(key) == key)
                {
                    _typing += key;
                    SetFilter(_typing!);
                }

                break;
        }
    }

    private void SetFilter(string filter)
    {
        _filter = filter;
        Rebuild();
        _reveal = true;
    }

    private ViewAction? ModalKey(string key, int height)
    {
        var page = Math.Max(1, height - 8);
        switch (_modal, key)
        {
            case (_, "esc" or "q" or " " or "enter" or "?"):
                _modal = null;
                break;
            case (Modal.Detail d, "up" or "k"):
                _modal = d with { Scroll = Math.Max(0, d.Scroll - 1) };
                break;
            case (Modal.Detail d, "down" or "j"):
                _modal = d with { Scroll = d.Scroll + 1 };
                break;
            case (Modal.Detail d, "pgup"):
                _modal = d with { Scroll = Math.Max(0, d.Scroll - page) };
                break;
            case (Modal.Detail d, "pgdn"):
                _modal = d with { Scroll = d.Scroll + page };
                break;
            case (Modal.Detail d, "home" or "g"):
                _modal = d with { Scroll = 0 };
                break;
            case (Modal.Detail d, "end" or "G"):
                _modal = d with { Scroll = int.MaxValue / 2 };
                break;
            case (Modal.Detail, "y" or "c"):
                return CopySelected();
        }

        return null;
    }

    private ViewAction? Click(InputEvent.Mouse mouse, int width, int height, DateTimeOffset now)
    {
        if (_modal is not null)
        {
            var inside = _box is { } b && mouse.X >= b.Left && mouse.X < b.Left + b.Width && mouse.Y >= b.Top && mouse.Y < b.Top + b.Height;
            switch (mouse.Kind)
            {
                case InputEvent.MouseKind.WheelUp or InputEvent.MouseKind.WheelDown:
                    if (_modal is Modal.Detail d)
                        _modal = d with { Scroll = Math.Max(0, d.Scroll + (mouse.Kind == InputEvent.MouseKind.WheelUp ? -3 : 3)) };
                    return null;
                default:
                    if (!inside || (_box is { } box && mouse.Y == box.Top && mouse.X >= box.Left + box.Width - 4))
                        _modal = null;
                    return null;
            }
        }

        switch (mouse.Kind)
        {
            case InputEvent.MouseKind.WheelUp:
                Scroll(-3);
                return null;
            case InputEvent.MouseKind.WheelDown:
                Scroll(3);
                return null;
        }

        if (mouse.Y == height - 1 && !Following && _unseen > 0)
        {
            Follow();
            return null;
        }

        var row = mouse.Y - 1;
        if (row < 0 || row >= _targets.Count || _targets[row] is not { } hit)
            return null;

        var header = hit.StartsWith('>');
        var key = header ? hit[1..] : hit;
        var item = _items.FirstOrDefault(i => i.Key == key);
        if (item is null)
            return null;

        var again = _lastClick is { } last && last.Target == key && now - last.At <= DoubleClick;
        _lastClick = (key, now);
        Select(key);
        if (again)
        {
            _lastClick = null;
            _modal = new Modal.Detail(key);
            return null;
        }

        if (header)
            Toggle(item);
        return null;
    }

    private void Select(string key)
    {
        _selected = key;
        if (key != _items.LastOrDefault()?.Key)
            Following = false;
        _reveal = true;
    }

    private void Move(int by)
    {
        if (_items.Count == 0)
            return;
        var at = Math.Clamp(IndexOfSelected() + by, 0, _items.Count - 1);
        _selected = _items[at].Key;
        _reveal = true;
        if (by < 0)
            Following = false;
        else if (at == _items.Count - 1)
            Follow();
    }

    private void Scroll(int by)
    {
        _top = Math.Max(0, _top + by);
        if (by < 0)
            Following = false;
        _reveal = false;
    }

    private void Follow()
    {
        Following = true;
        _unseen = 0;
        _selected = _items.LastOrDefault()?.Key;
        _reveal = true;
    }

    private void Toggle(Item? item)
    {
        if (item is { Foldable: true })
            SetOpen(item, !IsOpen(item));
    }

    private void SetOpen(Item? item, bool open)
    {
        if (item is not { Foldable: true })
            return;
        _toggled[item.Key] = open;
        _reveal = true;
    }

    private void NextError(int direction)
    {
        if (_items.Count == 0)
            return;
        var start = IndexOfSelected();
        for (var n = 1; n <= _items.Count; n++)
        {
            var at = ((start + direction * n) % _items.Count + _items.Count) % _items.Count;
            if (!_items[at].Failed)
                continue;
            _selected = _items[at].Key;
            Following = false;
            _reveal = true;
            return;
        }

        _flash = "no errors";
    }

    private ViewAction? CopySelected()
    {
        var key = _modal is Modal.Detail d ? d.Key : _selected;
        var item = _items.FirstOrDefault(i => i.Key == key);
        if (item is null)
            return null;
        var entries = item.Rows.Select(r => r.Entry).ToList();
        var text = item.Trace is { } trace
            ? TailGrouping.CopyText(trace, entries, t => Time(t, true))
            : $"{Time(entries[0].Timestamp, true)} {Level(entries[0].Level).PadRight(5)} {entries[0].Message}";
        return new ViewAction.Copy(text);
    }

    // ---- Drawing

    public Frame Render(int width, int height)
    {
        width = Math.Max(20, width);
        height = Math.Max(4, height);
        var bodyHeight = height - 2;

        var body = new List<StyledLine>();
        var headerAt = new Dictionary<string, (int Start, int End)>(StringComparer.Ordinal);
        foreach (var item in _items)
        {
            var start = body.Count;
            DrawItem(item, width, body);
            headerAt[item.Key] = (start, body.Count);
        }

        // Where the view starts.
        var maxTop = Math.Max(0, body.Count - bodyHeight);
        if (Following)
            _top = maxTop;
        else if (_reveal && _selected is not null && headerAt.TryGetValue(_selected, out var span))
        {
            if (span.Start < _top)
                _top = span.Start;
            else if (span.End > _top + bodyHeight)
                _top = Math.Min(span.Start, span.End - bodyHeight);
        }

        _top = Math.Clamp(_top, 0, maxTop);
        _reveal = false;

        var screen = new List<StyledLine> { TopBar(width) };
        _targets = [];
        for (var i = 0; i < bodyHeight; i++)
        {
            var line = _top + i < body.Count ? body[_top + i] : new StyledLine();
            screen.Add(line);
            _targets.Add(line.Target);
        }

        if (_items.Count == 0)
            Empty(screen, width, bodyHeight);
        screen.Add(BottomBar(width));

        var lines = screen.Select(l => l.Render(width)).ToList();
        _box = null;
        if (_modal is not null)
            DrawModal(screen, lines, width, height);
        return new Frame(lines);
    }

    private void DrawItem(Item item, int width, List<StyledLine> body)
    {
        var selected = item.Key == _selected;
        var open = item.Foldable && IsOpen(item);
        var pointer = selected ? "❯ " : "  ";
        var chevron = item.Foldable ? open ? "▾ " : "▸ " : "  ";

        if (item.Trace is not null)
        {
            var header = item.Header!;
            var line = new StyledLine { Target = ">" + item.Key }
                .Add(pointer, palette.Accent)
                .Add(chevron, item.Failed ? palette.Red : palette.Dim)
                .Add(Time(item.Rows[0].Entry.Timestamp, false), palette.Dim)
                .Add("  ")
                .Add(header.Title, selected ? palette.Bold : Style.None);
            if (header.Status is { } status)
                line.Add("  ").Add(status, StatusStyle(status, item.Failed));
            else if (item.Failed)
                line.Add("  ").Add("✖", palette.Red);
            if (header.DurationMs is { } ms)
                line.Add("  ").Add(Ms(ms), palette.Dim);
            line.AddRight(Count(item), palette.Dim, width);
            body.Add(line);

            if (!open)
                return;
            var first = true;
            foreach (var row in item.Rows)
            {
                DrawEntry(row.Entry, first ? "    ⎿ " : "      ", true, item.Key, body, width);
                first = false;
            }

            return;
        }

        var entry = item.Rows[0].Entry;
        var head = new StyledLine { Target = ">" + item.Key }
            .Add(pointer, palette.Accent)
            .Add(chevron, item.Failed ? palette.Red : palette.Dim)
            .Add(Time(entry.Timestamp, false), palette.Dim)
            .Add("  ");
        EntryLine(entry, head, open || Verbose, selected, width);
        body.Add(head);
        if (open || Verbose)
            Rest(entry, Terminal.WidthOf(head.Text) - Terminal.WidthOf(LogTokens.Split(entry.Message).First), item.Key, body);
    }

    private void DrawEntry(LogEntry entry, string indent, bool exact, string target, List<StyledLine> body, int width)
    {
        var line = new StyledLine { Target = target }
            .Add(indent, palette.Dim)
            .Add(Time(entry.Timestamp, exact), palette.Dim)
            .Add(" ");
        var showRest = Verbose || entry.Level >= Core.LogLevel.Error;
        EntryLine(entry, line, showRest, false, width);
        body.Add(line);
        if (showRest)
            Rest(entry, Terminal.WidthOf(line.Text) - Terminal.WidthOf(LogTokens.Split(entry.Message).First), target, body);
    }

    /// <summary>
    /// Lane, level mark and the message's first line. When the rest is folded, a short
    /// label says what is hidden, and it always fits: the message is cut to make room.
    /// A folded EF Core command shows its statement instead of "Executed DbCommand".
    /// </summary>
    private void EntryLine(LogEntry entry, StyledLine line, bool restShown, bool bold, int width)
    {
        var lane = TailGrouping.LaneOf(entry);
        line.Add(LaneTag(lane), LaneStyle(lane)).Add(" ");
        line.Add(LevelMark(entry.Level), LevelStyle(entry.Level));

        var (first, rest) = LogTokens.Split(entry.Message);
        var kind = LogTokens.KindOf(entry.Message);
        var suffix = "";
        if (rest is not null && !restShown)
        {
            if (kind == TextKind.Sql && TailGrouping.DurationOf(first) is { } ms && first.StartsWith("Executed", StringComparison.Ordinal))
            {
                var statement = rest.Split('\n');
                first = statement[0].Trim();
                suffix = $"{Ms(ms)}{(statement.Length > 1 ? $"  + {Plural(statement.Length - 1, "line")}" : "")}";
            }
            else
            {
                suffix = $"+ {LogTokens.FoldLabel(rest, kind)}";
            }
        }

        var room = width - line.Width - (suffix.Length > 0 ? suffix.Length + 2 : 0);
        var quiet = entry.Level <= Core.LogLevel.Debug;
        var used = 0;
        foreach (var token in LogTokens.Highlight(first, kind))
        {
            var text = Terminal.Fit(Terminal.Clean(token.Text), room - used);
            var cut = text.Length < Terminal.Clean(token.Text).Length;
            if (cut && text.Length > 0)
                text = Terminal.Fit(text, Math.Max(0, room - used - 1));
            var style = quiet ? palette.Dim : palette.Token(token.Kind);
            line.Add(text, bold && token.Kind == TokenKind.Text ? palette.Bold : style);
            used += Terminal.WidthOf(text);
            if (cut)
            {
                line.Add("…", palette.Dim);
                break;
            }
        }

        if (suffix.Length > 0)
            line.Add("  ").Add(suffix, palette.Dim);
    }

    private void Rest(LogEntry entry, int column, string target, List<StyledLine> body)
    {
        var (_, rest) = LogTokens.Split(entry.Message);
        if (rest is null)
            return;
        var kind = LogTokens.KindOf(entry.Message);
        foreach (var tokens in LogTokens.Lines(LogTokens.Highlight(rest, kind)))
        {
            var line = new StyledLine { Target = target }.Add(new string(' ', Math.Max(0, column)));
            foreach (var token in tokens)
                line.Add(token.Text, palette.Token(token.Kind));
            body.Add(line);
        }
    }

    private StyledLine TopBar(int width)
    {
        var line = new StyledLine().Add(" qik", palette.Bold).Add("log", palette.Accent).Add("  ").Add(target.Id, palette.Dim);
        if (_filter.Length > 0 || _typing is not null)
            line.Add("   / ", palette.Accent).Add(_typing ?? _filter).Add(_typing is not null ? "▏" : "", palette.Accent);

        var (dot, dotStyle, word) = Status switch
        {
            FeedStatus.Live => ("●", palette.Accent, "live"),
            FeedStatus.Polling => ("●", palette.Yellow, "polling"),
            FeedStatus.Connecting => ("○", palette.Dim, "connecting"),
            FeedStatus.Offline => ("●", palette.Red, "offline, retrying"),
            FeedStatus.Expired => ("●", palette.Red, "expired"),
            _ => ("●", palette.Red, "link not found")
        };
        var requests = _items.Count(i => i.Trace is not null);
        var counts = $"{Plural(_rows.Count, "line")}{(requests > 0 ? $" · {Plural(requests, "request")}" : "")}";
        var right = $"{counts}   ";
        var room = width - Terminal.WidthOf(line.Text) - Terminal.WidthOf(right) - word.Length - 5;
        if (room >= 0)
        {
            line.PadTo(width - Terminal.WidthOf(right) - word.Length - 3);
            line.Add(dot, dotStyle).Add(" ").Add(word, palette.Dim).Add("   ").Add(counts, palette.Dim);
        }

        return line;
    }

    private StyledLine BottomBar(int width)
    {
        var line = new StyledLine();
        if (_flash is not null)
            return line.Add(" ").Add(_flash, palette.Accent);
        if (_typing is not null)
            return line.Add(" type to filter · enter keep · esc clear", palette.Dim);
        if (!Following && _unseen > 0)
            line.Add(" ↓ ", palette.Accent).Add($"{Plural(_unseen, "new line")} · G to follow", palette.Accent).Add("   ");
        else
            line.Add(" ");

        var hints = _modal is Modal.Detail
            ? "↑↓ scroll · y copy · esc close"
            : _modal is not null
                ? "esc close"
                : "enter open · space details · / filter · ? keys · q quit";
        if (Terminal.WidthOf(line.Text) + hints.Length <= width)
            line.Add(hints, palette.Dim);
        return line;
    }

    private void Empty(List<StyledLine> screen, int width, int bodyHeight)
    {
        string[] text = Status switch
        {
            FeedStatus.Missing => ["This link does not exist.", "Check the address, or make a new one at qiklog.com."],
            FeedStatus.Expired => ["This link has expired.", "Links last 24 hours. Make a new one at qiklog.com."],
            FeedStatus.Connecting => ["Connecting…"],
            _ when _filter.Length > 0 => [$"Nothing matches \"{_filter}\".", "esc clears the filter."],
            _ => ["Waiting for the first line.", $"curl {target.WebUrl} -d \"it works\""]
        };
        var row = 1 + Math.Max(0, bodyHeight / 2 - text.Length);
        for (var i = 0; i < text.Length && row + i < screen.Count; i++)
        {
            var pad = Math.Max(0, (width - Terminal.WidthOf(text[i])) / 2);
            screen[row + i] = new StyledLine().Add(new string(' ', pad)).Add(text[i], i == 0 ? Style.None : palette.Dim);
        }
    }

    private void DrawModal(List<StyledLine> screen, List<string> lines, int width, int height)
    {
        var boxWidth = Math.Min(width - 4, 120);
        var inner = boxWidth - 4;
        var content = new List<StyledLine>();
        string title;
        string? subtitle = null;

        if (_modal is Modal.Help)
        {
            title = "Keys";
            foreach (var (keys, what) in HelpRows)
                content.Add(new StyledLine().Add(keys.PadRight(20), palette.Accent).Add(what));
            content.Add(new StyledLine());
            content.Add(new StyledLine().Add("Hold Option (macOS) or Shift to select text with the mouse.", palette.Dim));
        }
        else
        {
            var d = (Modal.Detail)_modal!;
            var item = _items.FirstOrDefault(i => i.Key == d.Key);
            if (item is null)
            {
                _modal = null;
                return;
            }

            if (item.Trace is { } trace)
            {
                var h = item.Header!;
                title = h.Title + (h.Status is null ? "" : $"  {h.Status}") + (h.DurationMs is { } ms ? $"  {Ms(ms)}" : "");
                subtitle = $"{trace} · {Plural(item.Rows.Count, "line")}";
            }
            else
            {
                title = $"{Level(item.Rows[0].Entry.Level)} · {Time(item.Rows[0].Entry.Timestamp, true)}";
            }

            DetailContent(item, inner, content);
        }

        var boxHeight = Math.Min(height - 2, content.Count + (subtitle is null ? 4 : 5));
        var visible = boxHeight - (subtitle is null ? 4 : 5);
        var scroll = 0;
        if (_modal is Modal.Detail det)
        {
            scroll = Math.Clamp(det.Scroll, 0, Math.Max(0, content.Count - visible));
            _modal = det with { Scroll = scroll };
        }

        var left = (width - boxWidth) / 2;
        var top = Math.Max(1, (height - boxHeight) / 2);
        _box = (left, top, boxWidth, boxHeight);

        var box = new List<StyledLine>();
        var titleText = Terminal.Fit(Terminal.Clean(title), boxWidth - 10);
        box.Add(new StyledLine().Add("╭─ ", palette.Dim).Add(titleText, palette.Bold).Add(" ")
            .Add(new string('─', Math.Max(0, boxWidth - 9 - Terminal.WidthOf(titleText))), palette.Dim).Add(" ✕ ", palette.Dim).Add("╮", palette.Dim));
        if (subtitle is not null)
            box.Add(Framed(new StyledLine().Add(subtitle, palette.Dim), inner));
        box.Add(Framed(new StyledLine(), inner));
        for (var i = 0; i < visible; i++)
            box.Add(Framed(scroll + i < content.Count ? content[scroll + i] : new StyledLine(), inner));
        var more = content.Count - scroll - visible;
        var foot = more > 0 ? $" {Plural(more, "more line")} ↓ " : "";
        box.Add(new StyledLine().Add("╰", palette.Dim).Add(new string('─', Math.Max(0, boxWidth - 2 - foot.Length)), palette.Dim)
            .Add(foot, palette.Dim).Add("╯", palette.Dim));

        // Everything behind the window is dimmed, and the window drawn over it.
        for (var y = 0; y < lines.Count; y++)
        {
            var behind = Terminal.Fit(Strip(lines[y]), width);
            if (y < top || y >= top + box.Count)
            {
                lines[y] = y == lines.Count - 1 ? lines[y] : Dimmed(behind);
                continue;
            }

            var leftPart = Terminal.Fit(behind, left);
            leftPart += new string(' ', left - Terminal.WidthOf(leftPart));
            lines[y] = Dimmed(leftPart) + box[y - top].Render(boxWidth);
        }

        string Dimmed(string text) => palette.Dim.IsNone || text.Length == 0 ? text : $"\e[{palette.Dim.Sgr}m{text}\e[0m";
    }

    private static readonly (string, string)[] HelpRows =
    [
        ("↑ ↓  j k", "move between lines and requests"),
        ("enter  click", "open or close a request"),
        ("space  2× click", "details: every line in full"),
        ("v  ctrl+o", "show all folded SQL and stack traces"),
        ("e  E", "next or previous error"),
        ("/", "filter by text or request ID"),
        ("G  end", "follow live lines"),
        ("y", "copy the request"),
        ("o", "open this link in the browser"),
        ("q", "quit")
    ];

    private void DetailContent(Item item, int inner, List<StyledLine> content)
    {
        var span = item.Trace is not null && item.Rows.Count > 1
            ? TailGrouping.Span(item.Rows.Select(r => r.Entry).ToList())
            : ((DateTimeOffset, DateTimeOffset)?)null;
        const int barWidth = 12;
        foreach (var row in item.Rows)
        {
            var entry = row.Entry;
            var line = new StyledLine().Add(Time(entry.Timestamp, true), palette.Dim).Add(" ");
            var lane = TailGrouping.LaneOf(entry);
            line.Add(LaneTag(lane), LaneStyle(lane)).Add(" ");
            if (span is { } s)
                line.Add(Bar(entry, s.Item1, s.Item2, barWidth), LaneStyle(lane)).Add(" ");
            line.Add(LevelMark(entry.Level), LevelStyle(entry.Level));
            var column = Terminal.WidthOf(line.Text);
            var kind = LogTokens.KindOf(entry.Message);
            var wrapped = Wrap(LogTokens.Lines(LogTokens.Highlight(entry.Message, kind)), Math.Max(10, inner - column));
            for (var i = 0; i < wrapped.Count; i++)
            {
                var target = i == 0 ? line : new StyledLine().Add(new string(' ', column));
                foreach (var token in wrapped[i])
                    target.Add(token.Text, entry.Level <= Core.LogLevel.Debug ? palette.Dim : palette.Token(token.Kind));
                content.Add(target);
            }

            if (entry.Properties is { Count: > 0 } props)
            {
                foreach (var (name, value) in props.Where(p => !string.Equals(p.Key, CorrelationId.PropertyName, StringComparison.OrdinalIgnoreCase)))
                    content.Add(new StyledLine().Add(new string(' ', column)).Add(name, palette.Cyan).Add("=", palette.Dim).Add(value, palette.Dim));
            }
        }
    }

    /// <summary>A small waterfall bar: where the line sits in its request.</summary>
    private static string Bar(LogEntry entry, DateTimeOffset start, DateTimeOffset end, int width)
    {
        var (left, size) = TailGrouping.Bar(entry, start, end);
        var from = (int)Math.Round(left / 100 * (width - 1));
        var cells = Math.Max(1, (int)Math.Round(size / 100 * width));
        cells = Math.Min(cells, width - from);
        var chars = new char[width];
        Array.Fill(chars, ' ');
        for (var i = from; i < from + cells; i++)
            chars[i] = size <= 0.01 ? '│' : '━';
        return new string(chars);
    }

    /// <summary>Cuts token lines to <paramref name="width"/> columns, carrying colours across the break.</summary>
    private static List<List<Token>> Wrap(List<List<Token>> lines, int width)
    {
        var result = new List<List<Token>>();
        foreach (var tokens in lines)
        {
            var current = new List<Token>();
            var used = 0;
            foreach (var token in tokens)
            {
                var text = Terminal.Clean(token.Text);
                while (text.Length > 0)
                {
                    var piece = Terminal.Fit(text, width - used);
                    if (piece.Length == 0)
                    {
                        if (used == 0)
                            piece = text[..1];
                        else
                        {
                            result.Add(current);
                            current = [];
                            used = 0;
                            continue;
                        }
                    }

                    current.Add(token with { Text = piece });
                    used += Terminal.WidthOf(piece);
                    text = text[piece.Length..];
                }
            }

            result.Add(current);
        }

        return result;
    }

    private StyledLine Framed(StyledLine content, int inner)
    {
        var line = new StyledLine().Add("│ ", palette.Dim).Append(content, inner);
        return line.PadTo(inner + 2).Add(" │", palette.Dim);
    }

    private string Time(DateTimeOffset at, bool exact) =>
        _toLocal(at).ToString(exact ? "HH:mm:ss.fff" : "HH:mm:ss", CultureInfo.InvariantCulture);

    private static string Ms(int ms) => ms >= 1000 ? $"{ms / 1000.0:0.0}s" : $"{ms}ms";

    private static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n.ToString("N0", CultureInfo.InvariantCulture)} {word}s";

    private static string Count(Item item)
    {
        var sql = item.Rows.Count(r => TailGrouping.LaneOf(r.Entry) == LineLane.Sql);
        var errors = item.Rows.Count(r => r.Entry.Level >= Core.LogLevel.Error);
        var text = Plural(item.Rows.Count, "line");
        if (sql > 0)
            text += $" · {sql} sql";
        if (errors > 0)
            text += $" · {Plural(errors, "error")}";
        return text + " ";
    }

    private static string Level(Core.LogLevel level) => LogLineFormatter.LevelLabel(level);

    private static string LaneTag(LineLane lane) => lane switch
    {
        LineLane.Browser => "web",
        LineLane.Sql => "sql",
        _ => "app"
    };

    private Style LaneStyle(LineLane lane) => lane switch
    {
        LineLane.Browser => palette.Blue,
        LineLane.Sql => palette.Magenta,
        _ => palette.Dim
    };

    /// <summary>Only warnings and errors get a mark; quiet levels are dimmed instead. Less to read.</summary>
    private static string LevelMark(Core.LogLevel level) => level switch
    {
        Core.LogLevel.Warning => "▲ ",
        Core.LogLevel.Error => "✖ ",
        Core.LogLevel.Critical => "✖ ",
        _ => ""
    };

    private Style LevelStyle(Core.LogLevel level) => level switch
    {
        Core.LogLevel.Warning => palette.Yellow,
        Core.LogLevel.Critical => palette.Red.With(palette.Bold),
        Core.LogLevel.Error => palette.Red,
        _ => Style.None
    };

    private Style StatusStyle(string status, bool failed)
    {
        if (failed)
            return palette.Red;
        if (status == "aborted")
            return palette.Dim;
        return status.Length == 3 && status[0] switch { '2' => true, _ => false } ? palette.Green
            : status.StartsWith('4') ? palette.Yellow
            : palette.Cyan;
    }

    private static string Strip(string ansi) => AnsiEscape().Replace(ansi, "");

    [System.Text.RegularExpressions.GeneratedRegex(@"\e\[[0-9;]*m")]
    private static partial System.Text.RegularExpressions.Regex AnsiEscape();

    private abstract record Modal
    {
        public sealed record Help : Modal;

        public sealed record Detail(string Key, int Scroll = 0) : Modal;
    }

    /// <summary>One row of the list: a request card, or a line that belongs to no request.</summary>
    private sealed record Item(string Key, string? Trace, IReadOnlyList<TailRow> Rows, RequestHeader? Header, bool Failed, bool Foldable)
    {
        /// <summary>Failed requests and error lines start open, as on the web.</summary>
        public bool StartsOpen => Failed;

        public static Item ForGroup(string trace, IReadOnlyList<TailRow> rows)
        {
            var entries = rows.Select(r => r.Entry).ToList();
            var header = TailGrouping.HeaderOf(entries);
            return new Item("r:" + trace, trace, rows, header, TailGrouping.Failed(entries, header), true);
        }

        public static Item ForSingle(TailRow row) =>
            new("l:" + row.Key, null, [row], null, row.Entry.Level >= Core.LogLevel.Error, row.Entry.Message.TrimEnd().Contains('\n'));
    }
}

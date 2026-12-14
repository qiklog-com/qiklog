using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Channels;
using QikLog.Core;

namespace QikLog.Cli.Tail;

internal sealed record TailOptions(int Lines, string? Correlation, bool Plain, bool Mouse);

/// <summary>
/// <c>qiklog tail LINK</c>: follows a log link in the terminal. In a terminal it is a full-screen
/// view with request cards; piped, or with <c>--plain</c>, it prints one line per log line.
/// </summary>
internal static class TailApp
{
    public static async Task<int> RunAsync(LinkTarget target, TailOptions options, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("qiklog-cli");
        var feed = new LinkFeed(target, options.Lines, options.Correlation, http);

        var interactive = !options.Plain && !Console.IsOutputRedirected && !Console.IsInputRedirected;
        return interactive
            ? await InteractiveAsync(target, feed, options, ct)
            : await PlainAsync(feed, Console.Out, Console.Error, ct);
    }

    /// <summary>One line per log line, for pipes and scripts: time, level, message and request ID.</summary>
    internal static async Task<int> PlainAsync(LinkFeed feed, TextWriter output, TextWriter error, CancellationToken ct)
    {
        var shown = new List<TailRow>();
        long next = 0;
        var code = 0;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var gate = new object();

        void Print(LogEntry entry)
        {
            var line = $"{entry.Timestamp.ToLocalTime():HH:mm:ss.fff} {LogLineFormatter.LevelLabel(entry.Level),-5} {entry.Message}";
            if (CorrelationId.Of(entry) is { } id)
                line += $"  [{id}]";
            output.WriteLine(line);
        }

        await feed.RunAsync(e =>
        {
            lock (gate)
            {
                switch (e)
                {
                    case FeedEvent.Snapshot s:
                        var known = shown.Select(r => r.Key).ToHashSet();
                        var (rows, _) = TailRows.Reconcile(shown, s.Entries, () => next++);
                        foreach (var row in rows.Where(r => !known.Contains(r.Key)))
                            Print(row.Entry);
                        shown = rows;
                        break;
                    case FeedEvent.Pushed p:
                        shown.Add(new TailRow(next++, p.Entry));
                        Print(p.Entry);
                        break;
                    case FeedEvent.Status { Value: FeedStatus.Missing }:
                        error.WriteLine("link not found");
                        code = 1;
                        stop.Cancel();
                        break;
                    case FeedEvent.Status { Value: FeedStatus.Expired }:
                        error.WriteLine("link expired");
                        code = 1;
                        stop.Cancel();
                        break;
                }

                output.Flush();
            }
        }, stop.Token);
        return code;
    }

    private static async Task<int> InteractiveAsync(LinkTarget target, LinkFeed feed, TailOptions options, CancellationToken ct)
    {
        var noColor = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));
        var colorTerm = Environment.GetEnvironmentVariable("COLORTERM") ?? "";
        var palette = noColor
            ? Palette.Mono()
            : Palette.Color(colorTerm.Contains("truecolor", StringComparison.OrdinalIgnoreCase) || colorTerm.Contains("24bit", StringComparison.OrdinalIgnoreCase));
        var view = new TailView(target, palette);

        var events = Channel.CreateUnbounded<object>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var feedTask = Task.Run(() => feed.RunAsync(e => events.Writer.TryWrite(e), stop.Token), CancellationToken.None);

        using var screen = Screen.Enter(options.Mouse);
        screen.StartInput(e => events.Writer.TryWrite(e));

        var code = 0;
        var (width, height) = screen.Size();
        IReadOnlyList<string> drawn = [];
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var size = screen.Size();
                var resized = size != (width, height);
                (width, height) = size;
                var frame = view.Render(width, height);
                drawn = screen.Draw(frame.Lines, resized ? [] : drawn);

                using var tick = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                tick.CancelAfter(TimeSpan.FromMilliseconds(250));
                try
                {
                    await events.Reader.WaitToReadAsync(tick.Token);
                }
                catch (OperationCanceledException)
                {
                    continue;
                }

                // Take everything waiting, then draw once.
                while (events.Reader.TryRead(out var e))
                {
                    switch (e)
                    {
                        case FeedEvent fe:
                            view.Apply(fe);
                            break;
                        case InputEvent input:
                            switch (view.Handle(input, width, height, DateTimeOffset.UtcNow))
                            {
                                case ViewAction.Quit:
                                    stop.Cancel();
                                    break;
                                case ViewAction.Copy copy:
                                    view.Flash(screen.Copy(copy.Text) ? "Copied" : "Could not reach the clipboard");
                                    break;
                                case ViewAction.OpenUrl open:
                                    view.Flash(OpenUrl(open.Url) ? $"Opened {open.Url}" : open.Url);
                                    break;
                            }

                            break;
                    }
                }
            }
        }
        finally
        {
            stop.Cancel();
            screen.Dispose();
        }

        try
        {
            await feedTask.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // closing
        }

        if (view.Status is FeedStatus.Missing or FeedStatus.Expired)
        {
            Console.Error.WriteLine(view.Status == FeedStatus.Missing ? "link not found" : "link expired");
            code = 1;
        }

        return code;
    }

    private static bool OpenUrl(string url)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            process?.WaitForExit(3000);
            RawMode.Reapply();
            return true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>
/// The terminal while the tail runs: the alternate screen, no cursor, keys read one at a
/// time, and mouse reports on. Everything is put back on dispose, on Ctrl+C and on exit.
/// </summary>
internal sealed class Screen : IDisposable
{
    private readonly Stream _out = Console.OpenStandardOutput();
    private readonly bool _mouse;
    private int _restored;

    private Screen(bool mouse) => _mouse = mouse;

    public static Screen Enter(bool mouse)
    {
        var screen = new Screen(mouse);
        RawMode.Enter();

        AppDomain.CurrentDomain.ProcessExit += (_, _) => screen.Dispose();
        // Alternate screen, hide the cursor, then mouse clicks and wheel (SGR reports).
        screen.Write("\e[?1049h\e[?25l\e[H\e[2J" + (mouse ? "\e[?1000h\e[?1006h" : ""));
        return screen;
    }

    public (int Width, int Height) Size()
    {
        try
        {
            return (Math.Max(20, Console.WindowWidth), Math.Max(4, Console.WindowHeight));
        }
        catch
        {
            return (80, 24);
        }
    }

    /// <summary>Writes the rows that changed since <paramref name="before"/>, in one synchronized update.</summary>
    public IReadOnlyList<string> Draw(IReadOnlyList<string> lines, IReadOnlyList<string> before)
    {
        var sb = new StringBuilder("\e[?2026h");
        if (before.Count != lines.Count)
            sb.Append("\e[H\e[2J");
        for (var y = 0; y < lines.Count; y++)
        {
            if (before.Count == lines.Count && before[y] == lines[y])
                continue;
            sb.Append("\e[").Append((y + 1).ToString(CultureInfo.InvariantCulture)).Append(";1H")
                .Append(lines[y]).Append("\e[0m\e[K");
        }

        sb.Append("\e[?2026l");
        Write(sb.ToString());
        return lines;
    }

    /// <summary>Reads keys on a background thread. Raw bytes on macOS and Linux, so mouse reports come through.</summary>
    public void StartInput(Action<InputEvent> onInput)
    {
        var thread = new Thread(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                while (true)
                {
                    var key = Console.ReadKey(intercept: true);
                    onInput(new InputEvent.Key(WindowsKey(key)));
                }
            }

            var parser = new InputParser();
            // Straight from file descriptor 0. Console.OpenStandardInput reads whole lines
            // through .NET's own line editor when stdin is a terminal, which echoes keys.
            using var stdin = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(0, ownsHandle: false), FileAccess.Read, 1);
            var buffer = new byte[512];
            while (true)
            {
                var n = stdin.Read(buffer, 0, buffer.Length);
                if (n <= 0)
                    return;
                foreach (var e in parser.Feed(buffer.AsSpan(0, n)))
                    onInput(e);
            }
        })
        { IsBackground = true, Name = "qiklog-tail-input" };
        thread.Start();
    }

    /// <summary>Puts text on the clipboard: pbcopy on macOS, and OSC 52 for terminals that take it.</summary>
    public bool Copy(string text)
    {
        Write($"\e]52;c;{Convert.ToBase64String(Encoding.UTF8.GetBytes(text))}\a");
        var tool = OperatingSystem.IsMacOS() ? "pbcopy" : OperatingSystem.IsWindows() ? "clip" : null;
        if (tool is null)
            return true;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(tool)
            {
                RedirectStandardInput = true,
                UseShellExecute = false
            });
            if (process is null)
                return false;
            process.StandardInput.Write(text);
            process.StandardInput.Close();
            process.WaitForExit(2000);
            RawMode.Reapply();
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _restored, 1) == 1)
            return;
        Write((_mouse ? "\e[?1006l\e[?1000l" : "") + "\e[0m\e[?25h\e[?1049l");
        RawMode.Leave();
    }

    private void Write(string text)
    {
        try
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            _out.Write(bytes, 0, bytes.Length);
            _out.Flush();
        }
        catch (IOException)
        {
            // terminal gone
        }
    }

    private static string WindowsKey(ConsoleKeyInfo key) => key.Key switch
    {
        ConsoleKey.UpArrow => "up",
        ConsoleKey.DownArrow => "down",
        ConsoleKey.LeftArrow => "left",
        ConsoleKey.RightArrow => "right",
        ConsoleKey.Enter => "enter",
        ConsoleKey.Escape => "esc",
        ConsoleKey.Tab => "tab",
        ConsoleKey.Backspace => "backspace",
        ConsoleKey.PageUp => "pgup",
        ConsoleKey.PageDown => "pgdn",
        ConsoleKey.Home => "home",
        ConsoleKey.End => "end",
        _ when (key.Modifiers & ConsoleModifiers.Control) != 0 && key.Key is >= ConsoleKey.A and <= ConsoleKey.Z
            => $"ctrl+{(char)('a' + (key.Key - ConsoleKey.A))}",
        _ => key.KeyChar.ToString()
    };
}

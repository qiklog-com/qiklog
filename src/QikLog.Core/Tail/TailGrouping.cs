using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using QikLog.Core;

namespace QikLog.Core.Tail;

/// <summary>Where a tail line most likely came from. Lines carry no origin, so it is read from the text.</summary>
public enum LineLane
{
    /// <summary>Anything else: the app's own ILogger or Serilog lines.</summary>
    Server,

    /// <summary>The browser script's request line, such as <c>GET /api/cart/1 200 74ms</c>.</summary>
    Browser,

    /// <summary>An EF Core command, or a message that is a SQL statement.</summary>
    Sql
}

/// <summary>One request's header: what the browser line (or the first line) says about it.</summary>
/// <param name="Title">Method and path, such as <c>GET /api/cart/1</c>, or the first line's text.</param>
/// <param name="Status">The status code or outcome (<c>failed</c>, <c>aborted</c>), when known.</param>
/// <param name="DurationMs">The request's duration, when known.</param>
public sealed record RequestHeader(string Title, string? Status, int? DurationMs);

/// <summary>A row in the grouped tail: one line without an ID, or every line of one request.</summary>
public abstract record TailItem<T>
{
    private TailItem()
    {
    }

    /// <summary>A line that belongs to no request.</summary>
    public sealed record Single(T Row) : TailItem<T>;

    /// <summary>All lines that share one correlation ID, in arrival order.</summary>
    public sealed record Group(string Trace, IReadOnlyList<T> Rows) : TailItem<T>;
}

/// <summary>
/// Groups tail lines by correlation ID and reads what the live tail's request cards show:
/// lanes, the header, failure, the waterfall bars and the text the copy button copies.
/// </summary>
public static partial class TailGrouping
{
    private const int ChipColors = 6;

    /// <summary>
    /// Folds rows that share a correlation ID into one group, placed where its first line
    /// arrived. Rows without an ID stay single rows in order.
    /// </summary>
    public static IReadOnlyList<TailItem<T>> Build<T>(IEnumerable<T> rows, Func<T, string?> traceOf)
    {
        var items = new List<TailItem<T>>();
        var groups = new Dictionary<string, (int Index, List<T> Rows)>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            var trace = traceOf(row);
            if (trace is null)
            {
                items.Add(new TailItem<T>.Single(row));
                continue;
            }

            if (groups.TryGetValue(trace, out var group))
            {
                group.Rows.Add(row);
                continue;
            }

            var list = new List<T> { row };
            groups[trace] = (items.Count, list);
            items.Add(new TailItem<T>.Group(trace, list));
        }

        return items;
    }

    /// <summary>The lane for a line, from its text and any Serilog <c>SourceContext</c>.</summary>
    public static LineLane LaneOf(LogEntry entry)
    {
        if (entry.Properties is { } props
            && props.TryGetValue("SourceContext", out var context)
            && context.StartsWith("Microsoft.EntityFrameworkCore.Database", StringComparison.Ordinal))
            return LineLane.Sql;

        var message = entry.Message.TrimStart();
        if (EfCommand().IsMatch(message) || SqlStatement().IsMatch(message))
            return LineLane.Sql;

        return BrowserRequest().IsMatch(message) ? LineLane.Browser : LineLane.Server;
    }

    /// <summary>Lower-case label for a lane, as the badge shows it.</summary>
    public static string LaneLabel(LineLane lane) => lane switch
    {
        LineLane.Browser => "browser",
        LineLane.Sql => "sql",
        _ => "server"
    };

    /// <summary>
    /// The request's header: the browser's request line when there is one, else any line
    /// in that shape, else the first line's first line of text.
    /// </summary>
    public static RequestHeader HeaderOf(IReadOnlyList<LogEntry> entries)
    {
        Match? found = null;
        foreach (var entry in entries)
        {
            var m = BrowserRequest().Match(entry.Message.Trim());
            if (m.Success)
            {
                found = m;
                break;
            }
        }

        if (found is { } request)
        {
            return new RequestHeader(
                $"{request.Groups["method"].Value} {request.Groups["path"].Value}",
                request.Groups["status"].Value,
                int.Parse(request.Groups["ms"].Value, CultureInfo.InvariantCulture));
        }

        var first = entries.Count == 0 ? "" : FirstLine(entries[0].Message);
        return new RequestHeader(first, null, null);
    }

    /// <summary>True when any line is an error, or the request ended in 5xx or never finished.</summary>
    public static bool Failed(IReadOnlyList<LogEntry> entries, RequestHeader header)
    {
        if (entries.Any(e => e.Level >= Core.LogLevel.Error))
            return true;

        return header.Status is { } status
               && (status is "failed" || (int.TryParse(status, out var code) && code >= 500));
    }

    /// <summary>
    /// Where a line's bar sits in its request, as percentages of the request's span.
    /// Lines that report a duration (EF Core commands, the request line) get a bar that
    /// ends when they were logged; others get a tick.
    /// </summary>
    public static (double Left, double Width) Bar(LogEntry entry, DateTimeOffset start, DateTimeOffset end)
    {
        var span = Math.Max(1, (end - start).TotalMilliseconds);
        var at = (entry.Timestamp - start).TotalMilliseconds;
        var took = DurationOf(entry.Message) ?? 0;
        var from = Math.Max(0, at - took);
        var left = Math.Clamp(from / span * 100, 0, 100);
        var width = Math.Clamp((at - from) / span * 100, 0, 100 - left);
        return (Math.Round(left, 1), Math.Round(width, 1));
    }

    /// <summary>The span the waterfall covers: the earliest line, and the latest line's time.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) Span(IReadOnlyList<LogEntry> entries)
    {
        var start = entries.Min(e => e.Timestamp - TimeSpan.FromMilliseconds(DurationOf(e.Message) ?? 0));
        var end = entries.Max(e => e.Timestamp);
        return (start, end);
    }

    /// <summary>How long a line says it took: <c>Executed DbCommand (31ms)</c> or a trailing <c>74ms</c>.</summary>
    public static int? DurationOf(string message)
    {
        var line = FirstLine(message);
        var m = EfCommand().Match(line);
        if (!m.Success)
            m = BrowserRequest().Match(line.Trim());
        return m.Success && int.TryParse(m.Groups["ms"].Value, CultureInfo.InvariantCulture, out var ms) ? ms : null;
    }

    /// <summary>
    /// Plain text for the clipboard: a header line, then one line per entry with its time,
    /// level, lane and full message.
    /// </summary>
    public static string CopyText(string trace, IReadOnlyList<LogEntry> entries, Func<DateTimeOffset, string> time)
    {
        var header = HeaderOf(entries);
        var sb = new StringBuilder();
        sb.Append(header.Title);
        if (header.Status is not null)
            sb.Append(" · ").Append(header.Status);
        if (header.DurationMs is { } ms)
            sb.Append(" · ").Append(ms.ToString(CultureInfo.InvariantCulture)).Append("ms");
        sb.Append(" · ").Append(trace).Append('\n');

        foreach (var entry in entries)
        {
            sb.Append(time(entry.Timestamp))
                .Append(' ')
                .Append(LevelText(entry.Level).PadRight(5))
                .Append(' ')
                .Append(LaneLabel(LaneOf(entry)).PadRight(7))
                .Append(' ')
                .Append(entry.Message)
                .Append('\n');
        }

        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Which of the chip colors (0 to 5) a request gets. The same ID always gets the same one.</summary>
    public static int ChipColor(string trace)
    {
        // Not string.GetHashCode: it changes per process, and a reconnect would recolor the chips.
        uint hash = 2166136261;
        foreach (var ch in trace)
            hash = (hash ^ ch) * 16777619;
        return (int)(hash % ChipColors);
    }

    /// <summary>The first line of a message.</summary>
    public static string FirstLine(string message)
    {
        var nl = message.IndexOf('\n');
        return (nl < 0 ? message : message[..nl]).TrimEnd('\r');
    }

    private static string LevelText(Core.LogLevel level) => level switch
    {
        Core.LogLevel.Warning => "WARN",
        Core.LogLevel.Critical => "CRIT",
        _ => level.ToString().ToUpperInvariant()
    };

    [GeneratedRegex(@"^(?:Executed|Failed executing) DbCommand \((?<ms>\d+)ms\)")]
    private static partial Regex EfCommand();

    [GeneratedRegex(@"^(?:SELECT|INSERT|UPDATE|DELETE|MERGE|WITH)\s", RegexOptions.IgnoreCase)]
    private static partial Regex SqlStatement();

    // The browser script's line: METHOD path status|failed|aborted Nms. Nothing else on the line.
    [GeneratedRegex(@"^(?<method>GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS) (?<path>\S+) (?<status>\d{1,3}|failed|aborted) (?<ms>\d+)ms$")]
    private static partial Regex BrowserRequest();
}

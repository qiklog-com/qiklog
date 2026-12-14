using QikLog.Core;

namespace QikLog.Cli.Tail;

/// <summary>A line on screen. The key stays with it while it is shown, so open cards stay open.</summary>
internal sealed record TailRow(long Key, LogEntry Entry)
{
    /// <summary>The request the line belongs to, when it has a CorrelationId.</summary>
    public string? Trace { get; } = CorrelationId.Of(Entry);
}

internal static class TailRows
{
    /// <summary>
    /// What to show after reading <paramref name="history"/>, and how many of those lines are new.
    /// The server's order wins, because lines sent at the same moment can be pushed out of order.
    /// Identical lines are matched one for one, so a repeated line is neither dropped nor doubled.
    /// Pushed lines carry more timestamp digits than stored ones, so times are compared in
    /// milliseconds. Same as the embed's reconcile in lines.ts.
    /// </summary>
    public static (List<TailRow> Rows, int Added) Reconcile(
        IReadOnlyList<TailRow> shown,
        IEnumerable<LogEntry> history,
        Func<long> newKey)
    {
        var known = new Dictionary<string, Queue<TailRow>>(StringComparer.Ordinal);
        foreach (var row in shown)
        {
            var id = Identity(row.Entry);
            if (!known.TryGetValue(id, out var same))
                known[id] = same = new Queue<TailRow>();
            same.Enqueue(row);
        }

        var added = 0;
        var rows = new List<TailRow>();
        foreach (var entry in history)
        {
            if (known.TryGetValue(Identity(entry), out var same) && same.Count > 0)
            {
                rows.Add(same.Dequeue());
                continue;
            }

            rows.Add(new TailRow(newKey(), entry));
            added++;
        }

        return (rows, added);
    }

    private static string Identity(LogEntry entry) =>
        $"{entry.Timestamp.ToUnixTimeMilliseconds()} {(int)entry.Level} {entry.Message}";
}

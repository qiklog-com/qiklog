namespace QikLog.Core;

/// <summary>
/// The ID that ties the lines of one request together, from browser to server to database.
/// Stored as an ordinary property on the line. See docs/specs/browser-trace.md.
/// </summary>
public static class CorrelationId
{
    /// <summary>Property name. The same one Serilog users already enrich with.</summary>
    public const string PropertyName = "CorrelationId";

    public const string HeaderName = "x-correlation-id";

    public const int MaxLength = 64;

    /// <summary>
    /// The trimmed ID, or null when it is not 1 to 64 characters from <c>A-Z a-z 0-9 . _ - :</c>.
    /// ULIDs, GUIDs, trace ids and ASP.NET request ids (<c>0HN8F4T2R5G1K:00000001</c>) all pass.
    /// </summary>
    public static string? Normalize(string? value)
    {
        var id = value?.Trim();
        if (id is not { Length: > 0 and <= MaxLength })
            return null;

        foreach (var ch in id)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('.' or '_' or '-' or ':'))
                return null;
        }

        return id;
    }

    /// <summary>The ID on a line, or null. Property names are matched without regard to case.</summary>
    public static string? Of(LogEntry entry)
    {
        if (entry.Properties is null)
            return null;

        foreach (var (name, value) in entry.Properties)
        {
            if (string.Equals(name, PropertyName, StringComparison.OrdinalIgnoreCase))
                return Normalize(value);
        }

        return null;
    }
}

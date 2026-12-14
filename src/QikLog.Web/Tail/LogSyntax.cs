using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace QikLog.Web.Tail;

/// <summary>What kind of text a log message holds, for highlighting.</summary>
public enum LogTextKind
{
    /// <summary>Ordinary text. Shown as is.</summary>
    Plain,

    /// <summary>An EF Core command or another SQL statement.</summary>
    Sql,

    /// <summary>An exception with <c>at ...</c> frames.</summary>
    StackTrace
}

/// <summary>
/// Highlights SQL and stack traces in tail lines. Log text is untrusted: every character
/// is HTML-encoded before it is wrapped in a span, so the result is safe to render as markup.
/// Output classes are the same tok-* classes the code samples use (colors in app.css).
/// </summary>
public static partial class LogSyntax
{
    private static readonly HashSet<string> SqlKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "FROM", "WHERE", "AND", "OR", "NOT", "NULL", "IS", "IN", "AS", "ON", "JOIN", "LEFT",
        "RIGHT", "INNER", "OUTER", "CROSS", "APPLY", "FULL", "ORDER", "BY", "GROUP", "HAVING", "LIMIT",
        "OFFSET", "FETCH", "NEXT", "ROWS", "ONLY", "TOP", "DISTINCT", "INSERT", "INTO", "VALUES",
        "UPDATE", "SET", "DELETE", "MERGE", "USING", "MATCHED", "RETURNING", "OUTPUT", "INSERTED",
        "DELETED", "WITH", "UNION", "ALL", "EXISTS", "CASE", "WHEN", "THEN", "ELSE", "END", "ASC",
        "DESC", "LIKE", "BETWEEN", "CAST", "COUNT", "COALESCE", "BEGIN", "COMMIT", "ROLLBACK",
        "CREATE", "TABLE", "ALTER", "DROP", "INDEX", "PRIMARY", "KEY", "FOREIGN", "REFERENCES",
        "DEFAULT", "TRUE", "FALSE"
    };

    /// <summary>The kind of text in <paramref name="message"/>.</summary>
    public static LogTextKind KindOf(string message)
    {
        if (StackFrame().IsMatch(message))
            return LogTextKind.StackTrace;

        var trimmed = message.TrimStart();
        return EfCommandStart().IsMatch(trimmed) || SqlStart().IsMatch(trimmed)
            ? LogTextKind.Sql
            : LogTextKind.Plain;
    }

    /// <summary>Encoded HTML for <paramref name="message"/>, highlighted for its kind.</summary>
    public static string Highlight(string message) => Highlight(message, KindOf(message));

    /// <summary>Encoded HTML for <paramref name="text"/>, highlighted as <paramref name="kind"/>.</summary>
    public static string Highlight(string text, LogTextKind kind) => kind switch
    {
        LogTextKind.Sql => HighlightSql(text),
        LogTextKind.StackTrace => HighlightStack(text),
        _ => WebUtility.HtmlEncode(text)
    };

    /// <summary>SQL: keywords, quoted names, strings, numbers, parameters and punctuation.</summary>
    public static string HighlightSql(string sql)
    {
        var sb = new StringBuilder(sql.Length * 3);
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];

            if (c is '\'' or '"' or '`' || (c == '[' && BracketName().IsMatch(sql[i..])))
            {
                var end = ReadQuoted(sql, i, c == '[' ? ']' : c);
                // 'text' is a value; "Name", `Name` and [Name] are identifiers.
                sb.Append(Span(c == '\'' ? "str" : "key", sql[i..end]));
                i = end;
                continue;
            }

            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                var end = sql.IndexOf('\n', i);
                end = end < 0 ? sql.Length : end;
                sb.Append(Span("punct", sql[i..end]));
                i = end;
                continue;
            }

            if (c is '@' or ':' or '$' && i + 1 < sql.Length && (char.IsAsciiLetter(sql[i + 1]) || sql[i + 1] == '_' || char.IsAsciiDigit(sql[i + 1])))
            {
                var end = i + 1;
                while (end < sql.Length && (char.IsAsciiLetterOrDigit(sql[end]) || sql[end] == '_'))
                    end++;
                sb.Append(Span("var", sql[i..end]));
                i = end;
                continue;
            }

            if (char.IsAsciiLetter(c) || c == '_')
            {
                var end = i + 1;
                while (end < sql.Length && (char.IsAsciiLetterOrDigit(sql[end]) || sql[end] == '_'))
                    end++;
                var word = sql[i..end];
                sb.Append(SqlKeywords.Contains(word) ? Span("kw", word) : WebUtility.HtmlEncode(word));
                i = end;
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                var end = i + 1;
                while (end < sql.Length && (char.IsAsciiDigit(sql[end]) || sql[end] == '.'))
                    end++;
                sb.Append(Span("num", sql[i..end]));
                i = end;
                continue;
            }

            sb.Append("(),;.=<>*+".Contains(c) ? Span("punct", c.ToString()) : WebUtility.HtmlEncode(c.ToString()));
            i++;
        }

        return sb.ToString();
    }

    /// <summary>A stack trace: the exception type, each frame's method, and its file and line.</summary>
    public static string HighlightStack(string text)
    {
        var sb = new StringBuilder(text.Length * 2);
        var lines = text.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            if (n > 0)
                sb.Append('\n');
            var line = lines[n].TrimEnd('\r');

            var frame = FrameLine().Match(line);
            if (frame.Success)
            {
                sb.Append(WebUtility.HtmlEncode(frame.Groups["indent"].Value))
                    .Append(Span("kw", "at"))
                    .Append(' ')
                    .Append(Span("type", frame.Groups["method"].Value));
                if (frame.Groups["file"].Success)
                {
                    sb.Append(' ').Append(Span("kw", "in")).Append(' ')
                        .Append(Span("url", frame.Groups["file"].Value))
                        .Append(Span("punct", ":line"))
                        .Append(' ')
                        .Append(Span("num", frame.Groups["line"].Value));
                }

                continue;
            }

            var exception = ExceptionLine().Match(line);
            if (exception.Success)
            {
                sb.Append(WebUtility.HtmlEncode(exception.Groups["lead"].Value))
                    .Append(Span("type", exception.Groups["type"].Value))
                    .Append(WebUtility.HtmlEncode(exception.Groups["rest"].Value));
                continue;
            }

            sb.Append(WebUtility.HtmlEncode(line));
        }

        return sb.ToString();
    }

    private static int ReadQuoted(string text, int i, char close)
    {
        var j = i + 1;
        while (j < text.Length)
        {
            if (text[j] == close)
            {
                // SQL escapes a quote by doubling it.
                if (j + 1 < text.Length && text[j + 1] == close && close != ']')
                {
                    j += 2;
                    continue;
                }

                return j + 1;
            }

            j++;
        }

        return text.Length;
    }

    private static string Span(string cls, string text) => $"<span class=\"tok-{cls}\">{WebUtility.HtmlEncode(text)}</span>";

    // [Name] in SQL Server SQL, not EF Core's "[Parameters=[...]" list.
    [GeneratedRegex(@"^\[[\w ]+\]")]
    private static partial Regex BracketName();

    [GeneratedRegex(@"^\s+at \S", RegexOptions.Multiline)]
    private static partial Regex StackFrame();

    [GeneratedRegex(@"^(?:Executed|Failed executing) DbCommand")]
    private static partial Regex EfCommandStart();

    [GeneratedRegex(@"^(?:SELECT|INSERT|UPDATE|DELETE|MERGE|WITH)\s", RegexOptions.IgnoreCase)]
    private static partial Regex SqlStart();

    [GeneratedRegex(@"^(?<indent>\s+)at (?<method>.+?)(?: in (?<file>.+):line (?<line>\d+))?$")]
    private static partial Regex FrameLine();

    [GeneratedRegex(@"^(?<lead>\s*(?:---> )?)(?<type>[A-Za-z_][\w.`]*(?:Exception|Error))(?<rest>(?::.*)?)$")]
    private static partial Regex ExceptionLine();
}

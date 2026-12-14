using System.Text.RegularExpressions;

namespace QikLog.Cli.Tail;

/// <summary>What kind of text a log message holds.</summary>
internal enum TextKind
{
    Plain,
    Sql,
    Stack
}

/// <summary>Token colours, named after the classes the web tail uses (tok-kw, tok-str, ...).</summary>
internal enum TokenKind
{
    Text,
    Keyword,
    String,
    Number,
    Variable,
    Punct,
    Type,
    Url,
    Name
}

internal readonly record struct Token(string Text, TokenKind Kind = TokenKind.Text);

/// <summary>
/// SQL and stack-trace highlighting for the terminal. The same rules as the web tail's
/// LogSyntax (src/QikLog.Web/Tail/LogSyntax.cs) and the embed's requests.ts, as tokens
/// instead of HTML. Keep the three in step.
/// </summary>
internal static partial class LogTokens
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

    public static TextKind KindOf(string message)
    {
        if (StackFrame().IsMatch(message))
            return TextKind.Stack;
        var trimmed = message.TrimStart();
        return EfCommandStart().IsMatch(trimmed) || SqlStart().IsMatch(trimmed) ? TextKind.Sql : TextKind.Plain;
    }

    public static IReadOnlyList<Token> Highlight(string text, TextKind kind) => kind switch
    {
        TextKind.Sql => Sql(text),
        TextKind.Stack => Stack(text),
        _ => [new Token(text)]
    };

    /// <summary>What the fold says about the hidden part: <c>SQL</c>, <c>stack trace, 9 frames</c>, <c>3 more lines</c>.</summary>
    public static string FoldLabel(string rest, TextKind kind)
    {
        if (kind == TextKind.Sql)
            return "SQL";
        var lines = rest.Split('\n');
        if (kind == TextKind.Stack)
            return $"stack trace, {lines.Count(l => l.TrimStart().StartsWith("at ", StringComparison.Ordinal))} frames";
        return lines.Length == 1 ? "1 more line" : $"{lines.Length} more lines";
    }

    /// <summary>Splits a message into its first line and the rest (null when there is none).</summary>
    public static (string First, string? Remainder) Split(string message)
    {
        var nl = message.IndexOf('\n');
        if (nl < 0)
            return (message.TrimEnd('\r'), null);
        var rest = message[(nl + 1)..].TrimEnd();
        return (message[..nl].TrimEnd('\r'), rest.Length == 0 ? null : rest);
    }

    public static IReadOnlyList<Token> Sql(string sql)
    {
        var out_ = new List<Token>();
        void Plain(string text)
        {
            if (out_.Count > 0 && out_[^1].Kind == TokenKind.Text)
                out_[^1] = new Token(out_[^1].Text + text);
            else
                out_.Add(new Token(text));
        }

        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (c is '\'' or '"' or '`' || (c == '[' && BracketName().IsMatch(sql[i..])))
            {
                var end = ReadQuoted(sql, i, c == '[' ? ']' : c);
                out_.Add(new Token(sql[i..end], c == '\'' ? TokenKind.String : TokenKind.Name));
                i = end;
                continue;
            }

            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                var end = sql.IndexOf('\n', i);
                end = end < 0 ? sql.Length : end;
                out_.Add(new Token(sql[i..end], TokenKind.Punct));
                i = end;
                continue;
            }

            if (c is '@' or ':' or '$' && i + 1 < sql.Length && IsWord(sql[i + 1]))
            {
                var end = i + 1;
                while (end < sql.Length && IsWord(sql[end]))
                    end++;
                out_.Add(new Token(sql[i..end], TokenKind.Variable));
                i = end;
                continue;
            }

            if (char.IsAsciiLetter(c) || c == '_')
            {
                var end = i + 1;
                while (end < sql.Length && IsWord(sql[end]))
                    end++;
                var word = sql[i..end];
                if (SqlKeywords.Contains(word))
                    out_.Add(new Token(word, TokenKind.Keyword));
                else
                    Plain(word);
                i = end;
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                var end = i + 1;
                while (end < sql.Length && (char.IsAsciiDigit(sql[end]) || sql[end] == '.'))
                    end++;
                out_.Add(new Token(sql[i..end], TokenKind.Number));
                i = end;
                continue;
            }

            if ("(),;.=<>*+".Contains(c))
                out_.Add(new Token(c.ToString(), TokenKind.Punct));
            else
                Plain(c.ToString());
            i++;
        }

        return out_;
    }

    public static IReadOnlyList<Token> Stack(string text)
    {
        var out_ = new List<Token>();
        var lines = text.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            if (n > 0)
                out_.Add(new Token("\n"));
            var line = lines[n].TrimEnd('\r');
            var frame = FrameLine().Match(line);
            if (frame.Success)
            {
                out_.Add(new Token(frame.Groups["indent"].Value));
                out_.Add(new Token("at", TokenKind.Keyword));
                out_.Add(new Token(" "));
                out_.Add(new Token(frame.Groups["method"].Value, TokenKind.Type));
                if (frame.Groups["file"].Success)
                {
                    out_.Add(new Token(" "));
                    out_.Add(new Token("in", TokenKind.Keyword));
                    out_.Add(new Token(" "));
                    out_.Add(new Token(frame.Groups["file"].Value, TokenKind.Url));
                    out_.Add(new Token(":line", TokenKind.Punct));
                    out_.Add(new Token(" "));
                    out_.Add(new Token(frame.Groups["line"].Value, TokenKind.Number));
                }

                continue;
            }

            var exception = ExceptionLine().Match(line);
            if (exception.Success)
            {
                out_.Add(new Token(exception.Groups["lead"].Value));
                out_.Add(new Token(exception.Groups["type"].Value, TokenKind.Type));
                out_.Add(new Token(exception.Groups["rest"].Value));
                continue;
            }

            out_.Add(new Token(line));
        }

        return out_.Where(t => t.Text.Length > 0).ToList();
    }

    /// <summary>Tokens cut at line breaks, one list per line.</summary>
    public static List<List<Token>> Lines(IReadOnlyList<Token> tokens)
    {
        var lines = new List<List<Token>> { new() };
        foreach (var token in tokens)
        {
            var parts = token.Text.Split('\n');
            for (var p = 0; p < parts.Length; p++)
            {
                if (p > 0)
                    lines.Add([]);
                if (parts[p].Length > 0)
                    lines[^1].Add(token with { Text = parts[p].TrimEnd('\r') });
            }
        }

        return lines;
    }

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private static int ReadQuoted(string text, int i, char close)
    {
        var j = i + 1;
        while (j < text.Length)
        {
            if (text[j] == close)
            {
                // SQL escapes a quote by doubling it.
                if (close != ']' && j + 1 < text.Length && text[j + 1] == close)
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

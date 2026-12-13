using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace QikLog.Web.Demo;

/// <summary>Language of a code sample shown in the app.</summary>
public enum CodeLanguage
{
    /// <summary>curl and other shell commands.</summary>
    Curl,

    /// <summary>C#.</summary>
    CSharp,

    /// <summary>JavaScript.</summary>
    JavaScript
}

/// <summary>
/// Port of <c>www/src/lib/highlight.ts</c>: a tiny highlighter for the short, fixed-shape code
/// samples in the app. Visitor text is spliced into those samples, so every token is
/// HTML-encoded before it is wrapped in a span; the result is safe to render as markup.
/// Output classes: tok-cmd, tok-flag, tok-url, tok-str, tok-key, tok-kw, tok-type,
/// tok-num, tok-punct, tok-var (colors in wwwroot/app.css).
/// </summary>
public static partial class CodeHighlighter
{
    private static readonly HashSet<string> CSharpKeywords =
        ["using", "var", "new", "await", "true", "false", "null"];

    private static readonly HashSet<string> JavaScriptKeywords =
        ["await", "const", "let", "new", "true", "false", "null", "function", "return"];

    /// <summary>The language for a code-deck tab.</summary>
    public static CodeLanguage For(DemoCodeTab tab) => tab switch
    {
        DemoCodeTab.CSharp => CodeLanguage.CSharp,
        DemoCodeTab.JavaScript => CodeLanguage.JavaScript,
        _ => CodeLanguage.Curl
    };

    /// <summary>Returns HTML for <paramref name="code"/> with every token encoded and wrapped.</summary>
    public static string Highlight(string code, CodeLanguage lang)
    {
        var keywords = lang switch
        {
            CodeLanguage.CSharp => CSharpKeywords,
            CodeLanguage.JavaScript => JavaScriptKeywords,
            _ => []
        };
        var out_ = new StringBuilder(code.Length * 3);
        var i = 0;
        var atLineStart = true;

        while (i < code.Length)
        {
            var c = code[i];

            if (c == '\n')
            {
                out_.Append('\n');
                i++;
                atLineStart = true;
                continue;
            }

            if (c is ' ' or '\t')
            {
                out_.Append(c);
                i++;
                continue;
            }

            // Strings. curl's single-quoted -d body is JSON: highlight inside it.
            if (c is '"' or '\'' or '`')
            {
                var end = ReadString(code, i);
                var text = code[i..end];
                if (lang == CodeLanguage.Curl && c == '\'' && JsonBodyStart().IsMatch(text))
                {
                    var closed = text.Length > 1 && text.EndsWith('\'');
                    out_.Append(Span("str", "'"));
                    out_.Append(HighlightJson(closed ? text[1..^1] : text[1..]));
                    if (closed)
                        out_.Append(Span("str", "'"));
                }
                else
                {
                    var isKey = lang == CodeLanguage.JavaScript && FollowedByColon().IsMatch(code[end..]);
                    out_.Append(Span(isKey ? "key" : "str", text));
                }

                i = end;
                atLineStart = false;
                continue;
            }

            Match m;
            if (lang == CodeLanguage.Curl && (m = ShellVariable().Match(code, i)).Success && m.Index == i)
            {
                Take(out_, "var", m.Value, ref i, ref atLineStart);
                continue;
            }

            if ((m = Url().Match(code, i)).Success && m.Index == i)
            {
                Take(out_, "url", m.Value, ref i, ref atLineStart);
                continue;
            }

            if (lang == CodeLanguage.Curl && (m = Flag().Match(code, i)).Success && m.Index == i)
            {
                Take(out_, "flag", m.Value, ref i, ref atLineStart);
                continue;
            }

            if ((m = Word().Match(code, i)).Success && m.Index == i)
            {
                var word = m.Value;
                var next = code[(i + word.Length)..];
                string? cls = null;
                if (lang == CodeLanguage.Curl && atLineStart && word == "curl") cls = "cmd";
                else if (keywords.Contains(word)) cls = "kw";
                else if (lang == CodeLanguage.JavaScript && FollowedByColon().IsMatch(next)) cls = "key";
                else if (lang == CodeLanguage.CSharp && FollowedByAssign().IsMatch(next) && char.IsLower(word[0])) cls = "key";
                else if (lang == CodeLanguage.CSharp && char.IsUpper(word[0])) cls = "type";
                else if (FollowedByParen().IsMatch(next)) cls = "cmd";
                out_.Append(cls is null ? Encode(word) : Span(cls, word));
                i += word.Length;
                atLineStart = false;
                continue;
            }

            if ((m = Number().Match(code, i)).Success && m.Index == i)
            {
                Take(out_, "num", m.Value, ref i, ref atLineStart);
                continue;
            }

            out_.Append("{}()[];,.=:<>\\".Contains(c) ? Span("punct", c.ToString()) : Encode(c.ToString()));
            i++;
            atLineStart = false;
        }

        return out_.ToString();
    }

    private static void Take(StringBuilder sb, string cls, string text, ref int i, ref bool atLineStart)
    {
        sb.Append(Span(cls, text));
        i += text.Length;
        atLineStart = false;
    }

    /// <summary>Highlights a JSON fragment (curl's -d body): keys vs values.</summary>
    private static string HighlightJson(string json)
    {
        var sb = new StringBuilder();
        var i = 0;
        while (i < json.Length)
        {
            var c = json[i];
            if (c == '"')
            {
                var end = ReadString(json, i);
                sb.Append(Span(FollowedByColon().IsMatch(json[end..]) ? "key" : "str", json[i..end]));
                i = end;
            }
            else if ("{}[],:".Contains(c))
            {
                sb.Append(Span("punct", c.ToString()));
                i++;
            }
            else if (JsonNumber().Match(json, i) is { Success: true } n && n.Index == i)
            {
                sb.Append(Span("num", n.Value));
                i += n.Length;
            }
            else
            {
                sb.Append(Encode(c.ToString()));
                i++;
            }
        }

        return sb.ToString();
    }

    /// <summary>Reads a quoted string starting at <paramref name="i"/> (handles backslash escapes). Returns the exclusive end.</summary>
    private static int ReadString(string code, int i)
    {
        var quote = code[i];
        var j = i + 1;
        while (j < code.Length && code[j] != quote)
            j += code[j] == '\\' && j + 1 < code.Length ? 2 : 1;
        return Math.Min(j + 1, code.Length);
    }

    private static string Span(string cls, string text) => $"<span class=\"tok-{cls}\">{Encode(text)}</span>";

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    [GeneratedRegex(@"^'\s*[{\[]")]
    private static partial Regex JsonBodyStart();

    [GeneratedRegex(@"^\s*:")]
    private static partial Regex FollowedByColon();

    [GeneratedRegex(@"^\s*=(?!=)")]
    private static partial Regex FollowedByAssign();

    [GeneratedRegex(@"^\s*\(")]
    private static partial Regex FollowedByParen();

    [GeneratedRegex(@"\G\$[A-Za-z_][A-Za-z0-9_]*")]
    private static partial Regex ShellVariable();

    [GeneratedRegex(@"\Ghttps?://[^\s""'`\\]+")]
    private static partial Regex Url();

    [GeneratedRegex(@"\G--?[A-Za-z][A-Za-z-]*")]
    private static partial Regex Flag();

    [GeneratedRegex(@"\G[A-Za-z_][A-Za-z0-9_]*")]
    private static partial Regex Word();

    [GeneratedRegex(@"\G\d+(\.\d+)?")]
    private static partial Regex Number();

    [GeneratedRegex(@"\G-?\d+(\.\d+)?")]
    private static partial Regex JsonNumber();
}

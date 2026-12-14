using System.Globalization;
using System.Text;

namespace QikLog.Cli.Tail;

/// <summary>
/// A colour or text effect, as the SGR parameters that turn it on (<c>1</c> bold, <c>38;5;43</c> teal).
/// An empty style is the terminal's own colour.
/// </summary>
internal readonly record struct Style(string Sgr)
{
    public static readonly Style None = new("");

    public bool IsNone => string.IsNullOrEmpty(Sgr);

    /// <summary>Both effects at once.</summary>
    public Style With(Style other) =>
        IsNone ? other : other.IsNone ? this : new Style($"{Sgr};{other.Sgr}");
}

/// <summary>The few colours the tail uses. Built once, for a terminal that can show colour or not.</summary>
internal sealed class Palette
{
    public Style Accent { get; private init; }
    public Style Dim { get; private init; }
    public Style Bold { get; private init; }
    public Style Inverse { get; private init; }
    public Style Red { get; private init; }
    public Style Yellow { get; private init; }
    public Style Green { get; private init; }
    public Style Cyan { get; private init; }
    public Style Blue { get; private init; }
    public Style Magenta { get; private init; }

    /// <summary>Colours for SQL and stack-trace tokens, by the class names LogSyntax uses.</summary>
    public Style Token(TokenKind kind) => kind switch
    {
        TokenKind.Keyword => Magenta,
        TokenKind.String => Green,
        TokenKind.Number => Yellow,
        TokenKind.Variable => Cyan,
        TokenKind.Punct => Dim,
        TokenKind.Type => Blue,
        TokenKind.Url => Dim,
        TokenKind.Name => Cyan,
        _ => Style.None
    };

    /// <summary>Colour, when the terminal has it. Truecolor only when it says so.</summary>
    public static Palette Color(bool trueColor) => new()
    {
        // QikLog teal, #2dd4bf. 256-colour 43 is the closest cube colour.
        Accent = new Style(trueColor ? "38;2;45;212;191" : "38;5;43"),
        Dim = new Style("2"),
        Bold = new Style("1"),
        Inverse = new Style("7"),
        Red = new Style("31"),
        Yellow = new Style("33"),
        Green = new Style("32"),
        Cyan = new Style("36"),
        Blue = new Style("34"),
        Magenta = new Style("35")
    };

    /// <summary>For NO_COLOR: bold, dim and inverse only.</summary>
    public static Palette Mono() => new()
    {
        Accent = new Style("1"),
        Dim = new Style("2"),
        Bold = new Style("1"),
        Inverse = new Style("7"),
        Red = new Style("1"),
        Yellow = Style.None,
        Green = Style.None,
        Cyan = Style.None,
        Blue = Style.None,
        Magenta = Style.None
    };

    /// <summary>No escape codes at all. Tests use it to read the text.</summary>
    public static Palette Plain() => new()
    {
        Accent = Style.None, Dim = Style.None, Bold = Style.None, Inverse = Style.None, Red = Style.None,
        Yellow = Style.None, Green = Style.None, Cyan = Style.None, Blue = Style.None, Magenta = Style.None
    };
}

/// <summary>
/// One screen line made of styled runs. Text is cleaned as it is added: log lines are
/// untrusted, and an escape code in one must never reach the terminal.
/// </summary>
internal sealed class StyledLine
{
    private readonly List<(string Text, Style Style)> _runs = [];

    public int Width { get; private set; }

    /// <summary>Hit target for the mouse: what a click on this line acts on.</summary>
    public string? Target { get; init; }

    public StyledLine Add(string text, Style style = default)
    {
        var clean = Terminal.Clean(text);
        if (clean.Length == 0)
            return this;
        _runs.Add((clean, style));
        Width += Terminal.WidthOf(clean);
        return this;
    }

    /// <summary>Adds another line's runs, cut to <paramref name="columns"/>.</summary>
    public StyledLine Append(StyledLine other, int columns)
    {
        var used = 0;
        foreach (var (text, style) in other._runs)
        {
            var piece = Terminal.Fit(text, columns - used);
            if (piece.Length == 0)
                break;
            Add(piece, style);
            used += Terminal.WidthOf(piece);
        }

        return this;
    }

    /// <summary>Spaces up to <paramref name="column"/>, when the line is shorter.</summary>
    public StyledLine PadTo(int column)
    {
        if (Width < column)
            Add(new string(' ', column - Width));
        return this;
    }

    /// <summary>Puts <paramref name="text"/> at the right edge, when it fits after at least two spaces.</summary>
    public StyledLine AddRight(string text, Style style, int width)
    {
        var w = Terminal.WidthOf(Terminal.Clean(text));
        if (Width + 2 + w > width)
            return this;
        PadTo(width - w);
        return Add(text, style);
    }

    /// <summary>The plain text, for tests and copying.</summary>
    public string Text => string.Concat(_runs.Select(r => r.Text));

    /// <summary>The line with escape codes, cut to <paramref name="width"/> columns with an ellipsis.</summary>
    public string Render(int width, Style background = default)
    {
        var sb = new StringBuilder();
        var used = 0;
        var cut = Width > width;
        var room = cut ? Math.Max(0, width - 1) : width;
        foreach (var (text, style) in _runs)
        {
            if (used >= room)
                break;
            var piece = Terminal.Fit(text, room - used);
            used += Terminal.WidthOf(piece);
            Append(sb, piece, background.With(style));
        }

        if (cut && width > 0)
        {
            Append(sb, "…", background);
            used++;
        }

        if (!background.IsNone && used < width)
            Append(sb, new string(' ', width - used), background);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, string text, Style style)
    {
        if (text.Length == 0)
            return;
        if (style.IsNone)
        {
            sb.Append(text);
            return;
        }

        sb.Append("\e[").Append(style.Sgr).Append('m').Append(text).Append("\e[0m");
    }
}

/// <summary>Text measuring and cleaning for a monospace terminal.</summary>
internal static class Terminal
{
    /// <summary>
    /// Tabs become spaces. Every other control character, escape included, becomes
    /// a visible placeholder, so a log line cannot move the cursor or change colours.
    /// </summary>
    public static string Clean(string text)
    {
        StringBuilder? sb = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var bad = c < ' ' || c == '\x7f' || (c >= '\x80' && c < '\xa0');
            if (!bad)
            {
                sb?.Append(c);
                continue;
            }

            sb ??= new StringBuilder(text, 0, i, text.Length + 8);
            if (c == '\t')
                sb.Append("    ");
            else if (c is '\r' or '\n')
                sb.Append(' ');
            else
                sb.Append('·');
        }

        return sb?.ToString() ?? text;
    }

    /// <summary>Columns <paramref name="text"/> takes. Wide CJK and emoji take two, marks take none.</summary>
    public static int WidthOf(string text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
            width += WidthOf(rune);
        return width;
    }

    /// <summary>The longest start of <paramref name="text"/> that fits in <paramref name="columns"/>.</summary>
    public static string Fit(string text, int columns)
    {
        if (columns <= 0)
            return "";
        var used = 0;
        var end = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var w = WidthOf(rune);
            if (used + w > columns)
                break;
            used += w;
            end += rune.Utf16SequenceLength;
        }

        return text[..end];
    }

    private static int WidthOf(Rune rune)
    {
        var cat = Rune.GetUnicodeCategory(rune);
        if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
            return 0;
        var v = rune.Value;
        var wide = v is >= 0x1100 and <= 0x115F
            or >= 0x2E80 and <= 0xA4CF
            or >= 0xAC00 and <= 0xD7A3
            or >= 0xF900 and <= 0xFAFF
            or >= 0xFE30 and <= 0xFE4F
            or >= 0xFF00 and <= 0xFF60
            or >= 0xFFE0 and <= 0xFFE6
            or >= 0x1F300 and <= 0x1FAFF
            or >= 0x20000 and <= 0x3FFFD;
        return wide ? 2 : 1;
    }
}

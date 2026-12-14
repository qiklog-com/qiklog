using System.Text;

namespace QikLog.Cli.Tail;

internal abstract record InputEvent
{
    /// <summary>
    /// A key: <c>up</c>, <c>down</c>, <c>left</c>, <c>right</c>, <c>enter</c>, <c>esc</c>, <c>tab</c>,
    /// <c>backspace</c>, <c>pgup</c>, <c>pgdn</c>, <c>home</c>, <c>end</c>, <c>ctrl+x</c>, or the typed character.
    /// </summary>
    public sealed record Key(string Name) : InputEvent;

    public enum MouseKind
    {
        Press,
        WheelUp,
        WheelDown
    }

    /// <summary>A mouse event at a zero-based column and row.</summary>
    public sealed record Mouse(MouseKind Kind, int X, int Y) : InputEvent;
}

/// <summary>
/// Turns the bytes a terminal sends into keys and mouse events: plain characters (UTF-8),
/// control keys, CSI and SS3 sequences for arrows and paging, and SGR mouse reports
/// (<c>ESC [ &lt; b ; x ; y M</c>). A lone ESC is the Escape key.
/// </summary>
internal sealed class InputParser
{
    private readonly List<byte> _pending = [];

    /// <summary>Feeds bytes in. <paramref name="final"/> says no more are coming soon, so a lone ESC is a key.</summary>
    public IReadOnlyList<InputEvent> Feed(ReadOnlySpan<byte> bytes, bool final = true)
    {
        _pending.AddRange(bytes.ToArray());
        var events = new List<InputEvent>();
        var i = 0;
        while (i < _pending.Count)
        {
            var used = TryParse(i, final, events);
            if (used == 0)
                break;
            i += used;
        }

        _pending.RemoveRange(0, i);
        return events;
    }

    private int TryParse(int at, bool final, List<InputEvent> events)
    {
        var b = _pending[at];
        var left = _pending.Count - at;
        if (b == 0x1b)
        {
            if (left == 1)
            {
                if (!final)
                    return 0;
                events.Add(new InputEvent.Key("esc"));
                return 1;
            }

            var next = _pending[at + 1];
            if (next == '[')
                return Csi(at, final, events);
            if (next == 'O')
            {
                if (left < 3)
                    return final ? Esc(events) : 0;
                var name = (char)_pending[at + 2] switch
                {
                    'A' => "up", 'B' => "down", 'C' => "right", 'D' => "left", 'H' => "home", 'F' => "end",
                    _ => null
                };
                if (name is not null)
                    events.Add(new InputEvent.Key(name));
                return 3;
            }

            // Alt+key: read as the key itself.
            return Esc(events);
        }

        if (b is 13 or 10)
        {
            events.Add(new InputEvent.Key("enter"));
            return 1;
        }

        if (b == 9)
        {
            events.Add(new InputEvent.Key("tab"));
            return 1;
        }

        if (b is 127 or 8)
        {
            events.Add(new InputEvent.Key("backspace"));
            return 1;
        }

        if (b < 32)
        {
            events.Add(new InputEvent.Key($"ctrl+{(char)(b + 96)}"));
            return 1;
        }

        var length = b < 0x80 ? 1 : b >= 0xF0 ? 4 : b >= 0xE0 ? 3 : b >= 0xC0 ? 2 : 1;
        if (left < length)
            return final ? Skip(left) : 0;
        var text = Encoding.UTF8.GetString(_pending.GetRange(at, length).ToArray());
        events.Add(new InputEvent.Key(text));
        return length;

        int Skip(int n) => n;
    }

    private static int Esc(List<InputEvent> events)
    {
        events.Add(new InputEvent.Key("esc"));
        return 1;
    }

    private int Csi(int at, bool final, List<InputEvent> events)
    {
        // ESC [ params final-byte. Parameters are digits, ';', '<', '?'.
        var end = at + 2;
        while (end < _pending.Count && _pending[end] is >= 0x30 and <= 0x3F)
            end++;
        if (end >= _pending.Count)
        {
            if (!final)
                return 0;
            events.Add(new InputEvent.Key("esc"));
            return _pending.Count - at;
        }

        var parameters = Encoding.ASCII.GetString(_pending.GetRange(at + 2, end - at - 2).ToArray());
        var fin = (char)_pending[end];
        var used = end - at + 1;

        if (parameters.StartsWith('<') && fin is 'M' or 'm')
        {
            var parts = parameters[1..].Split(';');
            if (parts.Length == 3 && int.TryParse(parts[0], out var button)
                && int.TryParse(parts[1], out var x) && int.TryParse(parts[2], out var y))
            {
                // Releases and drags are not used.
                var motion = (button & 32) != 0;
                if (button is 64)
                    events.Add(new InputEvent.Mouse(InputEvent.MouseKind.WheelUp, x - 1, y - 1));
                else if (button is 65)
                    events.Add(new InputEvent.Mouse(InputEvent.MouseKind.WheelDown, x - 1, y - 1));
                else if (fin == 'M' && !motion && (button & 3) == 0)
                    events.Add(new InputEvent.Mouse(InputEvent.MouseKind.Press, x - 1, y - 1));
            }

            return used;
        }

        var name = fin switch
        {
            'A' => "up",
            'B' => "down",
            'C' => "right",
            'D' => "left",
            'H' => "home",
            'F' => "end",
            'Z' => "shift+tab",
            '~' => parameters.Split(';')[0] switch
            {
                "1" or "7" => "home",
                "4" or "8" => "end",
                "5" => "pgup",
                "6" => "pgdn",
                "3" => "delete",
                _ => null
            },
            _ => null
        };
        if (name is not null)
            events.Add(new InputEvent.Key(name));
        return used;
    }
}

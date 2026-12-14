using System.Runtime.InteropServices;

namespace QikLog.Cli.Tail;

/// <summary>
/// Puts the terminal in raw mode on macOS and Linux (no echo, no line buffering, Ctrl+C
/// as a key) by calling tcsetattr, and puts it back. Not an stty child process: .NET
/// resets the terminal around every child process it starts, which undid the change.
/// The termios layout and flag values differ between the two systems, so both are here.
/// </summary>
internal static class RawMode
{
    private const int StdIn = 0;
    private const int TcsaNow = 0;

    private static byte[]? _saved;

    public static bool Enter()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
            return false;
        var buffer = new byte[256];
        if (tcgetattr(StdIn, buffer) != 0)
            return false;
        _saved ??= (byte[])buffer.Clone();
        return Apply(buffer);
    }

    /// <summary>Raw mode again, after something else touched the terminal.</summary>
    public static void Reapply()
    {
        if (_saved is null)
            return;
        var buffer = (byte[])_saved.Clone();
        Apply(buffer);
    }

    public static void Leave()
    {
        if (_saved is { } saved)
            tcsetattr(StdIn, TcsaNow, saved);
    }

    private static bool Apply(byte[] t)
    {
        if (OperatingSystem.IsMacOS())
        {
            // tcflag_t is 64-bit: c_iflag @0, c_oflag @8, c_cflag @16, c_lflag @24, c_cc[20] @32.
            Clear(t, 0, 8, 0x200);                      // IXON
            Clear(t, 24, 8, 0x100 | 0x8 | 0x80 | 0x400); // ICANON ECHO ISIG IEXTEN
            t[32 + 16] = 1;                             // VMIN
            t[32 + 17] = 0;                             // VTIME
        }
        else
        {
            // tcflag_t is 32-bit: c_iflag @0, c_oflag @4, c_cflag @8, c_lflag @12, c_line @16, c_cc[32] @17.
            Clear(t, 0, 4, 0x400);                      // IXON
            Clear(t, 12, 4, 0x2 | 0x8 | 0x1 | 0x8000);  // ICANON ECHO ISIG IEXTEN
            t[17 + 6] = 1;                              // VMIN
            t[17 + 5] = 0;                              // VTIME
        }

        return tcsetattr(StdIn, TcsaNow, t) == 0;
    }

    private static void Clear(byte[] t, int offset, int size, ulong bits)
    {
        var value = size == 8 ? BitConverter.ToUInt64(t, offset) : BitConverter.ToUInt32(t, offset);
        value &= ~bits;
        if (size == 8)
            BitConverter.TryWriteBytes(t.AsSpan(offset, 8), value);
        else
            BitConverter.TryWriteBytes(t.AsSpan(offset, 4), (uint)value);
    }

    // Blittable byte arrays are pinned and passed as is, so tcgetattr writes straight into them.
    [DllImport("libc", SetLastError = true)]
    private static extern int tcgetattr(int fd, [Out] byte[] termios);

    [DllImport("libc", SetLastError = true)]
    private static extern int tcsetattr(int fd, int optionalActions, byte[] termios);
}

using System.Runtime.InteropServices;
using System.Text;

namespace WW.Host.Common;

/// <summary>
/// Where the program's messages go on Windows. The game program is a windowed program (no console window opens with the game);
/// its messages still reach a file or pipe its output is redirected to (kept as it is), the terminal it was started from (the
/// program attaches to its parent's console: --version, --help and the start messages show there as before), and the session
/// log in every case (rewrite/public/the project's design notes). --log-window opens a console window of its own for them when there is no terminal.
/// Elsewhere (Linux) nothing changes: the program writes to the terminal it has, if any.
/// </summary>
// new: not in the original; ConsoleWindow of Darklands Restoration (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal static class ConsoleWindow
{
    private const int AttachParentProcess = -1;
    private const int StdOutputHandle = -11;
    private const int StdErrorHandle = -12;

    /// <summary>Connects the program's output as described above; run first, before anything writes to the console.</summary>
    /// <returns>Where the output goes: "redirected", "terminal", "window" or "none".</returns>
    public static string Connect(bool ownWindow)
    {
        if (!OperatingSystem.IsWindows())
        {
            return "terminal";
        }
        if (HasHandle(StdOutputHandle) || HasHandle(StdErrorHandle))
        {
            // a file or pipe given by the parent (tools, a redirect in a terminal): written there as UTF-8, so every letter of a
            // language pack survives (the console's code page would turn Cyrillic or Greek into question marks)
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
            return "redirected";
        }
        if (AttachConsole(AttachParentProcess))
        {
            Reopen();
            return "terminal";
        }
        if (ownWindow && AllocConsole())
        {
            SetConsoleOutputCP(65001); // the new window uses UTF-8 too, for anything that writes to it without the wide writer
            Reopen();
            return "window";
        }
        return "none";
    }

    private static bool HasHandle(int which)
    {
        var handle = GetStdHandle(which);
        return handle != IntPtr.Zero && handle != new IntPtr(-1);
    }

    // the console's own output, written through at once (the terminal's or the new window's) as wide letters, which the console shows
    // whatever its code page (a terminal on code page 437 or 850 shows Cyrillic too, and is left on its own code page)
    private static void Reopen()
    {
        var handle = CreateFileW("CONOUT$", GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            // no usable console after all: the messages go to the session log only
            return;
        }
        var writer = TextWriter.Synchronized(new WideConsoleWriter(handle));
        Console.SetOut(writer);
        Console.SetError(writer);
    }

    /// <summary>Writes each piece of text to the console at once with WriteConsoleW.</summary>
    // new: not in the original; the original wrote no console text
    private sealed class WideConsoleWriter(IntPtr handle) : TextWriter
    {
        public override Encoding Encoding => Encoding.Unicode;

        public override void Write(char value) => Write(value.ToString());

        public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

        public override void Write(string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                WriteConsoleW(handle, value, value.Length, out _, IntPtr.Zero);
            }
        }
    }

    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 1;
    private const uint FileShareWrite = 2;
    private const uint OpenExisting = 3;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool WriteConsoleW(IntPtr console, string text, int length, out int written, IntPtr reserved);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int which);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleOutputCP(uint codePage);
}

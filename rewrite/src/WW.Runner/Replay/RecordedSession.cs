using System.Globalization;

namespace WW.Runner.Replay;

/// <summary>One line of the original's state trace: the frame's number, which frame function started it, its game time, and the columns as the trace wrote them.</summary>
/// <param name="Number">The frame's number, 1 the first world frame.</param>
/// <param name="Hook">0: <c>D6ProcessSpoke_</c> (the world view); 1: <c>D6PCStatusProcessSpoke_</c> (the status screen's frame).</param>
/// <param name="TimeMs">Game milliseconds since the first traced frame.</param>
/// <param name="Values">The columns after frame, hook and time, in <see cref="RecordedSession.Columns"/>' order, as text.</param>
// new: a row of the project's study files's captures/state.tsv
public sealed record RecordedFrame(int Number, int Hook, uint TimeMs, IReadOnlyList<string> Values);

/// <summary>What a recorded input command does.</summary>
// new: the project's study files's script commands
public enum RecordedCommandKind
{
    /// <summary>The cursor moves to (A, B), game pixels.</summary>
    Move,

    /// <summary>A key (A: its Windows virtual-key code) or a mouse button goes down.</summary>
    Down,

    /// <summary>It comes up.</summary>
    Up,
}

/// <summary>One recorded input command at its game time.</summary>
/// <param name="AtMs">Game milliseconds since the first traced frame; negative before it (the start-up's menus).</param>
/// <param name="Kind">What it does.</param>
/// <param name="A">The key code, the mouse button (<see cref="RecordedSession.LeftButton"/> ...) or the cursor's x.</param>
/// <param name="B">The cursor's y.</param>
/// <param name="Line">Its line in <c>input.txt</c>.</param>
// new: a line of the project's study files's script
public readonly record struct RecordedCommand(long AtMs, RecordedCommandKind Kind, int A, int B, int Line);

/// <summary>
/// The user's recorded session as the replay reads it: the input script (<c>input.txt</c>), the original's state trace
/// (<c>baseline-state.tsv</c>) and where the two meet in game time (the replay's own <c>d6plat.log</c>).
/// </summary>
// new: readers of the project's study files's script, trace.c's state trace and d6plat's log; no original counterpart
public sealed class RecordedSession
{
    /// <summary>The mouse buttons' codes in <see cref="RecordedCommand.A"/>: above any key code.</summary>
    public const int LeftButton = 0x1001, RightButton = 0x1002, MiddleButton = 0x1003;

    /// <summary>The files of a session folder the replay reads, relative to it: the state trace, the input script, the replay's log.</summary>
    public const string TraceFile = "baseline-state.tsv", ScriptFile = "input.txt", LogFile = "replay/d6plat.log";

    /// <summary>
    /// The log of a later replay whose state trace equals the second baseline (the screens' third, <see cref="RecordedScreens.LogFile3"/>): the replay
    /// prefers it where the folder has it, for the time each command really ran.
    /// </summary>
    public const string LogFileOfTheBaseline = RecordedScreens.LogFile3;

    /// <summary>The log a session folder's replay reads: <see cref="LogFileOfTheBaseline"/> where the folder has it, else <see cref="LogFile"/>.</summary>
    public static string LogFileIn(Func<string, bool> exists) => exists(LogFileOfTheBaseline) ? LogFileOfTheBaseline : LogFile;

    /// <summary>
    /// The second baseline: the same replay of the script by the oracle build, its trace with the frame length column; the replay prefers it
    /// where the folder has it. The first stays for the tests that read it.
    /// </summary>
    public const string TraceFileWithFrameMs = "baseline-state-v2.tsv";

    /// <summary>
    /// The third baseline: the same replay again with the draws counted (trace.c, D6PLAT_TRACE_COUNT=1: the <c>rnd</c> column, which the first two hold as 0); its
    /// state columns equal the second's line for line. The replay prefers it where the folder has it: its first line's count is the start's draws.
    /// </summary>
    public const string TraceFileWithDrawCounts = "baseline-state-v3.tsv";

    /// <summary>The baseline a session folder's replay reads: the third where the folder has it, else the second, else the first.</summary>
    public static string TraceFileIn(Func<string, bool> exists) =>
        exists(TraceFileWithDrawCounts) ? TraceFileWithDrawCounts : exists(TraceFileWithFrameMs) ? TraceFileWithFrameMs : TraceFile;

    /// <summary>The column that counts <c>Random_</c>'s calls since the line before (0 on every line of a trace recorded without the count).</summary>
    public const string DrawsColumn = "rnd";

    /// <summary>
    /// How many random numbers the original drew before its first line (the first line's <see cref="DrawsColumn"/>), or null where the trace did not count them:
    /// the start seed is then searched for (<c>SessionReplay</c>).
    /// </summary>
    public int? StartDraws => ColumnIndex(DrawsColumn) is >= 0 and var c && Frames.Count > 0 && int.Parse(Frames[0].Values[c], CultureInfo.InvariantCulture) is > 0 and var n ? n : null;

    /// <summary>The column of a trace that has the frame length (trace.c, D6PLAT_TRACE_MS=1): <c>g_frameMS</c> at the line, the length of the world frame that follows.</summary>
    public const string FrameMsColumn = "ms";
    private const string FirstFrameMark = "trace: first frame at ", CommandDoneMark = "input: line ", DoneAt = " done at ";
    private const int FixedColumns = 3;
    private const int ClickSettleMs = 300, ClickPressMs = 100;      // input.c's SETTLE_MS and PRESS_MS

    /// <summary>The state columns' names, in the trace's order.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>Every traced frame, in order.</summary>
    public IReadOnlyList<RecordedFrame> Frames { get; }

    /// <summary>Every input command, in order.</summary>
    public IReadOnlyList<RecordedCommand> Commands { get; }

    /// <summary>How many game milliseconds after the script's start the first traced frame came (read from the replay's log).</summary>
    public long FirstFrameAfterScriptMs { get; }

    private RecordedSession(IReadOnlyList<string> columns, IReadOnlyList<RecordedFrame> frames, IReadOnlyList<RecordedCommand> commands, long firstFrameAfterScriptMs)
    {
        Columns = columns;
        Frames = frames;
        Commands = commands;
        FirstFrameAfterScriptMs = firstFrameAfterScriptMs;
    }

    /// <summary>Reads a session folder's three files (<see cref="TraceFile"/>, <see cref="ScriptFile"/>, <see cref="LogFile"/>), handed in as their lines by the host.</summary>
    /// <exception cref="InvalidDataException">A file is not of the expected shape.</exception>
    public static RecordedSession Parse(string[] trace, string[] script, string[] log)
    {
        var lines = trace;
        var columns = lines[0].TrimStart('#').Split('\t')[FixedColumns..];
        var frames = lines.Skip(1).Where(l => l.Length > 0).Select(l =>
        {
            var f = l.Split('\t');
            return new RecordedFrame(int.Parse(f[0], CultureInfo.InvariantCulture), int.Parse(f[1], CultureInfo.InvariantCulture), uint.Parse(f[2], CultureInfo.InvariantCulture), f[FixedColumns..]);
        }).ToList();
        var offset = ScriptToFirstFrame(log);
        return new RecordedSession(columns, frames, RanAt(Script(script, offset), log), offset);
    }

    /// <summary>The column's index in <see cref="RecordedFrame.Values"/>, or -1.</summary>
    public int ColumnIndex(string name) => Columns.ToList().IndexOf(name);

    // d6plat's log: "input: line N done at T ms" for each command run (the first is the script's start: its first command waits nothing), "trace: first frame at F ms".
    // The harness's assumption (written in replay.md): the oracle build's start-up takes the same game time in the replay that made this log and in the one that made the trace.
    private static long ScriptToFirstFrame(string[] log)
    {
        long? start = null, first = null;
        foreach (var line in log)
        {
            if (start is null && line.StartsWith(CommandDoneMark, StringComparison.Ordinal) && line.IndexOf(DoneAt, StringComparison.Ordinal) is var at and > 0)
            {
                start = long.Parse(line[(at + DoneAt.Length)..].Split(' ')[0], CultureInfo.InvariantCulture);
            }
            if (first is null && line.StartsWith(FirstFrameMark, StringComparison.Ordinal))
            {
                first = long.Parse(line[FirstFrameMark.Length..].Split(' ')[0], CultureInfo.InvariantCulture);
            }
        }
        return start is { } s && first is { } f ? f - s : throw new InvalidDataException("the replay's log names no script start or no first traced frame");
    }

    // each command at the time the log says it ran, where it says (the project's study files: a wait starts when the command before it ran, and a
    // command runs at the first check of the clock after it is due; the checks come at the game's input calls and presents, so where the game makes fewer a command
    // runs late and every wait after it starts late: the session's turn-based fight, 21 to 77 frames by frame 3,400). The waits' sum stays for a command the log
    // does not name.
    private static List<RecordedCommand> RanAt(List<RecordedCommand> commands, string[] log)
    {
        long? first = null;
        // a script line's commands in their order: a written script's click is three (the move, the press, the release), each with its own log line
        var ran = new Dictionary<int, Queue<long>>();
        foreach (var line in log)
        {
            if (first is null && line.StartsWith(FirstFrameMark, StringComparison.Ordinal))
            {
                first = long.Parse(line[FirstFrameMark.Length..].Split(' ')[0], CultureInfo.InvariantCulture);
            }
            else if (line.StartsWith(CommandDoneMark, StringComparison.Ordinal) && line.IndexOf(DoneAt, StringComparison.Ordinal) is var at and > 0)
            {
                var scriptLine = int.Parse(line[CommandDoneMark.Length..at], CultureInfo.InvariantCulture);
                if (!ran.TryGetValue(scriptLine, out var times))
                {
                    ran[scriptLine] = times = new Queue<long>();
                }
                times.Enqueue(long.Parse(line[(at + DoneAt.Length)..].Split(' ')[0], CultureInfo.InvariantCulture));
            }
        }
        return first is { } f ? [.. commands.Select(c => ran.TryGetValue(c.Line, out var t) && t.Count > 0 ? c with { AtMs = t.Dequeue() - f } : c)] : commands;
    }

    // the project's study files: "wait MS" advances the time; "move X Y", "down KEY", "up KEY" happen at it. Times become game time since the first traced frame.
    // A written script also has "click X Y [BUTTON]": the move, 300 ms for the game's cursor to arrive, the button (the left by default) down, 100 ms,
    // up; "key NAME": the key down, 100 ms, up; "quit" and
    // "capture NAME" (a picture of the screen) and "world N" (a wait until the trace has N lines: the log gives the time each command after it ran), which are
    // no input
    private static List<RecordedCommand> Script(string[] lines, long firstFrameAfterScriptMs)
    {
        var commands = new List<RecordedCommand>();
        long now = -firstFrameAfterScriptMs;
        for (var n = 0; n < lines.Length; n++)
        {
            var words = lines[n].Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                continue;
            }
            switch (words[0])
            {
                case "wait":
                    now += long.Parse(words[1], CultureInfo.InvariantCulture);
                    break;
                case "move":
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Move, int.Parse(words[1], CultureInfo.InvariantCulture), int.Parse(words[2], CultureInfo.InvariantCulture), n + 1));
                    break;
                case "down":
                case "up":
                    commands.Add(new RecordedCommand(now, words[0] == "down" ? RecordedCommandKind.Down : RecordedCommandKind.Up, KeyCode(words[1]), 0, n + 1));
                    break;
                case "click":
                    var button = words.Length > 3 ? KeyCode(words[3]) : LeftButton;
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Move, int.Parse(words[1], CultureInfo.InvariantCulture), int.Parse(words[2], CultureInfo.InvariantCulture), n + 1));
                    now += ClickSettleMs;
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Down, button, 0, n + 1));
                    now += ClickPressMs;
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Up, button, 0, n + 1));
                    break;
                case "key":
                    var key = ScriptKey(words[1]);
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Down, key, 0, n + 1));
                    now += ClickPressMs;
                    commands.Add(new RecordedCommand(now, RecordedCommandKind.Up, key, 0, n + 1));
                    break;
                case "quit":
                case "capture":
                case "world":
                    break;
                default:
                    throw new InvalidDataException($"{ScriptFile} line {n + 1}: a command the scripts do not have: {words[0]}");
            }
        }
        return commands;
    }

    // a written script's key by name, as input.c's key_code reads it: the named keys, F1 to F9, a digit or a letter (its capital's code), else a number
    private static int ScriptKey(string word) => word.ToLowerInvariant() switch
    {
        "esc" => 0x1B, "enter" => 0x0D, "space" => 0x20, "tab" => 0x09, "back" => 0x08, "up" => 0x26, "down" => 0x28, "kleft" => 0x25, "kright" => 0x27,
        "shift" => 0x10, "ctrl" => 0x11, "alt" => 0x12,
        var f when f.Length == 2 && f[0] == 'f' && f[1] is >= '1' and <= '9' => 0x70 + f[1] - '1',
        var c when c.Length == 1 && char.IsAsciiLetterOrDigit(c[0]) => char.ToUpperInvariant(c[0]),
        _ => KeyCode(word),
    };

    // the recorder writes keys as 0xNN virtual-key codes and the mouse buttons by name
    private static int KeyCode(string word) => word switch
    {
        "left" => LeftButton,
        "right" => RightButton,
        "middle" => MiddleButton,
        _ when word.StartsWith("0x", StringComparison.OrdinalIgnoreCase) => int.Parse(word[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        _ => throw new InvalidDataException($"a key the recorder does not write: {word}"),
    };
}

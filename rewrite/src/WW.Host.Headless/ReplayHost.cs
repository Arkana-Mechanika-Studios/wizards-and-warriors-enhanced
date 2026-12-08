using WW.Runner.Walk;
using WW.Runner.Replay;

namespace WW.Host.Headless;

/// <summary>
/// The headless host's replay of a recorded session: the product's walk from the session's save, fed the recorded input, compared per frame with the
/// original's state trace. Prints the summary: per column the frames held and the first difference, the recorded seams, the input dropped.
/// </summary>
// new: no original counterpart; the host side of WW.Runner.Replay.SessionReplay
internal static class ReplayHost
{
    /// <summary>Runs the replay and prints its summary.</summary>
    public static void Run(Func<string, string?> option)
    {
        // the methods compiled during the run are the methods it reached: started first, so that the load's are in it too
        using var compiled = new CompiledMethods();
        var folder = option("--replay") ?? throw new ArgumentException("--replay SESSION_DIR is required");
        var savePath = option("--save") ?? throw new ArgumentException("--save FILE is required (the save the session was recorded from)");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var frames = int.TryParse(option("--frames"), out var n) ? n : int.MaxValue;
        // --creature-records FILE: raw creature records (680 bytes each, by slot) for the bytes no C# type holds (the oracle's mon.bin): a recorded seam, replay.md section 4
        var records = option("--creature-records") is { } recordsPath ? File.ReadAllBytes(recordsPath) : null;
        // the latest baseline the folder has (the third counts the draws, the second has the frame length column); --baseline FILE names one
        var trace = option("--baseline") ?? RecordedSession.TraceFileIn(name => File.Exists(Path.Combine(folder, name)));
        Console.WriteLine($"baseline: {trace}");
        var session = RecordedSession.Parse(Lines(folder, trace), Lines(folder, RecordedSession.ScriptFile),
            Lines(folder, RecordedSession.LogFileIn(name => File.Exists(Path.Combine(folder, name)))));
        // the session's screen trace (the town hub's turns), where the folder has it
        var screens = RecordedScreens.Load(name => File.Exists(Path.Combine(folder, name)) ? File.ReadAllLines(Path.Combine(folder, name)) : null);
        // the game's save folder starts with the session's save in slot 0, as the oracle's run does; what the game saves is kept in memory
        var saveBytes = File.ReadAllBytes(savePath);
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = saveBytes }, DateTime.Now);
        var replay = SessionReplay.FromSave(session, saveBytes, new WalkHost.GameFolderFiles(gamePath), records, screens, saves);
        // the original's mouse motion (a recorded seam: the platform's input), where the folder has it
        replay.Mouse = RecordedMouse.Parse(File.Exists(Path.Combine(folder, RecordedMouse.File)) ? File.ReadAllLines(Path.Combine(folder, RecordedMouse.File)) : null);
        // --dumps DIR: the original's creature records and graphic objects at frames (mon_<frame>.bin, obj_<frame>.bin, trace.c D6PLAT_TRACE_DUMP); the fields that differ are listed
        if (option("--dumps") is { } dumps)
        {
            replay.CreatureDumps = Dumps(dumps, "mon");
            replay.ObjectDumps = Dumps(dumps, "obj");
        }
        foreach (var visit in replay.ReplayTownVisits())
        {
            Console.WriteLine($"town hub, visit after frame {visit.AfterFrame}: {visit.Turns} turns, party of {visit.PartyCount}: {(visit.AllHeld ? "every part equal on every turn" : "differences")}");
            foreach (var part in visit.Parts.Where(p => p.Equal != visit.Turns))
            {
                Console.WriteLine($"  {part.Part,-8} equal on {part.Equal,4} of {visit.Turns} turns; first difference at {part.FirstDifference}");
            }
        }
        replay.Run(frames, stopWhenAllDiffer: !Environment.GetCommandLineArgs().Contains("--all"));
        Console.Write(replay.Summary());
        foreach (var (slot, field, theirs, mine) in replay.FirstLineDifferences)
        {
            Console.WriteLine($"  first line, creature {slot}: {field} original {theirs:x8}, product {mine:x8}");
        }
        // --dump-lines N: how many differing fields a dumped frame lists (200)
        var lines = int.TryParse(option("--dump-lines"), out var dumpLines) ? dumpLines : DumpLines;
        foreach (var (frame, differences) in replay.DumpDifferences)
        {
            Console.WriteLine($"dump at frame {frame}: {differences.Count} mapped creature fields differ");
            foreach (var (slot, field, theirs, mine) in differences.Take(lines))
            {
                Console.WriteLine($"  creature {slot}: {field} original {theirs:x8}, product {mine:x8}");
            }
        }
        foreach (var (frame, differences) in replay.ObjectDumpDifferences)
        {
            Console.WriteLine($"object dump at frame {frame}: {differences.Count} hashed object fields differ");
            foreach (var (index, field, theirs, mine) in differences.Take(lines))
            {
                Console.WriteLine($"  object {index}: {field} original {theirs:x8}, product {mine:x8}");
            }
        }
        foreach (var (slot, bytes) in saves.Written)
        {
            Console.WriteLine($"the game saved slot {slot}: {bytes.Length} bytes");
            if (option("--saved") is { } savedFolder)
            {
                File.WriteAllBytes(Path.Combine(savedFolder, $"game{slot:00}.sav"), bytes);
            }
        }
        CompiledMethods.Settle();
        Console.Write(StandInCount.Summary(compiled.Reached));
        // --standins: the reached stand-in methods by name, for a report's before and after
        if (Environment.GetCommandLineArgs().Contains("--standins"))
        {
            foreach (var name in StandInCount.Names(compiled.Reached))
            {
                Console.WriteLine($"    {name}");
            }
        }
    }

    private const int DumpLines = 200;

    // the dumps of one kind in a folder (<kind>_<frame>.bin), by frame
    private static Dictionary<int, byte[]> Dumps(string folder, string kind) => Directory.GetFiles(folder, kind + "_*.bin")
        .ToDictionary(f => int.Parse(Path.GetFileNameWithoutExtension(f)[(kind.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture), File.ReadAllBytes);

    private static string[] Lines(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        return File.Exists(path) ? File.ReadAllLines(path) : throw new FileNotFoundException($"the session folder has no {name}", path);
    }
}

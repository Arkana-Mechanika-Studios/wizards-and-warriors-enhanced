using WW.Runner.Playthrough;
using WW.Runner.Replay;

namespace WW.Host.Headless;

/// <summary>
/// The headless host's playthrough: one whole game from the main menu to the crypt and back through the product,
/// the script's log as it goes, the save's slot written to a folder (<c>--saved DIR</c>), and the walk's stand-in methods the run reached.
/// </summary>
// new: no original counterpart; the host side of WW.Runner.Playthrough
internal static class PlaythroughHost
{
    private const int MostTurns = 60_000;
    private const uint DefaultSeed = 0x00ABCDEF;               // the test's clock (PlaythroughTests.Seed)

    // --encounters N: the encounters' frequency (0 few, 1 normal, 2 many) in place of the script's normal; --check-creatures: every scene of every walk is
    // checked, each creature drawn once with its current kind's model (issue #4)
    private static void Checked(PlaythroughRun run, Func<string, string?> option)
    {
        if (int.TryParse(option("--encounters"), out var encounters))
        {
            run.Encounters = encounters;
        }
        run.CreatureDrawProblems = Environment.GetCommandLineArgs().Contains("--check-creatures") ? [] : null;
    }

    // the creature checks' findings, when asked
    private static void Report(PlaythroughRun run)
    {
        if (run.CreatureDrawProblems is not { } checks)
        {
            return;
        }
        Console.WriteLine($"creature draws checked: {run.CheckedWalks.Count} walk(s), {run.CheckedWalks.Sum(g => g.CreatureSlotsRemade)} slots made again, {checks.Count} problems");
        foreach (var problem in checks.Take(200))
        {
            Console.WriteLine($"  {problem}");
        }
    }

    /// <summary>Plays the game through and prints what each step met.</summary>
    public static void Run(Func<string, string?> option)
    {
        using var compiled = new CompiledMethods();
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var seed = uint.TryParse(option("--seed"), out var s) ? s : DefaultSeed;
        var run = new PlaythroughRun(new WalkHost.GameFolderFiles(gamePath), seed);
        run.Script.Noted = Console.WriteLine;
        Checked(run, option);
        // --trace-from N: each turn from N on, before and after its frame (where a hang stops)
        if (int.TryParse(option("--trace-from"), out var from))
        {
            run.Playing = (r, input) =>
            {
                if (r.Turns >= from)
                {
                    Console.WriteLine($"  turn {r.Turns} input buttons {input.PressedButtons:X} pick {input.PickedObjectId} pointer {input.Pointer} at {input.MouseX},{input.MouseY}");
                }
            };
            var last = Environment.TickCount64;
            var loads = 0;
            // a watchdog: a turn that does not end in 120 s is a hang (the game thread writes `last` and `loads`, this thread reads them: Volatile); the methods the runtime loaded since the last turn (its loop's recompilations) are printed
            new Thread(() =>
            {
                while (true)
                {
                    Thread.Sleep(1000);
                    if (Environment.TickCount64 - Volatile.Read(ref last) > 120_000)
                    {
                        Console.WriteLine($"HANG after turn {run.Turns}: the methods loaded since:");
                        foreach (var m in compiled.Order.Skip(Volatile.Read(ref loads)))
                        {
                            Console.WriteLine($"    {m}");
                        }
                        Environment.Exit(3);
                    }
                }
            }) { IsBackground = true }.Start();
            run.Played = r =>
            {
                last = Environment.TickCount64;
                loads = compiled.Order.Count;
                if (r.Turns >= from)
                {
                    Console.WriteLine($"  turn {r.Turns} played: step '{r.Script.Step}', the {r.View.Screen.Kind} screen");
                }
            };
        }
        try
        {
            Console.WriteLine(run.Run(MostTurns) ? $"playthrough: the whole game in {run.Turns} turns" : $"playthrough: stopped at '{run.Script.Step}' after {run.Turns} turns");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.WriteLine($"playthrough: BROKE at '{run.Script.Step}' after {run.Turns} turns: {e}");
        }
        Report(run);
        if (option("--saved") is { } folder && run.Script.Saved is { } saved)
        {
            File.WriteAllBytes(Path.Combine(folder, "playthrough-saved.sav"), saved);
            File.WriteAllBytes(Path.Combine(folder, "playthrough-reloaded.sav"), run.Script.Reloaded ?? []);
        }
        CompiledMethods.Settle();
        // --reached FILE: every method the run reached (type.method), for a sweep of the screens' labels beyond the walk's generated list
        if (option("--reached") is { } reached)
        {
            File.WriteAllLines(reached, compiled.Order.Distinct().Order());
        }
        Console.Write(StandInCount.Summary(compiled.Reached));
        foreach (var name in StandInCount.Names(compiled.Reached))
        {
            Console.WriteLine($"    {name}");
        }
    }
}

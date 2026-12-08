using WW.Runner.Sweep;

namespace WW.Host.Headless.Sweep;

/// <summary>
/// The headless host's sweep (<c>--sweep DIR</c>): runs <see cref="SweepRun"/> over the game's files and writes <c>DIR/sweep.csv</c> and <c>DIR/summary.txt</c>.
/// Options: <c>--game DIR</c>, <c>--save FILE</c> (the save whose party every area uses), <c>--areas a,b</c> (level, npc, spell, item, creature, building, script),
/// <c>--roster FILE</c> (the town's roster, for the buildings).
/// </summary>
// new: the headless host's sweep; no original counterpart
internal static class SweepHost
{
    /// <summary>Runs the areas named (all by default).</summary>
    public static void Run(Func<string, string?> option)
    {
        var dir = option("--sweep") ?? throw new ArgumentException("--sweep DIR is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var savePath = option("--save") ?? throw new ArgumentException("--save FILE is required");
        var roster = option("--roster") is { } rosterPath ? File.ReadAllBytes(rosterPath) : null;
        var areas = option("--areas")?.Split(',') ?? [.. SweepRun.Areas];
        Directory.CreateDirectory(dir);
        using var compiled = new CompiledMethods();
        var (csv, summary) = SweepRun.Run(new WalkHost.GameFolderFiles(gamePath), File.ReadAllBytes(savePath), roster, areas, compiled.Reached, CompiledMethods.Settle, Console.WriteLine);
        File.WriteAllText(Path.Combine(dir, "sweep.csv"), csv);
        File.WriteAllText(Path.Combine(dir, "summary.txt"), summary + "\n");
        Console.WriteLine(summary);
    }
}

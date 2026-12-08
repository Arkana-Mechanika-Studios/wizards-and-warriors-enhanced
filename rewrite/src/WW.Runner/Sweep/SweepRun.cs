using WW.Runner.Assets;

namespace WW.Runner.Sweep;

/// <summary>
/// The sweep: walks every level, NPC, spell, item, creature kind, town building and event script the game ships through the runner without a window, and
/// returns what broke as CSV rows (area, item, outcome, message) and a summary. The host hands it the game's files, a save whose party every area uses, the
/// town's roster, and a way to tell which stand-in methods the runtime has reached (<see cref="Replay.StandInCount"/>).
/// </summary>
// new: no original counterpart; a headless check of the whole product
public static class SweepRun
{
    /// <summary>The areas, in the order they are swept by default.</summary>
    public static IReadOnlyList<string> Areas { get; } = ["level", "npc", "spell", "item", "creature", "building", "script"];

    /// <summary>Sweeps the areas named; <paramref name="settle"/> waits for the host's listener before the last stand-in report; <paramref name="echo"/> gets each row as a line.</summary>
    public static (string Csv, string Summary) Run(IGameFiles files, byte[] save, byte[]? roster, IReadOnlyList<string> areas, Func<string, string, bool> reached, Action settle,
        Action<string> echo)
    {
        var log = new SweepLog(echo);
        var sweep = new SweepContext(files, save, roster, log, reached);
        foreach (var area in areas)
        {
            Action<SweepContext>? run = area switch
            {
                "level" => SweepLevels.Run,
                "npc" => SweepNpcs.Run,
                "spell" => SweepSpells.Run,
                "item" => SweepItems.Run,
                "creature" => SweepCreatures.Run,
                "building" => SweepBuildings.Run,
                "script" => SweepScripts.Run,
                _ => null,
            };
            if (run is null)
            {
                log.Add(area, "-", "NOTE", "no such area");
                continue;
            }
            run(sweep);
        }
        settle();
        sweep.ReportStandIns("end", "the settled listener");
        return (log.ToCsv(), log.Summary());
    }
}

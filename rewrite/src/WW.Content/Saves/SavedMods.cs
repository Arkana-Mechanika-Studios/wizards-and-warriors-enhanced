using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>
/// The mods a save names, and its rules records read for a load. A save names its mods by id and version (<see cref="ModMark"/>); the load finds them among
/// the installed mod packs (the runner's mod shelf): a save's mods win over the settings' mods for new games, and a mod not installed plays without it, the
/// mark kept for a later save.
/// </summary>
// new: not in the original; the mods a game records
public static class SavedMods
{
    /// <summary>A save file's rules in a line for a report: its preset (and switches), then each mod it names by id and version ("Fixed + ludmeister 1.1").</summary>
    public static string RulesLine(ReadOnlySpan<byte> file)
    {
        var (rules, marks, _) = Records(file);
        return string.Concat(marks.Select(m => $" + {m}").Prepend(rules.Rules.ToString()));
    }

    /// <summary>
    /// What a save file's gap records: its rules record, the mods its extras record names, and whether it holds any record of the program's. An extras record
    /// that cannot be read makes the game Classic without mods, with a notice (a damaged or unknown record plays Classic and the player is told).
    /// </summary>
    public static (SavedRules Rules, IReadOnlyList<ModMark> Mods, bool Any) Records(ReadOnlySpan<byte> file)
    {
        var (at, length) = SaveFile.GapOf(file);
        var (rules, mods) = OfGap(file.Slice(at, length));
        return (rules, mods, length > 0);
    }

    /// <summary>What a save's gap records: its rules (Classic with a notice when either record cannot be read) and the mods its extras record names.</summary>
    public static (SavedRules Rules, IReadOnlyList<ModMark> Mods) OfGap(ReadOnlySpan<byte> gap)
    {
        var rules = RulesRecord.Read(SaveGap.Rules(gap));
        var extras = ExtrasRecord.Parse(SaveGap.Extras(gap));
        if (extras.Problem is { } problem)
        {
            rules = new SavedRules(GameRules.Classic, rules.Problem) { GameRecordProblem = problem };
        }
        return (rules, extras.Mods);
    }

    /// <summary>
    /// The mods a save of <paramref name="game"/> names: the mods it plays, then every mod its loaded save named that it does not play (by id: one not installed
    /// is kept, marked waiting, so the game plays it again where it is installed, and the mod joins the game there).
    /// </summary>
    public static IReadOnlyList<ModMark> MarksOf(SaveGame game)
    {
        List<ModMark> played = [.. game.GameRules.Mods.Select(ModMark.Of)];
        return [.. played, .. game.ModMarks.Where(m => played.All(p => p.Id != m.Id)).Select(m => m with { Waiting = true }).Distinct()];
    }
}

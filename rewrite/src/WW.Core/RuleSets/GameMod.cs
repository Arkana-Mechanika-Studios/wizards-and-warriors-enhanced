namespace WW.Core.RuleSets;

/// <summary>
/// A mod a game plays with: a stable id and version (what a save records, never the files' hashes), its name for the player and the mod switches
/// (<see cref="RuleKind.Mod"/>) it turns on. The switches are plain rules: how the mod was found (its program today, a pack later) does not matter to them.
/// </summary>
/// <param name="Id">The mod's id in a save ("ludmeister"): given once, never changed.</param>
/// <param name="Version">The mod's version ("1.1").</param>
/// <param name="Name">The mod's name for the player ("Ludmeister mod v1.1").</param>
/// <param name="Switches">The mod switches it turns on.</param>
// new: not in the original; the mods a game records beside Classic and Fixed (the project's design notes)
public sealed record GameMod(string Id, string Version, string Name, IReadOnlyList<RuleSwitch> Switches)
{
    /// <summary>Whether <paramref name="other"/> is the same mod (id and version).</summary>
    public bool Is(GameMod? other) => other is not null && other.Id == Id && other.Version == Version;
}

/// <summary>The mods this version knows, by id and version.</summary>
// new: not in the original; Ludmeister's mod v1.1 (2012) is the first
public static class GameMods
{
    /// <summary>Ludmeister's mod v1.1: the formulas its program changes (its tables and data files are read from the game folder as the original's).</summary>
    public static GameMod Ludmeister { get; } = new("ludmeister", "1.1", "Ludmeister mod v1.1",
        [RuleSwitches.ModSpellLevelSkillLessTwo, RuleSwitches.ModSkillPicksByIntelligence, RuleSwitches.ModSpawnRatesStepUp, RuleSwitches.ModQuickLearnerFifteen]);

    /// <summary>Every mod this version knows.</summary>
    public static IReadOnlyList<GameMod> Known { get; } = [Ludmeister];

    /// <summary>The known mod of an id and version, or null.</summary>
    public static GameMod? Find(string id, string version) => Known.FirstOrDefault(m => m.Id == id && m.Version == version);
}

namespace WW.Core.RuleSets;

/// <summary>
/// A mod a game plays with: a stable id and version (what a save records, never the files' hashes), its name for the player and the rule parameters it sets
/// (<see cref="ModRules"/>). Its data changes (items, monsters, the program's tables) are applied to the game's files as they are read: the rules code sees only
/// this.
/// </summary>
/// <param name="Id">The mod's id in a save ("ludmeister"): given once, never changed.</param>
/// <param name="Version">The mod's version ("1.1").</param>
/// <param name="Name">The mod's name for the player ("Ludmeister mod v1.1").</param>
/// <param name="Rules">The rule parameters it sets (none set: the original's).</param>
// new: not in the original; the mods a game records beside Classic and Fixed (the project's design notes)
public sealed record GameMod(string Id, string Version, string Name, ModRules Rules);

/// <summary>How a school outside the class's schools caps the spell level it teaches.</summary>
// new: not in the original; a formula choice a mod may set
public enum SpellLevelRule
{
    /// <summary>Half the skill level (the original's SpellLevelGain_).</summary>
    HalfSkill,

    /// <summary>The skill level less 2 (Ludmeister's mod v1.1).</summary>
    SkillLessTwo,
}

/// <summary>How many skill picks a new level gives.</summary>
// new: not in the original; a formula choice a mod may set
public enum SkillPicksRule
{
    /// <summary>The level less 1 or a quarter of Intelligence, whichever is less, at least 1; 1 below the highest class level (the original's PCLevelUp_).</summary>
    LevelOrIntelligence,

    /// <summary>A quarter of Intelligence plus half the level, halved below the highest class level, at least 2 (Ludmeister's mod v1.1).</summary>
    IntelligenceAndLevel,
}

/// <summary>The random encounters' timers of one setting.</summary>
/// <param name="Walk">The distance walked between forced rolls, in world units.</param>
/// <param name="CalmMs">The calm after an encounter, in milliseconds.</param>
/// <param name="RollMs">The milliseconds between rolls.</param>
// new: not in the original; RollForRandomEncounter_'s three constants of a setting, which a mod may set
public readonly record struct EncounterTimers(int Walk, int CalmMs, int RollMs);

/// <summary>
/// The rule parameters a mod may set: formula choices from a fixed list and numbers in a range, never code. A parameter left unset (null) is the original's.
/// The experience and class skill tables are data (applied to the program's tables as they are read), not here.
/// </summary>
// new: not in the original
public sealed record ModRules
{
    /// <summary>The random monsters' settings: few (0), normal (1), many (2).</summary>
    public const int EncounterSettings = 3;

    /// <summary>No parameter set: the original's rules.</summary>
    public static ModRules None { get; } = new();

    /// <summary>The spell level a school outside the class's schools teaches.</summary>
    public SpellLevelRule? SpellLevel { get; init; }

    /// <summary>The skill picks of a new level.</summary>
    public SkillPicksRule? SkillPicks { get; init; }

    /// <summary>A Quick Learner's extra skill points per pick (the original's 25).</summary>
    public int? QuickLearnerBonus { get; init; }

    /// <summary>The random encounters' timers of the settings few, normal and many, by setting; each null where the original's stay.</summary>
    public IReadOnlyList<EncounterTimers?> Encounters { get; init; } = new EncounterTimers?[EncounterSettings];

    /// <summary>These parameters, with each one they leave unset taken from <paramref name="under"/>.</summary>
    public ModRules Over(ModRules under) => new()
    {
        SpellLevel = SpellLevel ?? under.SpellLevel,
        SkillPicks = SkillPicks ?? under.SkillPicks,
        QuickLearnerBonus = QuickLearnerBonus ?? under.QuickLearnerBonus,
        Encounters = [.. Encounters.Select((e, i) => e ?? under.Encounters[i])],
    };
}

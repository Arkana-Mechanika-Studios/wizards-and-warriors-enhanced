namespace WW.Core.RuleSets;

/// <summary>A named set of rule switches a game plays with.</summary>
// new: not in the original; the rules presets of release 1.0
public enum RulePreset
{
    /// <summary>The original's rules, its bugs included; only the data-protecting fixes are on. Every recording, replay and oracle of the original plays it.</summary>
    Classic,

    /// <summary>Classic with every gameplay and text fix on: the rules of new games by default.</summary>
    Fixed,
}

/// <summary>What a switch protects, which says in which presets it is on.</summary>
// new: not in the original; the kinds of the project's design notes ("Fixes that protect data stay on in Classic too")
public enum RuleKind
{
    /// <summary>A fix that protects the player's data (a save damaged, an item or a quest lost for good, a hang or a crash): on in Classic and Fixed.</summary>
    DataProtecting,

    /// <summary>A fix of the rules' decisions (a chance, a price, a spell, a quest's step): on in Fixed only.</summary>
    Gameplay,

    /// <summary>A fix of what is shown or said (a picture, a text): on in Fixed only.</summary>
    Text,

    /// <summary>A guard against a slip of a mod's own formula (<see cref="ModRules"/>): on in Fixed only, as a gameplay fix; it changes nothing without the mod's formula.</summary>
    Mod,
}

/// <summary>The presets' names in the settings file, in a save's rules record and for the player.</summary>
// new: not in the original; the settings' "rules" values ("fixed", "classic")
public static class RulePresets
{
    /// <summary>The preset of new games when the settings name none: Fixed.</summary>
    public const RulePreset ForNewGames = RulePreset.Fixed;

    /// <summary>The presets a player chooses between, in the settings' order.</summary>
    public static IReadOnlyList<RulePreset> Offered { get; } = [RulePreset.Fixed, RulePreset.Classic];

    /// <summary>The preset of a name ("classic", "fixed"; any case), or null.</summary>
    public static RulePreset? Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "classic" => RulePreset.Classic,
        "fixed" => RulePreset.Fixed,
        _ => null,
    };

    /// <summary>A preset's name in files ("classic", "fixed").</summary>
    public static string Name(RulePreset preset) => preset.ToString().ToLowerInvariant();
}

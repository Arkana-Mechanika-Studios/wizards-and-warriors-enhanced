namespace WW.Core.RuleSets;

/// <summary>
/// One switch: a bug of the original with its fix, by the register's stable id (<c>1.1.18c</c>, <c>8.2</c>, <c>H-11</c>, <c>X1</c>). The id is what a save's
/// rules record keeps: given once, never changed or given to another switch.
/// </summary>
/// <param name="Id">The register's id.</param>
/// <param name="Title">The bug in a line.</param>
/// <param name="Kind">What the fix protects, which says the presets it is on in.</param>
/// <param name="Classic">What the original does (and Classic keeps, for a gameplay or text switch).</param>
/// <param name="Fixed">What the fix does instead.</param>
/// <param name="Decided">Who decided the fix, and when.</param>
// new: not in the original; a row of the rules register
public sealed record RuleSwitch(string Id, string Title, RuleKind Kind, string Classic, string Fixed, string Decided)
{
    /// <summary>Whether <paramref name="preset"/> turns the switch on: a data-protecting one is on in both, a mod's in neither, the others in Fixed only.</summary>
    public bool In(RulePreset preset) => Kind == RuleKind.DataProtecting || (preset == RulePreset.Fixed && Kind != RuleKind.Mod);

    /// <summary>Whether a game of <paramref name="preset"/> playing <paramref name="mod"/> (none: null) has the switch on: a mod's switch as the mod says.</summary>
    public bool In(RulePreset preset, GameMod? mod) => Kind == RuleKind.Mod ? mod?.Switches.Contains(this) == true : In(preset);
}

/// <summary>Where a register row without a switch stands.</summary>
// new: not in the original; the groups of the public list
public enum NoteGroup
{
    /// <summary>Fixed in both modes with no way back: the original's behaviour damaged data, hung or crashed, or the user chose the fix for every game.</summary>
    FixedInBoth,

    /// <summary>The original's design: the same in Classic and Fixed, no switch; the note says why.</summary>
    Design,

    /// <summary>Not decided yet: it needs a run, a study or the user's choice first.</summary>
    Open,

    /// <summary>A mod's rule without a switch (<see cref="GameMod"/>): what the program does with it, and why.</summary>
    Mod,
}

/// <summary>A register row with no switch: fixed in both modes, the design, or still open.</summary>
/// <param name="Ids">The register's ids it covers.</param>
/// <param name="Title">The row in a line.</param>
/// <param name="Group">Where it stands.</param>
/// <param name="Text">What the program does, and why.</param>
/// <param name="Done">The rewrite does it already (false: a fix or a display change still to make).</param>
// new: not in the original; a row of the rules register
public sealed record RuleNote(string Ids, string Title, NoteGroup Group, string Text, bool Done = true);

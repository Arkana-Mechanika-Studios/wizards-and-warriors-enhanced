namespace WW.Core.RuleSets;

/// <summary>
/// The rules a game plays with: a preset, the mods it plays (none, one or several) with their rule parameters, and the state of every switch of
/// <see cref="RuleSwitches.All"/>. The rules code asks a switch (<see cref="IsOn"/>) or a mod's parameter (<see cref="ModRules"/>), never the preset or a mod
/// by name. Immutable: a game switched to other rules gets a new set.
/// </summary>
// new: not in the original; the switch set of release 1.0 and the mods of release 1.1
public sealed class GameRules
{
    private readonly bool[] _on;

    private GameRules(RulePreset preset, IReadOnlyList<GameMod> mods, bool[] on)
    {
        Preset = preset;
        Mods = mods;
        ModRules = mods.Aggregate(ModRules.None, (under, mod) => mod.Rules.Over(under));
        _on = on;
    }

    /// <summary>The original's rules (the data-protecting fixes on): what every recording, replay, oracle and function test of the original plays.</summary>
    public static GameRules Classic { get; } = Make(RulePreset.Classic);

    /// <summary>The Fixed rules: every switch on.</summary>
    public static GameRules Fixed { get; } = Make(RulePreset.Fixed);

    /// <summary>The switches as a preset sets them: <see cref="Classic"/> or <see cref="Fixed"/> itself.</summary>
    public static GameRules Of(RulePreset preset) => preset == RulePreset.Fixed ? Fixed : Classic;

    private static GameRules Make(RulePreset preset) => new(preset, [], [.. RuleSwitches.All.Select(s => s.In(preset))]);

    /// <summary>The preset this set was made from; switches set otherwise since are its <see cref="Differences"/>.</summary>
    public RulePreset Preset { get; }

    /// <summary>The mods the game plays, in the order chosen (none: the game's own data and rules).</summary>
    public IReadOnlyList<GameMod> Mods { get; }

    /// <summary>The rule parameters the mods set together (a parameter no mod sets is the original's: null).</summary>
    public ModRules ModRules { get; }

    /// <summary>This set playing <paramref name="mods"/> (none: no mod), every switch kept.</summary>
    public GameRules WithMods(IReadOnlyList<GameMod> mods) => mods.Count == 0 && Mods.Count == 0 ? this : new(Preset, [.. mods], _on);

    /// <summary>Whether <paramref name="rule"/> is on.</summary>
    /// <exception cref="ArgumentException">The switch is not in <see cref="RuleSwitches.All"/>.</exception>
    public bool IsOn(RuleSwitch rule)
    {
        var index = RuleSwitches.IndexOf(rule.Id);
        return index >= 0 ? _on[index] : throw new ArgumentException($"no rule switch {rule.Id}", nameof(rule));
    }

    /// <summary>This set with <paramref name="rule"/> turned on or off (the preset and the mods kept).</summary>
    public GameRules With(RuleSwitch rule, bool on)
    {
        var index = RuleSwitches.IndexOf(rule.Id);
        if (index < 0)
        {
            throw new ArgumentException($"no rule switch {rule.Id}", nameof(rule));
        }
        var copy = (bool[])_on.Clone();
        copy[index] = on;
        return new GameRules(Preset, Mods, copy);
    }

    /// <summary>The switches whose state differs from what <see cref="Preset"/> sets, in the table's order, with their state here.</summary>
    public IReadOnlyList<(RuleSwitch Switch, bool On)> Differences() =>
        [.. RuleSwitches.All.Select((s, i) => (s, _on[i])).Where(p => p.Item2 != p.s.In(Preset))];

    /// <summary>Whether this is its preset exactly (no switch set otherwise; the mods do not count).</summary>
    public bool IsPlainPreset => Differences().Count == 0;

    /// <summary>The rules in a line for the player and a report: "Fixed", "Classic, with 1.1.18c on", "Fixed + Ludmeister mod v1.1".</summary>
    public override string ToString()
    {
        var differences = Differences();
        var line = differences.Count == 0 ? Preset.ToString()
            : $"{Preset}, with " + string.Join(", ", differences.Select(d => $"{d.Switch.Id} {(d.On ? "on" : "off")}"));
        return string.Concat(Mods.Select(m => $" + {m.Name}").Prepend(line));
    }
}

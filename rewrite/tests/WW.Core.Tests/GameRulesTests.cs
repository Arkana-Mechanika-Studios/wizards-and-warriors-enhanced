using WW.Core.RuleSets;
using Xunit;

namespace WW.Core.Tests;

/// <summary>The switch set: the presets turn on what their kinds say, the ids are unique and stable in form, a set records what differs from its preset.</summary>
// new: tests GameRules and RuleSwitches
public sealed class GameRulesTests
{
    [Fact]
    public void ClassicTurnsOnTheDataProtectingSwitchesOnly()
    {
        foreach (var rule in RuleSwitches.All)
        {
            Assert.Equal(rule.Kind == RuleKind.DataProtecting, GameRules.Classic.IsOn(rule));
        }
    }

    [Fact]
    public void FixedTurnsOnEverySwitchButAMods() => Assert.All(RuleSwitches.All, rule => Assert.Equal(rule.Kind != RuleKind.Mod, GameRules.Fixed.IsOn(rule)));

    [Fact]
    public void EveryIdIsUniqueShortAsciiAndFound()
    {
        Assert.Equal(RuleSwitches.All.Count, RuleSwitches.All.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());
        foreach (var rule in RuleSwitches.All)
        {
            Assert.InRange(rule.Id.Length, 1, 16);
            Assert.All(rule.Id, c => Assert.True(c is > ' ' and < (char)127, rule.Id));
            Assert.Same(rule, RuleSwitches.Find(rule.Id));
            Assert.False(string.IsNullOrWhiteSpace(rule.Title + rule.Classic + rule.Fixed + rule.Decided) || rule.Title.Length == 0);
        }
        Assert.Null(RuleSwitches.Find("no such id"));
    }

    [Fact]
    public void APlainPresetHasNoDifferencesAndASwitchSetOtherwiseIsOne()
    {
        Assert.Empty(GameRules.Fixed.Differences());
        Assert.True(GameRules.Classic.IsPlainPreset);
        var custom = GameRules.Classic.With(RuleSwitches.TrapKindTwoByLevel, true);
        Assert.Equal([(RuleSwitches.TrapKindTwoByLevel, true)], custom.Differences());
        Assert.Equal(RulePreset.Classic, custom.Preset);
        Assert.Equal("Classic, with 1.1.18c on", custom.ToString());
        Assert.Equal("Fixed", GameRules.Fixed.ToString());
        Assert.False(GameRules.Classic.IsOn(RuleSwitches.TrapKindTwoByLevel));      // the set it was made from is unchanged
    }

    [Fact]
    public void ThePresetsNamesReadBackAnyCase()
    {
        foreach (var preset in RulePresets.Offered)
        {
            Assert.Equal(preset, RulePresets.Parse(RulePresets.Name(preset).ToUpperInvariant()));
        }
        Assert.Null(RulePresets.Parse("restored"));
        Assert.Equal(RulePreset.Fixed, RulePresets.ForNewGames);
    }

    [Fact]
    public void ASwitchNotInTheTableIsRefused()
    {
        var stranger = new RuleSwitch("Z9", "not in the table", RuleKind.Gameplay, "", "", "");
        Assert.Throws<ArgumentException>(() => GameRules.Fixed.IsOn(stranger));
    }
}

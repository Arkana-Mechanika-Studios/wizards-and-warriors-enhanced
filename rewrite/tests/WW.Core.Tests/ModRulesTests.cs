using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.RuleSets;
using WW.Core.Screens;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// A mod's rule parameters (<see cref="ModRules"/>), as Ludmeister's mod v1.1's converted pack sets them: each formula with and without the mod, with Classic and
/// Fixed alike, as the mod's program has it (its patched bytes: SpellLevelGain_'s two decrements, PCLevelUp_+0x437, RollForRandomEncounter_'s constants,
/// ChooseSkill_+0x656); the guards of its slips (LM-1b, LM-2b) in Fixed only. Members and tables built here; no game files.
/// </summary>
// new: tests GameRules.WithMods, ModRules, Levels.SpellGains, LevelUp.SkillPicks, RandomEncounters.Timers, SkillChoice.PickPoints
public sealed class ModRulesTests
{
    private const int FirstSpellSkill = 12, OutsideSchoolsClass = 0, SchoolsClass = 2, QuickLearner = 35;

    /// <summary>Ludmeister's mod's parameters, as its converted pack's rules.json sets them.</summary>
    public static GameMod Ludmeister { get; } = new("ludmeister", "1.1", "Ludmeister mod v1.1", new ModRules
    {
        SpellLevel = SpellLevelRule.SkillLessTwo, SkillPicks = SkillPicksRule.IntelligenceAndLevel, QuickLearnerBonus = 15,
        Encounters = [new EncounterTimers(6144, 240000, 10000), new EncounterTimers(4096, 180000, 6000), new EncounterTimers(2048, 144000, 4000)],
    });

    private static readonly GameRules[] WithoutMod = [GameRules.Classic, GameRules.Fixed];
    private static readonly GameRules[] WithMod = [GameRules.Classic.WithMods([Ludmeister]), GameRules.Fixed.WithMods([Ludmeister])];

    [Fact]
    public void AModsParametersPlayWithEitherPresetAndTheSwitchesStayThePresets()
    {
        Assert.All(WithoutMod, r => Assert.Equal((null, null, null), (r.ModRules.SpellLevel, r.ModRules.SkillPicks, r.ModRules.QuickLearnerBonus)));
        Assert.All(WithMod, r => Assert.Equal(15, r.ModRules.QuickLearnerBonus));
        // the preset's own switches stay as the preset has them, and the set is still the plain preset
        Assert.True(WithMod[1].IsOn(RuleSwitches.TrapKindTwoByLevel));
        Assert.False(WithMod[0].IsOn(RuleSwitches.TrapKindTwoByLevel));
        Assert.True(WithMod[1].IsOn(RuleSwitches.ModSkillPicksAtLeastOne));
        Assert.False(WithMod[0].IsOn(RuleSwitches.ModSkillPicksAtLeastOne));
        Assert.All(WithMod, r => Assert.True(r.IsPlainPreset));
        Assert.Equal(("Classic + Ludmeister mod v1.1", "Fixed + Ludmeister mod v1.1"), (WithMod[0].ToString(), WithMod[1].ToString()));
        Assert.Same(GameRules.Fixed, GameRules.Fixed.WithMods([]));
        Assert.Empty(WithMod[1].WithMods([]).Mods);
        Assert.Null(WithMod[1].WithMods([]).ModRules.QuickLearnerBonus);
    }

    [Fact]
    public void TwoModsParametersCombineEachTheOneThatSetsIt()
    {
        var bonus = new GameMod("bonus", "1", "Bonus", new ModRules { QuickLearnerBonus = 40 });
        var picks = new GameMod("picks", "1", "Picks", new ModRules { SkillPicks = SkillPicksRule.IntelligenceAndLevel, Encounters = [null, new EncounterTimers(1, 2, 3), null] });
        var both = GameRules.Fixed.WithMods([bonus, picks]);
        Assert.Equal((40, SkillPicksRule.IntelligenceAndLevel, (SpellLevelRule?)null), (both.ModRules.QuickLearnerBonus, both.ModRules.SkillPicks, both.ModRules.SpellLevel));
        Assert.Equal((12288, 360000, 20000), RandomEncounters.Timers(0, both));
        Assert.Equal((1, 2, 3), RandomEncounters.Timers(1, both));
        Assert.Equal("Fixed + Bonus + Picks", both.ToString());
    }

    // outside the class's schools the spell level is half the skill (at least 1 first); with the mod the skill less 2, and a level below 1 offers nothing
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(4, 2, 2)]
    [InlineData(8, 4, 6)]
    [InlineData(12, 6, 7)]
    public void ASchoolOutsideTheClassTeachesHalfTheSkillOrWithTheModTheSkillLessTwo(int skill, int original, int mod)
    {
        Assert.All(WithoutMod, r => Assert.Equal(original, SpellGain(r, OutsideSchoolsClass, skill)));
        Assert.All(WithMod, r => Assert.Equal(mod, SpellGain(r, OutsideSchoolsClass, skill)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(9)]
    public void ASchoolOfTheClassIsTheSameWithTheMod(int skill) =>
        Assert.All(WithoutMod.Concat(WithMod), r => Assert.Equal(Math.Min(skill, 7), SpellGain(r, SchoolsClass, skill)));

    // (second ability, level, highest class level) -> picks without the mod, with it in Classic (the mod's code: at least 2) and in Fixed (LM-2b: at least 1)
    [Theory]
    [InlineData(16, 5, 5, 4, 6, 6)]
    [InlineData(16, 9, 9, 4, 8, 8)]
    [InlineData(20, 6, 8, 1, 4, 4)]
    [InlineData(2, 1, 1, 1, 2, 1)]
    [InlineData(4, 2, 5, 1, 2, 1)]
    [InlineData(18, 1, 1, 1, 4, 4)]
    public void TheSkillPicksOfALevel(int intelligence, int level, int classLevel, int original, int classic, int fixedRules)
    {
        var member = new PartyMember { Level = (short)level };
        member.Abilities[1] = (short)intelligence;
        Assert.All(WithoutMod, r => Assert.Equal(original, LevelUp.SkillPicks(member, classLevel, r)));
        Assert.Equal((classic, fixedRules), (LevelUp.SkillPicks(member, classLevel, WithMod[0]), LevelUp.SkillPicks(member, classLevel, WithMod[1])));
    }

    // LM-1b: with the mod a skill of 1 outside the class's schools is level -1 in Classic, 0 in Fixed: the school offers nothing either way
    [Fact]
    public void ASpellLevelBelowZeroIsZeroInFixed()
    {
        Assert.Equal(0, SpellGain(WithMod[0], OutsideSchoolsClass, 1));
        Assert.Equal(0, SpellGain(WithMod[1], OutsideSchoolsClass, 1));
    }

    // the timers each setting sets, the original's and the mod's (read from its deep6.exe)
    [Theory]
    [InlineData(0, 12288, 360000, 20000, 6144, 240000, 10000)]
    [InlineData(1, 6144, 240000, 10000, 4096, 180000, 6000)]
    [InlineData(2, 4096, 180000, 6000, 2048, 144000, 4000)]
    [InlineData(7, 6144, 240000, 10000, 4096, 180000, 6000)]
    public void TheRandomEncountersTimers(int setting, int distance, int calm, int interval, int modDistance, int modCalm, int modInterval)
    {
        Assert.All(WithoutMod, r => Assert.Equal((distance, calm, interval), RandomEncounters.Timers(setting, r)));
        Assert.All(WithMod, r => Assert.Equal((modDistance, modCalm, modInterval), RandomEncounters.Timers(setting, r)));
    }

    // a pick adds 100 points, a Quick Learner's 25 more, with the mod 15 more
    [Fact]
    public void AQuickLearnersPickAdds125OrWithTheMod115()
    {
        var plain = new PartyMember();
        var learner = new PartyMember();
        learner.TraitWords[QuickLearner >> 5] |= 1u << (QuickLearner & 31);
        Assert.All(WithoutMod, r => Assert.Equal((100, 125), (Pick(plain, r), Pick(learner, r))));
        Assert.All(WithMod, r => Assert.Equal((100, 115), (Pick(plain, r), Pick(learner, r))));
    }

    private static int Pick(PartyMember member, GameRules rules) => new SkillChoice(member, false, null!, null!, rules: rules).PickPoints;

    // the spell level a level-up offers in school 0 to a level-10 member of the class with the given skill there; the spellbook has a spell at every level
    private static int SpellGain(GameRules rules, int classCode, int skill)
    {
        var index = new SpellIndex();
        for (var level = 0; level < SpellIndex.Levels; level++)
        {
            index.Words[level * SpellIndex.Slots] = (short)(level + 1);
        }
        var member = new PartyMember { ClassCode = (short)classCode, Level = 10 };
        while (member.SkillLevel((Skill)FirstSpellSkill) < skill)
        {
            member.SkillPoints[FirstSpellSkill] += 1;
        }
        Assert.Equal(skill, member.SkillLevel((Skill)FirstSpellSkill));
        var tables = new CharacterTables([], [], [], [], [], [], [], new short[6], []);
        var levels = new Levels(tables, [], index, new CreatureTable(), new GameRandom(0), null!) { GameRules = rules };
        var gains = new int[6];
        levels.SpellGains(member, gains);
        return gains[0];
    }
}

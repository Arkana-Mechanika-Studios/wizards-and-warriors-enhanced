using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.RuleSets;
using WW.Core.Screens;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// Ludmeister's mod v1.1 as rules (switches LM-1 to LM-4, kind <see cref="RuleKind.Mod"/>): each formula with and without the mod, with Classic and Fixed alike,
/// as the mod's program has it (its patched bytes: SpellLevelGain_'s two decrements, PCLevelUp_+0x437, RollForRandomEncounter_'s constants, ChooseSkill_+0x656).
/// Members and tables built here; no game files.
/// </summary>
// new: tests GameMods, GameRules.WithMod, Levels.SpellGains, LevelUp.SkillPicks, RandomEncounters.Timers, SkillChoice.PickPoints
public sealed class LudmeisterModRulesTests
{
    private const int FirstSpellSkill = 12, OutsideSchoolsClass = 0, SchoolsClass = 2, QuickLearner = 35;

    private static readonly GameRules[] WithoutMod = [GameRules.Classic, GameRules.Fixed];
    private static readonly GameRules[] WithMod = [GameRules.Classic.WithMod(GameMods.Ludmeister), GameRules.Fixed.WithMod(GameMods.Ludmeister)];

    [Fact]
    public void TheModTurnsOnItsFourSwitchesWithEitherPresetAndNoPresetDoesAlone()
    {
        var mine = new[] { RuleSwitches.ModSpellLevelSkillLessTwo, RuleSwitches.ModSkillPicksByIntelligence, RuleSwitches.ModSpawnRatesStepUp, RuleSwitches.ModQuickLearnerFifteen };
        Assert.Equal(mine, RuleSwitches.All.Where(s => s.Kind == RuleKind.Mod));
        Assert.Equal(mine, GameMods.Ludmeister.Switches);
        Assert.All(mine, s => Assert.All(WithoutMod, r => Assert.False(r.IsOn(s))));
        Assert.All(mine, s => Assert.All(WithMod, r => Assert.True(r.IsOn(s))));
        // the preset's own switches stay as the preset has them, and the set is still the plain preset
        Assert.True(WithMod[1].IsOn(RuleSwitches.TrapKindTwoByLevel));
        Assert.False(WithMod[0].IsOn(RuleSwitches.TrapKindTwoByLevel));
        Assert.All(WithMod, r => Assert.True(r.IsPlainPreset));
        Assert.Equal(("Classic + Ludmeister mod v1.1", "Fixed + Ludmeister mod v1.1"), (WithMod[0].ToString(), WithMod[1].ToString()));
        Assert.Same(GameRules.Fixed, GameRules.Fixed.WithMod(null));
        Assert.Null(WithMod[1].WithMod(null).Mod);
        Assert.False(WithMod[1].WithMod(null).IsOn(RuleSwitches.ModSpawnRatesStepUp));
        Assert.Same(GameMods.Ludmeister, GameMods.Find("ludmeister", "1.1"));
        Assert.Null(GameMods.Find("ludmeister", "1.0"));
    }

    // LM-1: outside the class's schools the spell level is half the skill (at least 1 first); with the mod the skill less 2, and a level below 1 offers nothing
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

    // LM-2: (second ability, level, highest class level) -> picks without and with the mod
    [Theory]
    [InlineData(16, 5, 5, 4, 6)]
    [InlineData(16, 9, 9, 4, 8)]
    [InlineData(20, 6, 8, 1, 4)]
    [InlineData(2, 1, 1, 1, 2)]
    [InlineData(4, 2, 5, 1, 2)]
    [InlineData(18, 1, 1, 1, 4)]
    public void TheSkillPicksOfALevel(int intelligence, int level, int classLevel, int original, int mod)
    {
        var member = new PartyMember { Level = (short)level };
        member.Abilities[1] = (short)intelligence;
        Assert.All(WithoutMod, r => Assert.Equal(original, LevelUp.SkillPicks(member, classLevel, r)));
        Assert.All(WithMod, r => Assert.Equal(mod, LevelUp.SkillPicks(member, classLevel, r)));
    }

    // LM-3: the timers each setting sets, the original's and the mod's (read from its deep6.exe)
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

    // LM-4: a pick adds 100 points, a Quick Learner's 25 more, with the mod 15 more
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

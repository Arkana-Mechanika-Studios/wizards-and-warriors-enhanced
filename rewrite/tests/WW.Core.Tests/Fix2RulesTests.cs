using WW.Core.Characters;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The quests', guilds', shops' and curses' Fixed switches on hand-made states: kill quests offered and paid late (8.5), a guild opened only by a role
/// risen to (R10), Medkawa's script patch (8.4), the curse period of 0 (H-4b), a shop entry that keeps an item's used mark (G26c) and the waiting
/// level-up picks (G23). Classic keeps the original's rules.
/// </summary>
// new: tests KillQuests, Training.MayJoin, NpcScriptFixes, ItemUse.CommonCursePeriod, ShopSelling.Stock and GameExtras
public sealed class Fix2RulesTests
{
    // Mon The Sculz's quest (GM 3): flag 61, the creature kind 354, its death's world state 0,201
    private const int SculzFlag = 61, SculzState = 0 * 256 + 201;

    [Theory]
    [InlineData(RulePreset.Classic, 1)]
    [InlineData(RulePreset.Fixed, 0)]
    public void AKillQuestIsOfferedWhenItsTargetIsDead(RulePreset preset, int read)
    {
        var member = new PartyMember();
        Assert.Equal(read, KillQuests.StateRead(SculzState, 1, member.QuestFlags, GameRules.Of(preset)));
        member.QuestFlags[SculzFlag] = 1;                   // taken: the state reads as it is
        Assert.Equal(1, KillQuests.StateRead(SculzState, 1, member.QuestFlags, GameRules.Of(preset)));
        Assert.Equal(1, KillQuests.StateRead(5, 1, new byte[256], GameRules.Of(preset)));                // not a kill quest's state
    }

    [Theory]
    [InlineData(RulePreset.Classic, 1)]
    [InlineData(RulePreset.Fixed, 2)]
    public void AHolderAwayAtTheKillCountsAsThere(RulePreset preset, int flag)
    {
        var states = new WorldStates(new byte[4096], 0);
        states.All[SculzState] = 1;
        var member = new PartyMember();
        member.QuestFlags[SculzFlag] = 1;
        KillQuests.CatchUp(member, states, GameRules.Of(preset));
        Assert.Equal(flag, member.QuestFlags[SculzFlag]);
    }

    [Fact]
    public void AKillQuestWhoseTargetLivesIsNotCaughtUp()
    {
        var member = new PartyMember();
        member.QuestFlags[SculzFlag] = 1;
        KillQuests.CatchUp(member, new WorldStates(new byte[4096], 0), GameRules.Fixed);
        Assert.Equal(1, member.QuestFlags[SculzFlag]);
    }

    [Theory]
    [InlineData(RulePreset.Classic, -1, true)]               // a role quest begun (mark -1) opened the guild
    [InlineData(RulePreset.Fixed, -1, false)]
    [InlineData(RulePreset.Classic, 1, true)]                // a role risen to opens it in both
    [InlineData(RulePreset.Fixed, 1, true)]
    [InlineData(RulePreset.Fixed, 0, false)]
    public void ARoleOpensItsGuildOnceRisenTo(RulePreset preset, int mark, bool joins)
    {
        const int Role = 4, MageClass = 1;                   // role 4 opens the smiths' guild, which does not admit a mage
        var member = new PartyMember { ClassCode = MageClass };
        member.RoleMarks[Role] = (sbyte)mark;
        var training = new Training([member], null!, null!, null!, null!) { GameRules = GameRules.Of(preset) };
        Assert.Equal(joins, training.MayJoin(0, Training.Smith));
    }

    // Medkawa's code as shipped at the three places the patch writes: JUMP 0x0062, his END at 0x038A
    private static DialogueScript Medkawa()
    {
        var code = new byte[0x0390];
        foreach (var at in new[] { 0x0196, 0x01A8, 0x01C5, 0x02BC, 0x037D })
        {
            (code[at], code[at + 1], code[at + 2]) = (7, 0x62, 0x00);
        }
        code[0x038A] = 1;
        return new DialogueScript(code, ScriptStrings.Empty, ScriptStrings.Empty);
    }

    [Fact]
    public void MedkawaStandsAfterHisTalkInFixed()
    {
        var shipped = Medkawa();
        var patched = NpcScriptFixes.For(67, shipped, GameRules.Fixed);
        foreach (var at in new[] { 0x0196, 0x01A8, 0x01C5 })
        {
            Assert.Equal(0x038A, BitConverter.ToInt16(patched.Code, at + 1));
        }
        Assert.Equal(0x0062, BitConverter.ToInt16(patched.Code, 0x02BC + 1));    // his flight after the evil name
        Assert.Equal(0x0062, BitConverter.ToInt16(patched.Code, 0x037D + 1));    // the walk again when the party has gone
        Assert.Equal(0x0062, BitConverter.ToInt16(shipped.Code, 0x0196 + 1));   // the file's script is not changed
    }

    [Fact]
    public void MedkawasScriptIsTheFilesInClassicAndForOthers()
    {
        var shipped = Medkawa();
        Assert.Same(shipped, NpcScriptFixes.For(67, shipped, GameRules.Classic));
        Assert.Same(shipped, NpcScriptFixes.For(66, shipped, GameRules.Fixed));
        var other = new DialogueScript(new byte[0x0390], ScriptStrings.Empty, ScriptStrings.Empty);
        Assert.Same(other, NpcScriptFixes.For(67, other, GameRules.Fixed));        // not the shipped bytes: left as it is
    }

    private static ItemKind Cursed(short period) => new() { Cursed = 1, CurseEffect = 1, CurseTicks = period };

    [Fact]
    public void TheCursePeriodIsTheMostCommonOfTheDrainingKinds()
    {
        Assert.Equal(30, ItemUse.CommonCursePeriod([Cursed(2), Cursed(30), Cursed(30), Cursed(0), new ItemKind { Cursed = 1, CurseEffect = 2, CurseTicks = 2 }]));
        // a tie (as in the shipped data: periods 2 and 30, four kinds each) and no draining kind: the mod's 10
        Assert.Equal(10, ItemUse.CommonCursePeriod([Cursed(2), Cursed(30)]));
        Assert.Equal(10, ItemUse.CommonCursePeriod([]));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 1)]                      // the used Amulet of Holding counts in with the fresh ones
    [InlineData(RulePreset.Fixed, 2)]                        // its own entry, which keeps the mark
    public void ASoldUsedItemKeepsItsMark(RulePreset preset, int entries)
    {
        var rules = GameRules.Of(preset);
        var list = new ShopList();
        ShopSelling.Stock(list, 300, 0, rules);
        ShopSelling.Stock(list, 300, ItemUse.Invoked, rules);
        Assert.Equal(entries, list.Ids.Count(id => id == 300));
        Assert.Equal(preset == RulePreset.Fixed ? ItemUse.Invoked : 0, ShopSelling.MarkOf(list, entries - 1));
        ShopSelling.Stock(list, 300, ItemUse.Invoked, rules);
        Assert.Equal(preset == RulePreset.Fixed ? 2 : 3, list.Counts[entries - 1]);
    }

    [Theory]
    [InlineData(RulePreset.Classic, 9)]                      // the fifth ability's point is lost at every rebirth from ashes
    [InlineData(RulePreset.Fixed, 10)]                       // only when the draw against the willpower says so, as the others'
    public void ARebirthTakesTheFifthAbilityOnlyByTheTest(RulePreset preset, int fifth)
    {
        var member = new PartyMember { Willpower = 200, Petrified = TempleRites.Dead + 1, MaxHitPoints = 30 };
        member.Abilities[5] = 10;
        string[] texts = ["%s", "%s", "%s", "%s %s", "%s %d", "%s %d"];
        TempleRites.Perform(member, new GameRandom(7), texts, [.. Enumerable.Repeat("ability", 8)], _ => { }, GameRules.Of(preset));
        Assert.Equal(fifth, member.Abilities[5]);
    }

    [Theory]
    [InlineData(RulePreset.Classic, 10, 3, false)]           // the original's lever makes a scorpion at every pull
    [InlineData(RulePreset.Fixed, 10, 3, true)]
    [InlineData(RulePreset.Fixed, 10, 5, true)]
    [InlineData(RulePreset.Fixed, 10, 6, false)]             // another switch of level 10
    [InlineData(RulePreset.Fixed, 9, 4, false)]              // switch 4 of another level
    public void LevelTensScorpionLeversWorkOnceInFixed(RulePreset preset, int spoke, int n, bool once) =>
        Assert.Equal(once, SwitchHits.ScorpionLeverOnce(spoke, n, GameRules.Of(preset)));

    [Fact]
    public void WaitingPicksAreKeptAndTakenOnce()
    {
        var extras = new GameExtras();
        Assert.True(extras.IsEmpty);
        extras.KeepPicks(3, 2);
        Assert.False(extras.IsEmpty);
        Assert.Equal(2, extras.TakePicks(3));
        Assert.Equal(0, extras.TakePicks(3));
        Assert.True(extras.IsEmpty);
    }
}

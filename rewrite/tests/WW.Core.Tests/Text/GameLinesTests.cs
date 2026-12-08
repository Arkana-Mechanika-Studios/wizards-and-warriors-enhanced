using System.Runtime.CompilerServices;
using WW.Content.Tests;
using WW.Content.Text;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Text;

namespace WW.Core.Tests.Text;

/// <summary>
/// The other rules' lines over the real D6STRING.DAT: each uses the string and the argument order the original's sprintf_ call has (as the original behaves); the
/// expected lines are formatted here from the same strings, so no game text is written in the tests. Without a game the tests return early.
/// </summary>
// new: tests of GameLines (orig: ExecuteEventCode_, InPool_, InFire_ events.c; traps.c; npc.c)
public sealed class GameLinesTests
{
    private sealed class Names : IFightNames
    {
        public string MemberName(int member) => "Member" + member;
        public string? TemplateName(int mon) => null;
        public string KindName(int kind) => "Kind" + kind;
        public string KindUnknownName(int kind) => "?Kind" + kind;
        public string? OwnItemName(int member, int slot) => null;
        public string PropName(int slot) => "Crate" + slot;
        public string SpellName(int row) => "Spell" + row;
    }

    private static (GameLines Lines, StringTable S)? Make([CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(TextReaders.StringFile, test: test);
        if (files.Count == 0)
        {
            return null;
        }
        var s = TextReaders.ReadStrings(File.ReadAllBytes(files[0]));
        var text = new FightText(s, new CreatureTable(), new Party(), [new ItemKind()], new Names());
        return (new GameLines(s, text) { BoxName = tag => tag == 5 ? "Chest" : string.Empty }, s);
    }

    [Fact]
    public void AShrineGivesItsLineByTheSignOfTheValue()
    {
        if (Make() is not var (g, s))
        {
            return;
        }
        Assert.Equal(CFormat.Sprintf(s.Combat(179), "Member1", 5), Assert.Single(g.Event(EventLine.BlessingHitPoints, 1, 5)));
        Assert.Equal(CFormat.Sprintf(s.Combat(180), "Member1", -3), Assert.Single(g.Event(EventLine.BlessingHitPoints, 1, -3)));
        Assert.Empty(g.Event(EventLine.BlessingHitPoints, 1, 0));
        Assert.Equal(CFormat.Sprintf(s.Combat(181), "Member1", s.Text(1102)), Assert.Single(g.Event(EventLine.BlessingAbility, 1, 2)));
        Assert.Equal(CFormat.Sprintf(s.Combat(183), "Member1", s.Text(2411)), Assert.Single(g.Event(EventLine.BlessingTrait, 1, 11)));
    }

    /// <summary>A curse's lines: combatstr 205 to 207 (an ability's name, a count) and spokestr 125 and 124 (the item's name), as CheckPCItemCurses_ writes them.</summary>
    [Fact]
    public void ACursesLinesUseTheirStringsAndValues()
    {
        if (Make() is not var (g, s))
        {
            return;
        }
        Assert.Equal(CFormat.Sprintf(s.Combat(205), "Member1", s.Text(1102)), g.Curse(CurseLine.AbilityLost, 1, 2, ""));
        Assert.Equal(CFormat.Sprintf(s.Combat(206), "Member1", 1), g.Curse(CurseLine.LifeLostOne, 1, 1, ""));
        Assert.Equal(CFormat.Sprintf(s.Combat(207), "Member1", 3), g.Curse(CurseLine.LifeLost, 1, 3, ""));
        Assert.Equal(CFormat.Sprintf(s.Text(5125), "Member1", "Ring"), g.Curse(CurseLine.Drained, 1, 7, "Ring"));
        Assert.Equal(CFormat.Sprintf(s.Text(5124), "Member1", "Ring"), g.Curse(CurseLine.Killed, 1, 7, "Ring"));
    }

    [Fact]
    public void ThePoolsAndFiresUseSpokestrNumbers50To55And87()
    {
        if (Make() is not var (g, s))
        {
            return;
        }
        Assert.Equal(CFormat.Sprintf(s.Text(5050), "Member0"), Assert.Single(g.Event(EventLine.PoolRestores, 0, 0)));
        Assert.Equal(CFormat.Sprintf(s.Text(5054), "Member0"), Assert.Single(g.Event(EventLine.LavaBurns, 0, 0)));
        Assert.Equal(CFormat.Sprintf(s.Text(5055), "Member0", 9), Assert.Single(g.Event(EventLine.Damage, 0, 9)));
        Assert.Equal(CFormat.Sprintf(s.Text(5087), "Member0"), Assert.Single(g.Event(EventLine.FireProtected, 0, 0)));
    }

    [Fact]
    public void ATrapLineNamesTheTrapWithItsCapitalArticleAndABoxByItsTag()
    {
        if (Make() is not var (g, s))
        {
            return;
        }
        // trap kind 1 is "Sleep" (9901): a consonant takes the first article
        Assert.Equal(CFormat.Sprintf(s.Text(5081), "Member2", s.Text(3900), s.Text(9901)), g.Trap(TrapLine.Blown, 2, 1));
        Assert.Equal(CFormat.Sprintf(s.Text(5085), "Member2", s.Text(9901)), g.Trap(TrapLine.Disarmed, 2, 1));
        Assert.Equal(CFormat.Sprintf(s.Text(5157), "Chest"), g.Trap(TrapLine.Pried, 2, 5));
        // an unnamed box is "Object" (5083)
        Assert.Equal(CFormat.Sprintf(s.Text(5158), s.Text(5083)), g.Trap(TrapLine.NotPried, 2, 6));
        Assert.Equal(s.Text(5143), g.Trap(TrapLine.Jammed, 2, 0));
    }

    [Fact]
    public void ATradeLineHasThePriceAsPlainDecimal()
    {
        if (Make() is not var (g, s))
        {
            return;
        }
        Assert.Equal(CFormat.Sprintf(s.Combat(175), "Member0", "Sword", "1234"), g.Trade(TradeLine.Bought, 0, "Sword", 1234));
        Assert.Equal(CFormat.Sprintf(s.Combat(60), "Member0", "Sword"), g.Trade(TradeLine.NotWanted, 0, "Sword", 0));
    }
}

using WW.Core.Events;
using WW.Core.Interface;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Tests;

/// <summary>
/// The party panel's pointer and action (<c>RosterPointerType_</c>, <c>DrawRosterTargetName_</c>'s help line, <c>ProcessRosterAction_</c>); the expected values are
/// as the original behaves (d6spoke.c). The function tests compare them with the original's code (fq_cs_specs_worldframe1).
/// </summary>
public sealed class RosterTests
{
    private const int SpellMode = 0x10, UseMode = 0x11, FightMode = 0x15, UseAllMode = 0x1F, SpecialMode = 0x46;

    [Fact]
    public void AKindSpellOnAnotherMemberIsBlueAndAllowedOnlyUnderTheOverride()
    {
        var facts = new Facts { Mode = SpellMode, Row = 0, Targetings = { [0] = 2 } };
        Assert.Equal(-2, PointerRules.RosterType(facts, 0, 1, out var allowed));
        Assert.True(allowed);
        facts.Override = true;
        Assert.Equal(1, PointerRules.RosterType(facts, 0, 1, out _));
    }

    [Fact]
    public void TheFightIsNeverAllowedOnTheParty()
    {
        var facts = new Facts { Mode = FightMode, Override = true };
        Assert.Equal(2, PointerRules.RosterType(facts, 0, 1, out var allowed));
        Assert.False(allowed);
    }

    [Fact]
    public void TheSafeModeKeepsAHarmfulSpellOffAFriendUnlessTheOverrideIsHeldAtOne()
    {
        var facts = new Facts { Mode = SpellMode, Row = 0, SafeMode = 1 };
        PointerRules.RosterType(facts, 0, 1, out var allowed);
        Assert.False(allowed);
        facts.Override = true;
        Assert.Equal(0, PointerRules.RosterType(facts, 0, 1, out allowed));
        Assert.True(allowed);
        facts.SafeMode = 2;
        Assert.Equal(2, PointerRules.RosterType(facts, 0, 1, out _));
    }

    [Fact]
    public void ADeadMemberTakesOnlyAResurrection()
    {
        var facts = new Facts { Mode = SpellMode, Row = 1, Targetings = { [1] = 2 }, Dead = { [1] = 3 } };
        PointerRules.RosterType(facts, 0, 1, out var allowed);
        Assert.False(allowed);
        facts.Targetings[1] = 5;
        PointerRules.RosterType(facts, 0, 1, out allowed);
        Assert.True(allowed);
    }

    [Fact]
    public void ANegativeSpecialOperationCountsAsAboveThree()
    {
        var facts = new Facts { Mode = SpecialMode, Special = -1 };
        PointerRules.RosterType(facts, 0, 1, out var allowed);
        Assert.True(allowed);
        facts.Special = 3;
        PointerRules.RosterType(facts, 0, 1, out allowed);
        Assert.False(allowed);
    }

    [Theory]
    [InlineData(-2, true, true, 0, 1, 5, RosterHint.OverrideKey)]
    [InlineData(-1, false, true, 0, 0, 0, RosterHint.Review)]
    [InlineData(-1, false, true, 0, 1, 1, RosterHint.Select)]
    [InlineData(-1, false, true, 0, 1, 12, RosterHint.None)]
    [InlineData(1, true, false, 0, 1, 0, RosterHint.None)]
    public void TheHelpLine(int type, bool allowed, bool selectable, int actor, int target, int action, RosterHint hint) =>
        Assert.Equal(hint, PointerRules.RosterHintOf(type, allowed, selectable, actor, target, action));

    [Fact]
    public void AKindSpellIsCastOnTheMemberClicked()
    {
        var facts = new Facts { Mode = SpellMode, Row = 0, Targetings = { [0] = 7 } };
        var seams = new Seams();
        RosterAction.Act(facts, seams, 0, 2);
        Assert.Equal([(0, ObjectRef.Creature(2).Value)], seams.Clicks);
        Assert.Equal(0, seams.Refused);
    }

    [Fact]
    public void AHarmfulSpellOrAnUnreadiedMemberIsRefused()
    {
        var seams = new Seams();
        RosterAction.Act(new Facts { Mode = SpellMode, Row = 0, Targetings = { [0] = 0 } }, seams, 0, 2);
        RosterAction.Act(new Facts { Mode = FightMode }, seams, 0, 2);
        RosterAction.Act(new Facts { Mode = UseMode }, seams, 0, 2);          // no item spell
        Assert.Empty(seams.Clicks);
        Assert.Equal(3, seams.Refused);
    }

    [Fact]
    public void AnotherGroupsMemberMustBeNearAndInSight()
    {
        var facts = new Facts { Mode = UseAllMode };
        var seams = new Seams { Groups = { [2] = 1 }, Distance = 2048f };
        RosterAction.Act(facts, seams, 0, 2);
        Assert.Equal(1, seams.Refused);                    // the give's reach is below 2048
        seams.Distance = 2047f;
        RosterAction.Act(facts, seams, 0, 2);
        Assert.Single(seams.Clicks);
        seams.Blocked = true;
        RosterAction.Act(facts, seams, 0, 2);
        Assert.Equal(2, seams.Refused);
    }

    [Fact]
    public void TheHideIsDoneOnlyOnOneself()
    {
        var facts = new Facts { Mode = SpecialMode, Special = 4 };
        var seams = new Seams();
        RosterAction.Act(facts, seams, 3, 3);
        RosterAction.Act(facts, seams, 3, 1);
        Assert.Equal([(3, ObjectRef.Creature(3).Value)], seams.Clicks);
        Assert.Equal(1, seams.Refused);
    }

    private sealed class Facts : IPointerFacts
    {
        public int Mode, Row = -1, Special;
        public bool Override;
        public Dictionary<int, int> Targetings { get; } = [];
        public Dictionary<int, short> Dead { get; } = [];

        public int SafeMode { get; set; }

        public bool SafeModeOverride => Override;

        public int ReadyMode(int member) => Mode;

        public int SpecialOperation(int member) => Special;

        public int ReadyTarget(int member) => 0;

        public int ReadySpellRow(int member) => Row;

        public int ReadyItemSlot(int member) => 0;

        public (int Kind, int Spell) Item(int member, int slot) => (0, 0);

        public int ItemSpellRow(int spellId) => -1;

        public int Targeting(int row) => Targetings.GetValueOrDefault(row);

        public TargetCreature Creature(int slot) => new(0, 0, Dead.GetValueOrDefault(slot), false);

        public PropKind? Prop(int objectSlot) => null;
    }

    private sealed class Seams : IRosterActionSeams
    {
        public Dictionary<int, int> Groups { get; } = [];
        public float Distance;
        public bool Blocked;
        public List<(int, uint)> Clicks { get; } = [];
        public int Refused;

        public int Group(int member) => Groups.GetValueOrDefault(member);

        public (float Distance, bool Blocked) Apart(int from, int to) => (Distance, Blocked);

        public void Click(int member, uint target) => Clicks.Add((member, target));

        public void Refuse() => Refused++;
    }
}

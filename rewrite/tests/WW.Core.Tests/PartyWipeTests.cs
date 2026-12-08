using WW.Core.Characters;
using WW.Core.Frame;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The party's end (<c>CheckPartyWipe_</c>) and the graveyard's roster (<c>PartyToTempleGraveyard_</c>); the expected values are as the original behaves (d6spoke.c
///, pccreate.c).
/// </summary>
public sealed class PartyWipeTests
{
    [Fact]
    public void AMemberAliveHoldsTheGraveTime()
    {
        var wipe = new PartyWipe();
        Assert.False(wipe.Check(Members(3, 0, 3), 1, 100));
        Assert.Equal(PartyWipe.StartMs, wipe.GraveTime);
        Assert.False(wipe.Over);
    }

    [Fact]
    public void WithNoMemberAliveTheGraveTimeRunsOutOnce()
    {
        var wipe = new PartyWipe();
        var dead = Members(3, 1, 3);                          // the dead and the stone
        for (var t = 0; t < 49; t++)
        {
            Assert.False(wipe.Check(dead, 1, 100));
        }
        Assert.Equal(100, wipe.GraveTime);
        Assert.True(wipe.Check(dead, 1, 100));                // not above the frame's milliseconds: the warning is due
        Assert.True(wipe.Over);
        Assert.False(wipe.Check(dead, 1, 100));               // the graveyard's state: no second warning
    }

    [Fact]
    public void AnotherPlayersMemberAliveDoesNotHoldIt() => Assert.True(new PartyWipe { GraveTime = 10 }.Check([(2, 0), (1, 3)], 1, 10));

    private static (int, short)[] Members(params short[] states) => [.. states.Select(s => (1, s))];

    [Fact]
    public void AnEmptyPartyIsWipedOutToo() => Assert.True(new PartyWipe { GraveTime = 10 }.Check([], 1, 10));

    [Fact]
    public void TheMembersThatWereOutLieDeadAtTheInnAndEverySlotIsFree()
    {
        var roster = new MemoryRoster();
        roster.Values[0] = Inn.OutOnAdventure;
        roster.Values[1] = Inn.InTheParty;
        roster.Values[2] = Inn.OutOnAdventure;
        roster.Records[0].HitPoints = 12;
        roster.Records[2].Petrified = 4;
        roster.Records[1].HitPoints = 9;
        var party = new TownParty();
        party.Add(new PartyMember());
        TownReturn.ToGraveyard(roster, party, [0, 2]);
        Assert.Empty(party.Members);
        Assert.All(roster.Values, v => Assert.Equal(Inn.AtTheInn, v));
        Assert.Equal((3, 0), ((int)roster.Records[0].Petrified, (int)roster.Records[0].HitPoints));
        Assert.Equal((4, 0), ((int)roster.Records[2].Petrified, (int)roster.Records[2].HitPoints));   // a state above 3 is kept
        Assert.Equal((0, 9), ((int)roster.Records[1].Petrified, (int)roster.Records[1].HitPoints));   // not out: untouched
        Assert.True(roster.HeaderWritten);
    }

    private sealed class MemoryRoster : IRoster
    {
        public PartyMember[] Records { get; } = [.. Enumerable.Range(0, RosterRules.Slots).Select(_ => new PartyMember())];

        public int[] Places { get; } = [.. Enumerable.Range(0, RosterRules.Slots).Select(s => s + 1)];

        public int[] Values { get; } = new int[RosterRules.Slots];

        public bool HeaderWritten { get; private set; }

        public PartyMember Read(int slot) => Records[slot];

        public void Write(int slot, PartyMember member, int value)
        {
            Records[slot] = member;
            Values[slot] = value;
        }

        public void WriteRecord(int slot, PartyMember member) => Records[slot] = member;

        public void WriteHeader() => HeaderWritten = true;
    }
}

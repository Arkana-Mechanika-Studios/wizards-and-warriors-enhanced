using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>An NPC's waiting runs keep their 16 entries as the original's record does: a dropped entry's place past the count keeps its last values.</summary>
public sealed class WaitQueueTests
{
    private static ScriptWait Wait(short member, short kind, short resume, int ms) => new() { Member = member, Kind = kind, Resume = resume, MsLeft = ms };

    [Fact]
    public void AGreetingTakenLeavesItsEntryInPlace()
    {
        // the playthrough's encounter NPCs (creatures 113 and 114): a greeting queued, then run and dropped; the saved record holds the greeting past the count 0
        var q = new WaitQueue { Wait(0, 1, 0, 0) };
        q.RemoveAt(0);
        Assert.Empty(q);
        Assert.Equal(new WaitEntry(0, 1, 0, 0, 0, 0), q.EntriesNow()[0]);
    }

    [Fact]
    public void ADropMovesTheLaterEntriesDownAndLeavesTheLastOne()
    {
        var q = new WaitQueue { Wait(1, 0, 10, 500), Wait(2, 1, 20, 0), Wait(3, 0, 30, 900) };
        q[0].MsLeft = 450;                                     // a timed wait runs down in place
        q.RemoveAt(1);
        var e = q.EntriesNow();
        Assert.Equal(new WaitEntry(1, 0, 10, 450, 0, 0), e[0]);
        Assert.Equal(new WaitEntry(3, 0, 30, 900, 0, 0), e[1]);
        Assert.Equal(new WaitEntry(3, 0, 30, 900, 0, 0), e[2]);   // the old last place: q[j] = q[j + 1] stops at the new count
    }

    [Fact]
    public void AClearSetsTheCountOnlyAndAnAddZeroesItsTenthByteDword()
    {
        var q = new WaitQueue();
        q.TakeEntries([.. Enumerable.Repeat(new WaitEntry(7, 7, 7, 7, 7, 7), NpcMind.QueueSize)]);
        q.Add(Wait(4, 0, 5, 60));
        q.Clear();
        var e = q.EntriesNow();
        Assert.Equal(new WaitEntry(4, 0, 5, 60, 0, 7), e[0]);
        Assert.Equal(new WaitEntry(7, 7, 7, 7, 7, 7), e[1]);
    }
}

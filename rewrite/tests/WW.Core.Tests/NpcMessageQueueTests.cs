using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>
/// The message queue keeps its tables' 129 places as the original's eight arrays do (a popped message's place past the count keeps its values, a message
/// moved to the front is parked at the count's place), and the message globals are one set the guildmasters' talk and a level's load share.
/// </summary>
public sealed class NpcMessageQueueTests
{
    private static NpcMessage Line(int npc, int resume, int id, string text = "x") =>
        new() { Text = System.Text.Encoding.Latin1.GetBytes(text), Npc = npc, Member = 0, Resume = resume, Answers = 0, Line = -1, Response = 0, Id = id };

    private static (int Npc, int Resume, int Id) Of(NpcMessage m) => (m.Npc, m.Resume, m.Id);

    [Fact]
    public void APopMovesTheLaterMessagesDownAndLeavesTheLastPlace()
    {
        // PopNPCMSG_: the later messages move down one place, npcMsg[npcMsgIDX] = 0, the other seven tables keep the last message's values there
        var q = new NpcMessageQueue { Line(105, 3, 2), Line(105, 0, 0), Line(106, 4, 3) };
        q[0].Resume = 0;                                       // a question shown loses its resume in place (npcMsgNPCMDR[0] = 0)
        q.RemoveAt(0);
        var p = q.PlacesNow();
        Assert.Equal(2, q.Count);
        Assert.Equal((105, 0, 0), Of(p[0]));
        Assert.Equal((106, 4, 3), Of(p[1]));
        Assert.Equal((106, 4, 3), Of(p[2]));
        Assert.Null(p[2].Text);
        Assert.Equal((0, 0, 0), Of(p[3]));                     // a place never written: the program's start's zeros
    }

    [Fact]
    public void AMessageMovedToTheFrontIsParkedAtTheCount()
    {
        // CheckNpcMsgQueue_: MoveNPCMSG_(npcMsgIDX, i), the ones before it down one, MoveNPCMSG_(0, npcMsgIDX)
        var q = new NpcMessageQueue { Line(105, 0, 0, "a"), Line(106, 0, 0, "b"), Line(107, 5, 4, "c") };
        q.MoveToFront(2);
        var p = q.PlacesNow();
        Assert.Equal([107, 105, 106, 107], p.Take(4).Select(m => m.Npc));
        Assert.Equal("c", System.Text.Encoding.Latin1.GetString(p[3].Text!));
        Assert.Equal([107, 105, 106], q.Select(m => m.Npc));
    }

    [Fact]
    public void AClearSetsTheCountAndTheTextsOnly()
    {
        var q = new NpcMessageQueue { Line(21, 2, 2), Line(21, 0, 0) };
        q.Clear();
        var p = q.PlacesNow();
        Assert.Empty(q);
        Assert.Equal((21, 2, 2), Of(p[0]));
        Assert.Null(p[0].Text);
    }

    [Fact]
    public void AGuildmastersVisitForgetsTheAwaitedIdsButNotTheirSpeakers()
    {
        // InitGM_ and DoneGM_: gMsgMDRID 1, PurgeMSGID_ (gMsgID only), npcMsgIDX 0
        var t = new MessageTables();
        t.Ids.Last = 9;
        t.Ids.Add(9, 114);
        t.Queue.Add(Line(114, 7, 9));
        t.ClearForGuildmaster();
        Assert.Equal(1, t.Ids.Last);
        Assert.Equal(0, t.Ids.Ids[0]);
        Assert.Equal(114, t.Ids.Speakers[0]);
        Assert.Empty(t.Queue);
        // the guildmaster's own line takes the next id with its number as the speaker, in the first free place
        Assert.Equal(2, t.Ids.Allocate(5, 21));
        Assert.Equal((2, 21), (t.Ids.Ids[0], t.Ids.Speakers[0]));
    }

    [Fact]
    public void ALevelLoadedWithoutASegmentGoesOnWithTheIdsAndTheTables()
    {
        // NpcInitSpoke_ sets gMsgMDRID and npcMsgIDX only; SegRead_NPCMSGQueue_ reads the rest, and the tables only with a message to read
        var t = new MessageTables();
        t.Ids.Add(4, 21);
        t.Ids.Last = 4;
        t.Queue.Add(Line(21, 3, 4));
        t.EnterLevel(null, [], [], 0, null);
        Assert.Equal((1, 4, 21), (t.Ids.Last, t.Ids.Ids[0], t.Ids.Speakers[0]));
        Assert.Empty(t.Queue);
        Assert.Equal((21, 3, 4), Of(t.Queue.PlacesNow()[0]));

        // a segment with an empty queue sets the ids, not the tables
        t.EnterLevel(10, [0, 7], [5, 3], 0, null);
        Assert.Equal((10, 0, 7, 5, 3), (t.Ids.Last, t.Ids.Ids[0], t.Ids.Ids[1], t.Ids.Speakers[0], t.Ids.Speakers[1]));
        Assert.Equal((21, 3, 4), Of(t.Queue.PlacesNow()[0]));

        // a segment with messages sets the tables whole and the queue
        var places = Enumerable.Range(0, NpcMessageQueue.Places).Select(i => i == 0 ? Line(105, 6, 11, "hi") : new NpcMessage { Npc = 0, Member = 0, Line = 0 }).ToList();
        t.EnterLevel(11, [11], [105], 1, places);
        Assert.Equal((105, 6, 11), Of(Assert.Single(t.Queue)));
        Assert.Equal((0, 0, 0), Of(t.Queue.PlacesNow()[1]));
    }
}

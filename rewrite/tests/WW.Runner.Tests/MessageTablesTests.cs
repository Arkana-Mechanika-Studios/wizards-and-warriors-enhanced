using WW.Content.Saves;
using WW.Core.Screens;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// The NPCs' and the guildmasters' message globals are one set for the program: a guildmaster's lines go into the
/// table the walk uses, a visit's start and end forget the awaited ids but not their speakers or the queue's places, and a level the party never visited
/// goes on with them and writes them in its segment.
/// </summary>
public sealed class MessageTablesTests(ITestOutputHelper output)
{
    private const int IshadNha = 1, FarGate = 1;

    [Fact]
    public void AGuildmastersTalkReachesTheNextFreshLevelThroughTheOneTable()
    {
        if (BuildingTests.Open() is not { } town || WalkGameTests.GameFolder() is not { } game)
        {
            return;
        }
        var tables = town.Messages;
        tables.Ids.Ids[0] = 77;                                // an id the walk before left awaited: a visit forgets it
        town.OpenBuilding(GameStage.TownHall);
        var talk = town.Building!.Talk;
        Assert.DoesNotContain(77, tables.Ids.Ids);
        BuildingTests.Quiet(town, BuildingTests.Turn(town));
        var said = tables.Queue.PlacesNow().TakeWhile(p => p.Npc == talk.Number).Count();
        var speakers = tables.Ids.Speakers.ToArray();
        output.WriteLine($"the hall's guildmaster {talk.Number}: {said} places with its lines, last id {tables.Ids.Last}, speakers {string.Join(",", speakers.Where(s => s != 0))}");
        Assert.True(said > 0, "no line of the guildmaster's reached the program's queue");
        Assert.Contains(talk.Number, speakers);

        // DoneGM_: the visit's end forgets the ids, keeps their speakers and the places
        town.Building.Leave();
        BuildingTests.Turn(town);
        Assert.Null(town.Building);
        Assert.Equal(1, tables.Ids.Last);
        Assert.All(tables.Ids.Ids, id => Assert.Equal(0, id));
        Assert.Equal(speakers, tables.Ids.Speakers);
        Assert.Empty(tables.Queue);

        // a level never visited (no segment): NpcInitSpoke_ alone, the walk goes on with the town's table and writes the speakers in its segment
        var (spoke, entry) = TownGates.Leads(IshadNha, FarGate, 0);
        var start = NewGameWorld.Start(new FolderGameFiles(game), town.Party, town.Roster, spoke, NewGameWorld.StartSeconds(), 1);
        Assert.Null(start.Game.MessageIds);
        var walk = new WalkGame(start, TownGates.Place(spoke, entry, default), town);
        Assert.Same(tables, walk.World.Npcs.Messages.Tables);
        Assert.Equal(talk.Number, walk.World.Npcs.Messages.Queue.PlacesNow()[0].Npc);
        var written = SegmentReader.Parse(SegmentWriter.Write(LevelArchive.Segment(walk.World, start.Save!.Segment!))).MessageIds!;
        Assert.Equal((1, 0), (written.Last, written.Queued));
        Assert.Equal(speakers, written.Npcs);
    }
}

using WW.Content.Saves;
using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The party moves into another segment at the frame's end when an event's LOADSEGMENT asks for one (NewSpokeSegment_).</summary>
public sealed class SegmentChangeTests
{
    // the crypt's way out (trigger 1 of level 1): segment 0, BSP 0, switch 1 with status 0, bound area 1
    private static readonly SegmentRequest CryptExit = new(0, 0, 1, 0, 1);

    private static WalkGame? Crypt()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The segment change needs WW_GAME_DIR.");
            return null;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "crypt-game00.sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The segment change needs crypt-game00.sav.");
            return null;
        }
        return new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder)));
    }

    [Fact]
    public void TheCryptsWayOutLoadsLevelZeroWithThePartyInTheSameRoomAndWritesTheCrypt()
    {
        if (Crypt() is not { } game)
        {
            return;
        }
        var before = game.World;
        var places = before.World.Party.Select(m => before.Creatures[m].Position).ToArray();
        var seed = before.RandomSeed;
        before.Events!.DeedState.Segment = CryptExit;
        game.Frame(new FrameInput(1, 45, 0, 320, 200, 0));
        var after = game.World;
        Assert.NotSame(before, after);
        Assert.Equal(0, after.Events!.World.States.Spoke);
        // CRYPTA (level 1, BSP 1) and level 0's crypt (BSP 0) have one origin: the members stand where they stood, filed in the new grid
        Assert.Equal(places, after.World.Party.Select(m => after.Creatures[m].Position).ToArray());
        Assert.All(after.World.Party, m => Assert.True(after.World.CreatureObjects.ContainsKey(m)));
        // the request as the move leaves it, and the switch set without a hit: switch 1 off, its world state 3 off
        Assert.Equal(new SegmentRequest(0, 0, -1, 0, 1), after.Events.DeedState.Segment);
        Assert.Equal(0, after.Events.World.Switches[1].On);
        Assert.Equal(0, after.Events.World.States[3]);
        // the crypt was written as its segment for the way back in; the generator went on (no reseed), drawing only the new level's load
        Assert.NotNull(game.Folder.Segment(1));
        Assert.NotEqual(seed, after.RandomSeed);
        for (uint f = 2; f < 40; f++)
        {
            game.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
        }
        Assert.Same(after, game.World);
    }
}

using WW.Content.Saves;
using WW.Core;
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

    // the crypt's exit room, inside bound area 1 (x 280,320 to 289,792, z 146,432 to 153,600) on its floor, west of the double door; the fixture's own place
    // (291,000, 149,900) is east of the door, outside the room
    internal static readonly Vec3 ExitRoom = new(285000f, 2080.5f, 150000f);

    // the crypt's lever ring: switch 21 sets world state 93, which trigger 1 watches (any change)
    private const int LeverState = 93;

    private static WalkGame? Crypt(Vec3? at = null)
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
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder));
        if (at is { } place)
        {
            start = start with { Game = start.Game with { Members = [.. start.Game.Members.Select(m => m with { Position = place })] } };
        }
        return new WalkGame(start);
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

    /// <summary>
    /// The crypt's way out as the level's own event takes it: trigger 1 (on any change of world state 93, the lever's) opens the double door when the state is
    /// set; when it is cleared it closes the door and, only with every member inside bound area 1 (the exit room, IFALLINBOUND), waits a second and asks
    /// LOADSEGMENT 0, 0, 1, 0, 1. The party arrives in level 0's copy of the room and walks on (v16b: the party that "could not walk" after the change
    /// was a test's, sent to level 0 from the fixture's place behind the door, where the event never sends it).
    /// </summary>
    [Fact]
    public void TheCryptsWayOutFromTheExitRoomTakesThePartyToLevelZeroWhereItWalks()
    {
        if (Crypt(ExitRoom) is not { } game)
        {
            return;
        }
        var before = game.World;
        uint n = 1;
        void Frames(int count, WalkButtons held = WalkButtons.None)
        {
            for (var i = 0; i < count; i++)
            {
                game.Frame(new FrameInput(n++, 45, (ushort)held, 320, 200, -1));
            }
        }
        Frames(5);
        before.Events!.World.States[LeverState] = 1;   // the lever pulled: the door opens
        Frames(100);
        Assert.Same(before, game.World);
        before.Events.World.States[LeverState] = 0;    // the lever back: the door closes, the party all in the room, the way out a second later
        Frames(100);
        var after = game.World;
        Assert.NotSame(before, after);
        Assert.Equal(0, after.Events!.World.States.Spoke);
        Assert.Equal(new SegmentRequest(0, 0, -1, 0, 1), after.Events.DeedState.Segment);
        var steered = after.Steered;
        Assert.Equal(0, after.InteriorOf(steered));       // level 0's crypt (BSP 0)
        var from = after.Creatures[steered].Position;
        Frames(40, WalkButtons.Forward);
        var to = after.Creatures[steered].Position;
        Assert.True(Flat(from, to) > 1000f, $"the party walked from {from} only to {to}");
    }

    /// <summary>
    /// With the party behind the door (the fixture's place, outside the exit room) the lever's way back closes the door and does not ask the way out: the
    /// event sets the lever ring on again (SETSWITCH 21, 1) and the party stays in the crypt.
    /// </summary>
    [Fact]
    public void TheCryptsLeverDoesNotTakeAPartyOutsideTheExitRoom()
    {
        if (Crypt() is not { } game)
        {
            return;
        }
        var before = game.World;
        Assert.False(before.Events!.World.BoundAreas[1].Contains(before.Creatures[before.Steered].Position));
        uint n = 1;
        for (var i = 0; i < 205; i++)
        {
            if (i == 5)
            {
                before.Events.World.States[LeverState] = 1;
            }
            if (i == 105)
            {
                before.Events.World.States[LeverState] = 0;
            }
            game.Frame(new FrameInput(n++, 45, 0, 320, 200, -1));
        }
        Assert.Same(before, game.World);
        Assert.Equal(1, before.Events.World.States.Spoke);
        Assert.Equal(1, before.Events.World.States[LeverState]);
    }

    private static float Flat(Vec3 a, Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));
}

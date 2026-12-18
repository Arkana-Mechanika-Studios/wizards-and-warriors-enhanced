using WW.Core.PartyMovement;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The view's pitch (issue #4: "looking fully up or down, forward moves backward"). The original keeps a member's view within 290 steps of a 1,024-step turn
/// each way (102 degrees: 12 past straight up or down), by the keys and the mouse alike, and so do we. Its step is turned by the member's matrix, which takes the
/// view's pitch (MoveInTheWorld_), so at the limit forward goes the other way across the ground: the original's own behaviour, kept in the Classic rules; the Fixed rules stop the view short of vertical (switch V-pitch). The original's own run looking
/// up and down ends both looks at that pitch (its view matrix's 0.978, -0.209 and -0.979, -0.206).
/// </summary>
// orig: UpdatePCCamRot_ (monster.c): +290 (0x43910000) going up, -290 (the float) going down; ScrollCamUD_ (d6spoke.c): 0x122
// orig: MoveInTheWorld_ (monster.c): a member takes its view's pitch and roll, the step is turned by its matrix
public sealed class CameraPitchTests
{
    private const float Limit = 290f;
    private const int Frames = 400;

    [Fact]
    public void TheViewStopsAt290StepsEachWayAndForwardFollowsTheTippedViewAsTheOriginals()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var level = Walked(new WalkGame(start), 0);
        var up = LookAndWalk(start, WalkButtons.LookUp, level);
        var down = LookAndWalk(start, WalkButtons.LookDown, level);
        Assert.Equal(Limit, Math.Abs(up));
        Assert.Equal(-up, down);
    }

    /// <summary>
    /// The Fixed rules (switch V-pitch): the view stops at 248 steps each way, short of straight up or down, so it never turns over (its up stays up); walking
    /// forward on the ground at the limit goes the way a level view's walk goes, as far.
    /// </summary>
    [Fact]
    public void TheFixedRulesStopTheViewShortOfVerticalAndForwardFollowsTheHeading()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } classic)
        {
            return;
        }
        var start = classic with { Game = classic.Game with { GameRules = GameRules.Fixed } };
        var level = Walked(new WalkGame(start), 0);
        var stopped = new List<float>();
        foreach (var look in new[] { WalkButtons.LookUp, WalkButtons.LookDown })
        {
            var game = new WalkGame(start);
            var world = game.World;
            uint n = 0;
            for (var i = 0; i < Frames; i++)
            {
                WalkAttachmentsAndEffectsTests.Frame(game, ref n, look);
                Assert.True(Math.Abs(world.Motion.CameraRotation[world.Steered].X) <= PartySteering.FixedPitchLimit);
            }
            stopped.Add(world.Motion.CameraRotation[world.Steered].X);
            Assert.Equal(PartySteering.FixedPitchLimit, Math.Abs(stopped[^1]));
            // the view is not turned over: its up row still points up
            Assert.True(world.Camera.Orientation.M11 > 0f, $"{look}: the view's up {world.Camera.Orientation.M11}");
            var (dx, dz) = Walked(game, n);
            var along = (dx * level.X + dz * level.Z) / (level.X * level.X + level.Z * level.Z);
            Assert.True(along is > 0.95f and < 1.05f, $"{look}: forward moved {dx:F0}, {dz:F0}; level {level.X:F0}, {level.Z:F0}");
        }
        Assert.Equal(-stopped[0], stopped[1]);
    }

    // the look held until it stops, then forward walked: the pitch it stopped at
    private static float LookAndWalk(WalkStart start, WalkButtons look, (float X, float Z) level)
    {
        var game = new WalkGame(start);
        var world = game.World;
        var member = world.Steered;
        uint n = 0;
        for (var i = 0; i < Frames; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n, look);
        }
        var pitch = world.Motion.CameraRotation[member].X;
        // past vertical the view is turned over: its up row points down
        Assert.True(world.Camera.Orientation.M11 < 0f, $"{look}: the view's up {world.Camera.Orientation.M11}");
        // held there: more of the same look does not move it
        WalkAttachmentsAndEffectsTests.Frame(game, ref n, look);
        Assert.Equal(pitch, world.Motion.CameraRotation[member].X);
        // forward follows the tipped view: past straight up or down its part across the ground points back, against a level view's walk
        var (dx, dz) = Walked(game, n);
        Assert.True(dx * level.X + dz * level.Z < 0, $"{look}: forward moved {dx:F0}, {dz:F0}; level {level.X:F0}, {level.Z:F0}");
        Assert.Equal(pitch, world.Motion.CameraRotation[member].X);
        return pitch;
    }

    // forward held for a second: how far the steered member went across
    private static (float X, float Z) Walked(WalkGame game, uint n)
    {
        var c = game.World.Creatures[game.World.Steered];
        var from = c.Position;
        for (var i = 0; i < 60; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n, WalkButtons.Forward);
        }
        return (c.Position.X - from.X, c.Position.Z - from.Z);
    }
}

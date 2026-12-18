using System.Numerics;
using WW.HostApi;

namespace WW.Host.Tests;

// new: Follow a real click to a stop, including the coast after releasing
// movement. Exercise the guest's decoded picture and the host's target check.
public sealed partial class StrategicWalkTests
{
    [Theory]
    [InlineData(-1, 310, 62)]
    [InlineData(-1, 312, 78)]
    [InlineData(0, 310, 62)]
    [InlineData(1, 310, 62)]
    [InlineData(-1, 196, 94)]
    [InlineData(1, 196, 94)]
    [InlineData(-1, 323, 134)]
    [InlineData(-1, 170, 62)]
    [InlineData(0, 170, 62)]
    [InlineData(1, 170, 62)]
    [InlineData(-1, 170, 133)]
    [InlineData(0, 170, 133)]
    [InlineData(1, 170, 133)]
    [InlineData(-1, 248, 49)]
    [InlineData(1, 248, 49)]
    public void TheTowerWalkSurvivesSharpTurnsTreesAndOrbit(int seat, int x, int y)
        => WalkToMarker(seat, (x, y), "save100-game00", [90876, 5709, 21878, 319]);

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void ALowWallClickStopsOnTheNearSideOfTheCryptStairs(int seat)
        => WalkToMarker(seat, (210, 93), "crypt-game00", [303580, -7136, 204032, 256],
            goal => Assert.True(goal.X < 305044 && goal.Y < -7100));

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void LongTowerWalkReachesTheDistantSlope(int seat)
        => WalkToMarker(seat, (170, 23), "save100-game00", [90876, 5709, 21878, 319],
            goal => Assert.True(goal.X > 113000), zoomOut: true);

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void ClimbTwinStairsToTheUpperLanding(int seat)
        => WalkToMarker(seat, (241, 20), "crypt-game00", [303580, -7136, 204032, 256],
            goal => Assert.InRange(goal.Y, -5121, -5119), zoomOut: true);

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void ReturnFlightTurnsDownToTheLowerLanding(int seat)
        => WalkToMarker(seat, (330, 160), "save100-game00", [274120, 4928, 154500, 256],
            goal => Assert.InRange(goal.Y, 3295, 3297));

    [Fact]
    public void HighFacesAndHiddenFloorsNeverOfferGroundBehindTheStairs()
    {
        if (Open("crypt-game00", [303580, -7136, 204032, 256]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = drawing.Scene = Settle(game);
        var view = Strategic(scene, game, drawing);
        Assert.Null(drawing.GroundAt(view, (188, 55), Size));
        Assert.Null(drawing.GroundAt(view, (170, 74), Size));
        GC.KeepAlive(game);
    }

    private static void WalkToMarker(int seat, (int X, int Y) pixel, string save, float[] placement,
        Action<Vector3>? checkGoal = null, bool zoomOut = false)
    {
        if (Open(save, placement) is not { } play) return;
        var (game, assets) = play;
        if (seat >= 0) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        using var drawing = Drawing(game, assets);
        var camera = new FollowCamera(CameraMode.Strategic);
        var walk = new StrategicWalk();
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var input = Idle;
        var goal = Vector3.Zero;
        var feet = Vector3.Zero;
        var stopped = 0;
        for (uint frame = 0; frame < (zoomOut ? 420 : 180); frame++)
        {
            var idle = Idle with { FrameNumber = frame };
            input = input with { FrameNumber = frame };
            var output = seat < 0 ? game.Frame(input) : game.PlaySeats(player =>
                player.Number == seat ? game.CheckTarget(input, player.TargetRevision) : idle)[seat];
            if (frame < 4) continue;
            var scene = drawing.Scene = output.Scene;
            var overlay = seat < 0 ? game.LastOverlay : game.Seats[seat].LastOverlay;
            var keys = frame == 22 ? default(CameraKeys) with { OrbitPixels = 160 } : default;
            var wheel = zoomOut && frame == 4 ? -12 : 0;
            var view = camera.View(scene, overlay, drawing.CameraSpace, keys, 0.033f, wheel, game.SoloPoseFrame);
            var at = Body(scene, view.Subject!.Value.Slot).Position;
            feet = new Vector3(at.X, at.Y, at.Z);
            if (frame == 4)
            {
                var click = Assert.IsType<Vector3>(((IWalkDrawing)drawing).GroundAt(view, pixel, Size));
                var room = view.Subject.Value.Strategy!.Value.Room;
                var route = new StrategicRoute();
                drawing.CameraSpace.ScanWalk(scene, room, feet, click, route.Surface);
                Assert.True(route.Plan(room, scene.Water, click));
                goal = route.Destination;
                Assert.InRange(Vector2.Distance(new(click.X, click.Z), new(goal.X, goal.Z)), 0, 2 * WalkSurface.Radius);
                checkGoal?.Invoke(goal);
            }
            var press = frame == 4 ? Click : idle;
            if (seat == 1) input = GuestControl(game, guest, drawing, output, overlay, pixel, press, keys, wheel);
            else
            {
                view = walk.Show(scene, view, overlay);
                if (frame == 4) press = press with { PickedObjectId = drawing.World(scene, overlay, view, "", pixel, true) };
                Assert.False(view.Destination is { Blocked: true });
                if (frame == 5) Assert.Equal(goal, view.Destination!.Value.Point);
                input = walk.Input(press, drawing, pixel, Size);
            }
            if (frame == 4) Assert.Equal(WalkCommands.StrategicStep, input.Commands);
            stopped = input.Commands == WalkCommands.None ? stopped + 1 : 0;
            if (stopped >= 18) break;
        }
        Assert.True(stopped >= 18);
        Assert.InRange(Vector3.Distance(feet, goal), 0, 225);
    }
}

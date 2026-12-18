using System.Numerics;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Tests;

// new: Start from a real model pixel in each seat and let the simulation
// open the door or move the platform. No test moves a panel by hand.
public sealed partial class StrategicWalkTests
{
    private const string Temple = "made-fix4b-lift2";

    [Theory]
    [InlineData(-1, 3)]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    public void EitherLeafStartsAProximityDoorCrossing(int seat, int model)
    {
        if (Open("door-game01") is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, seat, ScenePick.BspModel(0, model), 120);
        Assert.InRange(feet.X, 280850, 281400);
        Assert.InRange(feet.Z, 150020, 150520);
        Assert.Equal(0, presses);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void TempleDoorUsesTheReachableLeverOnce(int seat)
    {
        if (Open(Temple, [273220, -14304, 307712, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, seat, ScenePick.BspModel(2, 98), 115);
        Assert.InRange(feet.X, 275850, 276350);
        Assert.Equal(1, presses);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void WalkOntoTheTempleLiftRideAndLeaveIt(int seat)
    {
        if (Open(Temple, [275530, -14304, 307712, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, seat, ScenePick.BspModel(2, 96), 950, returnTrip: true);
        Assert.InRange(feet.Y, -14305, -14302);
        Assert.InRange(feet.X, 275350, 275700);
        Assert.Equal(1, presses);
    }

    [Fact]
    public void StrategicPassageWaitsForAnotherPlayerStraddlingTheLift()
    {
        if (Open(Temple, [275840, -14304, 307712, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, 0, ScenePick.BspModel(2, 96), 140);
        Assert.True(feet.X > 279000);
        Assert.InRange(feet.Y, -14305, -14302);
        Assert.Equal(0, presses);
    }

    [Fact]
    public void StrategicPassageCannotUseTheLeverThroughTheClosedCryptDoor()
    {
        if (Open("crypt-game00") is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = drawing.Scene = Settle(game);
        var walk = new StrategicWalk();
        var view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var order = walk.Input(Click with { PickedObjectId = ScenePick.BspModel(1, 51) }, drawing, (269, 63), Size);
        Assert.Equal(WalkCommands.None, order.Commands);
        Assert.Equal(0, order.PressedButtons);
        Assert.True(walk.Show(scene, view, game.LastOverlay).Destination?.Blocked);
        GC.KeepAlive(game);
    }

    [Fact]
    public void StrategicPassageStartsOnlyOnceForTwoSimultaneousRequests()
    {
        if (Open(Temple) is not { } play) return;
        var game = play.Game;
        game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        var frames = game.Frames([Idle, Idle]);
        var platform = ScenePick.BspModel(2, 96);
        var control = frames[0].Scene.PassageSpan.ToArray().Single(p => p.Pick == platform).Control;
        Assert.True(control >= 0);
        var request = Idle with { PickedObjectId = control, Commands = WalkCommands.StartPassage };
        for (uint frame = 1; frame < 20; frame++)
        {
            var input = (frame <= 2 ? request : Idle) with { FrameNumber = frame };
            frames = game.PlaySeats(player => game.CheckTarget(input, player.TargetRevision));
        }
        foreach (var output in frames)
        {
            var lift = output.Scene.PassageSpan.ToArray().Single(p => p.Pick == platform);
            Assert.True(lift.Offset > 1000);
            Assert.Equal(ScenePick.None, lift.Control);
        }
        Assert.Equal(1, game.World.Events!.World.States[84]);
        GC.KeepAlive(game);
    }

    [Fact]
    public void StrategicPassageRechecksTheLockAfterThePicture()
    {
        if (Open(Temple) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = drawing.Scene = Settle(game);
        var walk = new StrategicWalk();
        walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var input = walk.Input(Click with { PickedObjectId = ScenePick.BspModel(2, 96) }, drawing, (240, 150), Size);
        Assert.Equal(WalkCommands.StartPassage, input.Commands);
        var events = game.World.Events!.World;
        events.Switches[55].KeyItem = 65;
        for (uint frame = 5; frame <= 20; frame++)
            scene = game.Frame((frame == 5 ? input : Idle) with { FrameNumber = frame }).Scene;
        Assert.Equal(0, events.States[84]);
        Assert.Equal(0, events.Switches[55].On);
        Assert.DoesNotContain(scene.PassageSpan.ToArray(), p => p.Pick == ScenePick.BspModel(2, 96));
        GC.KeepAlive(game);
    }

    [Fact]
    public void StrategicPassageCancellationLeavesTheMovingLiftAlone()
    {
        if (Open(Temple) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var walk = new StrategicWalk();
        var scene = drawing.Scene = Settle(game);
        var view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var pixel = (240, 150);
        var press = Click with { PickedObjectId = ScenePick.BspModel(2, 96) };
        var input = walk.Input(press, drawing, pixel, Size);
        Assert.Equal(WalkCommands.StartPassage, input.Commands);
        walk.Show(scene, view, game.LastOverlay, repeated: true);
        Assert.Equal(WalkCommands.None, walk.Input(Idle, drawing, pixel, Size).Commands);
        for (uint frame = 5; frame <= 35; frame++)
        {
            scene = drawing.Scene = game.Frame(input with { FrameNumber = frame }).Scene;
            view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
            if (frame == 12) Assert.True(view.Destination?.Waiting);
            if (frame > 12) Assert.Null(view.Destination);
            var cancel = Idle with { Pointer = PointerButtons.RightPressed | PointerButtons.RightHeld };
            input = walk.Input(frame == 12 ? cancel : Idle, drawing, pixel, Size);
            Assert.Equal(Idle, input);
        }
        Assert.True(scene.ObjectSpan[0].Position.Y > -12500);
        GC.KeepAlive(game);
    }

    private static (Vector3 Feet, int Presses) Cross(WalkGame game, SceneAssets assets, int seat, int pick, int frames,
        bool returnTrip = false, bool extend = false)
    {
        if (seat >= 0) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        var picture = new Framebuffer(Size.Width, Size.Height);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        var camera = new FollowCamera(CameraMode.Strategic);
        var walk = new StrategicWalk();
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var input = Idle;
        var pixel = Road;
        var presses = 0;
        var feet = Vector3.Zero;
        for (uint frame = 0; frame < frames; frame++)
        {
            input = input with { FrameNumber = frame };
            var companion = Idle with { FrameNumber = frame };
            // Only one body fits between this deck and the closed door.
            // Once the lift is down, the waiting player boards and steps
            // aside. The rider must hold still until the landing clears.
            if (returnTrip && seat >= 0)
            {
                var step = frame switch
                {
                    >= 865 and < 883 => WalkButtons.Forward,
                    >= 883 and < 905 => WalkButtons.StepLeft,
                    _ => WalkButtons.None,
                };
                companion = companion with { PressedButtons = (ushort)step };
            }
            var output = seat < 0 ? game.Frame(input) : game.PlaySeats(player =>
                player.Number == seat ? game.CheckTarget(input, player.TargetRevision) : companion)[seat];
            if (frame < 4) continue;
            var scene = drawing.Scene = output.Scene;
            var overlay = seat < 0 ? game.LastOverlay : game.Seats[seat].LastOverlay;
            var turn = returnTrip && frame == 455;
            var keys = turn ? default(CameraKeys) with { OrbitPixels = 480 } : default;
            var view = camera.View(scene, overlay, drawing.CameraSpace, keys, 0.033f, 0, game.SoloPoseFrame);
            var position = Body(scene, view.Subject!.Value.Slot).Position;
            feet = new Vector3(position.X, position.Y, position.Z);
            var press = Idle with { FrameNumber = frame };
            if (turn)
            {
                Assert.InRange(feet.Y, 12250, 13200);
                Assert.True(feet.X > 282000, $"Still on the platform at {feet}");
            }
            if (frame == 4 || turn)
            {
                drawing.World(scene, overlay, view, "", null, true);
                pixel = Assert.IsType<(int, int)>(TacticalPicks.VisiblePixel(picture, pick));
                press = Click with { FrameNumber = frame, PickedObjectId = pick };
                if (extend) press = press with { PressedButtons = (ushort)(WalkButtons.Use | WalkButtons.Run) };
            }
            if (seat == 1) input = GuestControl(game, guest, drawing, output, overlay, pixel, press, keys);
            else
            {
                view = walk.Show(scene, view, overlay);
                Assert.False(view.Destination is { Blocked: true }, $"Blocked on frame {frame} at {feet}");
                input = walk.Input(press, drawing, pixel, Size);
            }
            if (input.Commands == WalkCommands.StartPassage) presses++;
            if (returnTrip && seat >= 0 && frame is >= 856 and <= 879)
            {
                Assert.Equal(WalkCommands.None, input.Commands);
                Assert.InRange(feet.X, 278600, 279000);
            }
            if (feet.Y is > -13000 and < 12000 && pick == ScenePick.BspModel(2, 96))
                Assert.Equal(WalkCommands.None, input.Commands);
            if (pick == 1100 && (frame is > 4 and < 42 || feet.Y is > 6250 and < 9150))
                Assert.Equal(WalkCommands.None, input.Commands);
        }
        GC.KeepAlive(game);
        return (feet, presses);
    }
}

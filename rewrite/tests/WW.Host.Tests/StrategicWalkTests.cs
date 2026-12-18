using System.Numerics;
using WW.HostApi;
using WW.Net;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

// new: Exercise real ground picks and movement in the same saves used for the camera comparisons.
[Collection("console")]
public sealed partial class StrategicWalkTests
{
    private static readonly (int Width, int Height) Size = (480, 270);
    private static readonly (int X, int Y) Road = (240, 190);
    private static readonly FrameInput Idle = new(0, 33, 0, 320, 200, ScenePick.None) { PickSource = PickSource.Tactical };
    private static readonly FrameInput Click = Idle with
    {
        PressedButtons = (ushort)WalkButtons.Use,
        Pointer = PointerButtons.LeftPressed | PointerButtons.LeftHeld,
    };

    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, false)]
    [InlineData(false, 0, true)]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, true)]
    [InlineData(false, 0, false, 84, 178)]
    [InlineData(true, 0, false, 84, 178)]
    [InlineData(true, 1, false, 84, 178)]
    [InlineData(false, 0, false, 98, 52)]
    [InlineData(true, 1, false, 98, 52)]
    [InlineData(false, 0, false, 210, 122)]
    public void OneClickWalksTheSelectedSeatAndStops(bool network, int seat, bool crypt, int x = 240, int y = 190)
    {
        // The crypt destination lies past the corner of the left staircase.
        // Road includes a gentle uphill click and a long walk past the gate.
        var start = crypt ? new Vector3(303580, -7136, 204032) : new Vector3(210535, 32, 87513);
        var pixel = crypt ? (294, 48) : (x, y);
        var save = crypt ? "crypt-game00" : "save100-game00";
        if (Open(save, [start.X, start.Y, start.Z, crypt ? 256 : 650]) is not { } play) return;
        var (game, assets) = play;
        if (network) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        using var drawing = Drawing(game, assets);
        var camera = new FollowCamera(CameraMode.Strategic);
        var walk = new StrategicWalk();
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var input = Idle;
        Vector3? goal = null;
        var deviation = 0f;
        const int last = 160;
        for (uint frame = 0; frame <= last; frame++)
        {
            var idle = Idle with { FrameNumber = frame };
            input = input with { FrameNumber = frame };
            var output = network ? game.Frames(seat == 0 ? [input, idle] : [idle, input])[seat] : game.Frame(input);
            if (frame < 4) continue;
            var press = frame == 4 ? Click : idle;
            var scene = output.Scene;
            var overlay = network ? game.Seats[seat].LastOverlay : game.LastOverlay;
            var view = camera.View(scene, overlay, drawing.CameraSpace, default, 0.033f, 0);
            if (seat == 1)
            {
                var level = NetFrame.Level(game.ModelNames, game.BspNames, scene.Water);
                var sent = NetFrame.Of(output, overlay, PanelValues.Empty, level);
                var decoded = FrameCodec.Decode(FrameCodec.Encode(sent, null), null);
                guest.Draw(drawing, decoded, pixel, Size, seconds: 0.033f);
                input = guest.Input(press, pixel, Size);
                if (frame == 4)
                {
                    guest.Draw(drawing, decoded, pixel, Size, seconds: 0.033f);
                    Assert.Equal(0, guest.Input(idle, pixel, Size).PressedButtons);
                }
            }
            else
            {
                drawing.Scene = scene;
                view = walk.Show(scene, view, overlay);
                if (frame == 4) press = press with { PickedObjectId = drawing.World(scene, overlay, view, "", pixel, true) };
                input = walk.Input(press, drawing, pixel, Size);
                if (frame == 5)
                {
                    Assert.True(view.Destination is { Blocked: false });
                    if (crypt) Assert.NotNull(view.Destination.Value.Turn);
                    if (pixel == (210, 122))
                    {
                        // The click touches the gate pier. Walk to the marked spot beside it.
                        var marker = view.Destination.Value.Point;
                        Assert.InRange(Vector3.Distance(goal!.Value, marker), 1, WalkSurface.Radius);
                        goal = marker;
                    }
                }
                if (frame == last) Assert.Null(view.Destination);
            }
            if (frame == 4)
            {
                goal = drawing.GroundAt(view, pixel, Size);
                Assert.NotNull(goal);
                Assert.Equal(WalkCommands.StrategicStep, input.Commands);
                Assert.Equal(PickSource.Tactical, input.PickSource);
                if (pixel == Road) Assert.Equal((ushort)WalkButtons.Back, input.PressedButtons);
                Assert.Equal(PointerButtons.None, input.Pointer);
            }
            if (crypt || frame == last)
            {
                var slot = view.Subject!.Value.Slot;
                var p = Body(scene, slot).Position;
                var at = new Vector3(p.X, p.Y, p.Z);
                var direction = Vector3.Normalize(goal!.Value - start);
                deviation = Math.Max(deviation, Math.Abs(Vector3.Cross(at - start, direction).Y));
                if (frame != last) continue;
                if (crypt) Assert.True(deviation > 900);
                Assert.InRange(Vector3.Distance(at, goal.Value), 0, 225);
                Assert.Equal(0, input.PressedButtons);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuestChangingViewStopsBeforeSendingTheNextStep(bool follow)
    {
        var mode = follow ? CameraMode.Follow : CameraMode.Party;
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var (game, assets) = play;
        game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        using var drawing = Drawing(game, assets);
        var guest = new NetPlay.GuestView(CameraMode.Strategic);

        FrameOutput Turn(uint frame)
        {
            var idle = Idle with { FrameNumber = frame };
            return game.Frames([idle, idle])[1];
        }

        for (uint frame = 0; frame < 4; frame++) Turn(frame);
        var first = Turn(4);
        var step = GuestControl(game, guest, drawing, first, game.Seats[1].LastOverlay, Road, Click);
        Assert.Equal(WalkCommands.StrategicStep, step.Commands);

        var next = Turn(5);
        var level = NetFrame.Level(game.ModelNames, game.BspNames, next.Scene.Water);
        var picture = NetFrame.Of(next, game.Seats[1].LastOverlay, PanelValues.Empty, level);
        guest.Draw(drawing, picture, Road, Size);
        var stopped = guest.Input(Idle, Road, Size, mode);
        Assert.Equal(WalkCommands.None, stopped.Commands);
        Assert.Equal(0, stopped.PressedButtons);
        guest.Draw(drawing, picture, Road, Size);
        Assert.False(guest.CanOrbit);
        Assert.Equal(mode == CameraMode.Party ? PickSource.Classic : PickSource.Tactical,
            guest.Input(Idle, Road, Size).PickSource);
    }

    [Fact]
    public void TheTowerSlopeSupportsTheStartAndTheEntireUphillWalk()
    {
        // Camera 13 report, frame 22756. The old route check failed even
        // at the member's feet and rejected every click from this spot.
        if (Open("save100-game00", [90876, 5709, 21878, 319]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var camera = new FollowCamera(CameraMode.Strategic);
        var walk = new StrategicWalk();
        var pixel = (291, 123);
        var scene = drawing.Scene = Settle(game);
        var view = walk.Show(scene, camera.View(scene, game.LastOverlay, drawing.CameraSpace, default, 0.033f, 0), game.LastOverlay);
        var goal = Assert.IsType<Vector3>(((IWalkDrawing)drawing).GroundAt(view, pixel, Size));
        Assert.True(goal.Y > 6700);
        for (uint frame = 5; frame <= 84; frame++)
        {
            var input = walk.Input(frame == 5 ? Click : Idle, drawing, pixel, Size);
            scene = drawing.Scene = game.Frame(input with { FrameNumber = frame }).Scene;
            view = walk.Show(scene, camera.View(scene, game.LastOverlay, drawing.CameraSpace, default, 0.033f, 0), game.LastOverlay);
            Assert.False(view.Destination is { Blocked: true });
        }
        var at = Body(scene, game.World.Steered).Position;
        Assert.InRange(Vector3.Distance(goal, new Vector3(at.X, at.Y, at.Z)), 0, 225);
        Assert.Null(view.Destination);
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, -20)]
    public void LookingUpOrDownKeepsTheDrawnBodyUpright(bool strategic, short motion)
    {
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var camera = new FollowCamera(strategic ? CameraMode.Strategic : CameraMode.Follow);
        var scene = Settle(game);
        for (uint frame = 5; frame <= 20; frame++)
        {
            scene = game.Frame(Idle with
            {
                FrameNumber = frame, Pointer = PointerButtons.LeftHeld, MouseMoveY = motion,
            }).Scene;
        }
        var view = camera.View(scene, game.LastOverlay, drawing.CameraSpace, default, 0.033f, 0);
        var body = Body(scene, view.Subject!.Value.Slot);
        Assert.True(Math.Abs(body.Orientation.M32) > 0.25f);
        var drawn = FollowSubject.ForDrawing(body, scene.PartyCount, view.Subject, out var local);
        Assert.True(local);
        Assert.Equal(0, drawn.Orientation.M32);
        Assert.Equal(1, drawn.Orientation.M22);
        GC.KeepAlive(game);
    }

    [Fact]
    public void TheCryptFloorAcceptsAWalkAndTheMarkerLeavesPickingAlone()
    {
        if (Open("crypt-game00", [303580, -7136, 204032, 256]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = Settle(game);
        drawing.Scene = scene;
        var walk = new StrategicWalk();
        var view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var here = (295, 110);
        var pick = drawing.World(scene, game.LastOverlay, view, "", here, true);
        Assert.True(ScenePick.IsBspModel(pick));
        Assert.Equal(0, ScenePick.ModelOf(pick));
        var before = drawing.Picture.Rgba.ToArray();
        var input = walk.Input(Click with { PickedObjectId = pick }, drawing, here, Size);
        Assert.Equal(WalkCommands.StrategicStep, input.Commands);
        var marked = walk.Show(scene, view, game.LastOverlay);
        Assert.True(marked.Destination is { Blocked: false });
        Assert.Equal(pick, drawing.World(scene, game.LastOverlay, marked, "", here, true));
        Assert.False(before.AsSpan().SequenceEqual(drawing.Picture.Rgba));
        GC.KeepAlive(game);
    }

    [Fact]
    public void TheBrokenStairsShowABlockedMarkerAndSendNoSteps()
    {
        if (Open("crypt-game00", [303422, -1888, 181555, 512]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = Settle(game);
        drawing.Scene = scene;
        var walk = new StrategicWalk();
        var view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var click = (240, 70);
        var pick = drawing.World(scene, game.LastOverlay, view, "", click, true);
        Assert.Equal(0, walk.Input(Click with { PickedObjectId = pick }, drawing, click, Size).PressedButtons);
        Assert.True(walk.Show(scene, view, game.LastOverlay).Destination is { Blocked: true });
        for (var i = 0; i < 16; i++) Assert.Equal(0, walk.Input(Idle, drawing, click, Size).PressedButtons);
        Assert.Null(walk.Show(scene, view, game.LastOverlay).Destination);
        GC.KeepAlive(game);
    }

    [Fact]
    public unsafe void ActionsCancelWalkingAndKeepTheirOriginalTargets()
    {
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = Settle(game);
        drawing.Scene = scene;
        var walk = new StrategicWalk();
        var overlay = game.LastOverlay;
        var view = Strategic(scene, game, drawing);
        void Start()
        {
            walk.Show(scene, view, overlay);
            Assert.Equal(WalkCommands.StrategicStep, walk.Input(Click, drawing, Road, Size).Commands);
            walk.Show(scene, view, overlay);
        }
        foreach (var action in new[]
        {
            Click with { PickedObjectId = 35 },
            Click with { PickedObjectId = ScenePick.BspModel(1, 4) },
            Click with { MouseX = 12 },
            Idle with { PressedButtons = (ushort)WalkButtons.TurnRight },
            Idle with { Commands = WalkCommands.Attack },
            Idle with { HotKey = WalkHotKey.Spell },
        })
        {
            Start();
            Assert.Equal(action, walk.Input(action, drawing, Road, Size));
            Assert.Null(walk.Show(scene, view, overlay).Destination);
        }
        Start();
        var cancel = Idle with { Pointer = PointerButtons.RightPressed | PointerButtons.RightHeld };
        Assert.Equal(Idle, walk.Input(cancel, drawing, Road, Size));
        Assert.Null(walk.Show(scene, view, overlay).Destination);
        Start();
        Assert.Null(walk.Show(scene, view, overlay with { Members = [] }).Destination);
        Start();
        var member = overlay.Members.Single(m => m.Steered);
        Assert.Null(walk.Show(scene, view, overlay with { Members = [member with { HitPoints = 0 }] }).Destination);
        Start();
        var spell = overlay with { Members = [member with { FightMode = false }] };
        Assert.Null(walk.Show(scene, view, spell).Destination);
        Assert.Equal(Click, walk.Input(Click, drawing, Road, Size));
        Start();
        Assert.Null(walk.Show(scene, view with { Subject = null }, overlay).Destination);
        Start();
        var elsewhere = new SceneFrame(0, scene.Spoke + 1, -1, scene.Camera, default, scene.Objects, scene.ObjectCount, null, 0);
        Assert.Null(walk.Show(elsewhere, view, overlay).Destination);
        GC.KeepAlive(game);
    }

    [Fact]
    public void ReplacingTheGoalAndLosingUpdatesCannotLeaveMovementHeld()
    {
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = Settle(game);
        drawing.Scene = scene;
        var walk = new StrategicWalk();
        var overlay = game.LastOverlay;
        var view = walk.Show(scene, Strategic(scene, game, drawing), overlay);
        walk.Input(Click, drawing, Road, Size);
        var first = walk.Show(scene, view, overlay).Destination;
        walk.Input(Click, drawing, (240, 178), Size);
        var next = walk.Show(scene, view, overlay).Destination;
        Assert.True(first is { Blocked: false } && next is { Blocked: false });
        Assert.NotEqual(first, next);
        for (var i = 0; i < 10; i++)
        {
            walk.Show(scene, view, overlay, repeated: true);
            Assert.Equal(0, walk.Input(Idle, drawing, Road, Size).PressedButtons);
        }
        Assert.Null(walk.Show(scene, view, overlay).Destination);
        Assert.Equal(Idle, walk.Input(Idle, drawing, Road, Size));
        GC.KeepAlive(game);
    }

    private static SceneObject Body(SceneFrame scene, int slot)
    {
        foreach (ref readonly var body in scene.ObjectSpan)
        {
            if (body.Kind == SceneObjectKind.Creature && body.Id.Value == slot) return body;
        }
        throw new InvalidOperationException("The steered member is missing from the picture.");
    }

    private static WW.Host.Common.Gpu.ViewPoint Strategic(SceneFrame scene, WalkGame game, IWalkDrawing drawing) =>
        new FollowCamera(CameraMode.Strategic).View(scene, game.LastOverlay, drawing.CameraSpace, default, 0.033f, 0);

    private static SceneFrame Settle(WalkGame game)
    {
        for (uint i = 0; i < 4; i++) game.Frame(Idle with { FrameNumber = i });
        return game.Frame(Idle with { FrameNumber = 4 }).Scene;
    }

    private static SoftwareDrawing Drawing(WalkGame game, SceneAssets assets) =>
        new(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), new Framebuffer(Size.Width, Size.Height));

    private static (WalkGame Game, SceneAssets Assets)? Open(string save, float[]? place = null)
    {
        var folder = TestSettings.GameFolder();
        var path = folder is null ? null : Path.Combine(folder, "../../fixtures", save + ".sav");
        if (folder is null || !File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: strategic walking needs the game copy and the camera saves");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var level = LevelLoader.LoadSave(File.ReadAllBytes(path), files);
        return (new WalkGame(place is null ? level : LevelLoader.Placed(level, place)), SceneAssets.ForMultiplayer(files));
    }
}

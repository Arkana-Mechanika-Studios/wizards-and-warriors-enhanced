using System.Numerics;
using SDL;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Net;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

// new: The high camera and its cutaway belong to the local player.
[Collection("console")]
public sealed unsafe class StrategicCameraTests
{
    [Fact]
    public void ZoomAndOrbitKeepTheHeadingOfTheControlledCharacter()
    {
        Assert.Equal(CameraMode.Strategic, MenuHost.CameraOf("strategic"));
        Assert.Equal(CameraMode.Strategic, SdlWindow.CameraCommand(SDL_Scancode.SDL_SCANCODE_F9));
        Assert.Equal(CameraMode.Overhead, SdlWindow.CameraCommand(SDL_Scancode.SDL_SCANCODE_F9, shift: true));
        var eye = new SceneCamera(new SceneVec3(0, 1550, 0), DebugCamera.Axes(0, 0), 2);
        var body = new SceneObject(new SceneObjectId(0), SceneObjectKind.Creature, 0, default,
            eye.ViewMatrix, 103, 0, false, 31, 0, SceneObjectId.None, -1);
        var scene = new SceneFrame(0, 999, 0, eye, default, &body, 1, null, 0) { PartyCount = 1 };
        var overlay = new WalkOverlay([], [new MemberPanel("Player", 10, 10, false, true) { Slot = 0 }]);
        var camera = new FollowCamera(CameraMode.Strategic);
        var high = camera.View(scene, overlay, null, default, 0.1f, 0);
        Assert.True(high.Eye.Y > 8000 && high.Forward.Y < -0.8f);
        Assert.Equal(0, high.Eye.X);
        var orbit = camera.View(scene, overlay, null, default(CameraKeys) with { OrbitRight = true }, 0.1f, -2);
        Assert.True(orbit.Eye.Y > high.Eye.Y && Math.Abs(orbit.Eye.X) > 500);
        Assert.Equal(Vector2.UnitY, orbit.Subject?.Strategy?.Heading);
        camera.Select(CameraMode.Follow);
        Assert.Null(camera.View(scene, overlay, null, default, 0.1f, 0).Subject?.Strategy);
        Assert.NotNull(camera.View(scene, overlay, null, default, 0.1f, -10).Subject?.Strategy);
        camera.Select(CameraMode.Strategic);
        Assert.Equal(ViewPoint.Of(eye), camera.View(scene, overlay, null, default, 0.1f, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCutawayStaysOpenWhileTurningAndZoomingBesideTheLift(bool guest)
    {
        if (StrategicFloorTests.Load("made-fix4b-lift2", [275530, -14304, 307712, 256]) is not { } run) return;
        var (game, assets) = run;
        var (scene, overlay, received) = StrategicFloorTests.FrameAt(game, guest, 4);
        var camera = new FollowCamera(CameraMode.Strategic);
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var previous = camera.View(scene, overlay, space, default, 1f / 60, 0, game.SoloPoseFrame);
        var room = Assert.IsType<StrategicRoom>(previous.Subject?.Strategy?.Room);
        var drag = default(CameraKeys) with { OrbitPixels = 3 };
        for (var i = 0; i < 80; i++)
        {
            // Cross the old cutaway threshold in both directions. Reuse
            // the same game frame, as when waiting for a network update.
            var wheel = i < 20 ? 0.235f : i < 28 ? 0 : i < 68 ? -0.235f : 0;
            var view = camera.View(scene, overlay, space, drag, 1f / 60, wheel, game.SoloPoseFrame);
            Assert.Same(room, view.Subject?.Strategy?.Room);
            Assert.Equal(1, view.Subject?.Strategy?.Amount);
            Assert.True(Vector3.Distance(view.Eye, previous.Eye) < 225, $"Zoom jump at {i}");
            Assert.True(Vector3.Dot(view.Forward, previous.Forward) > 0.999f);
            previous = view;
        }
        // The wheel can still enter the shoulder view deliberately.
        Assert.Null(camera.View(scene, overlay, space, default, 0.1f, 12).Subject?.Strategy);
        GC.KeepAlive(received);
        GC.KeepAlive(game);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TurningPastTheRoadPostKeepsTheWholeMemberInSight(bool guest)
    {
        if (StrategicFloorTests.Load("save100-game00", [210535, 32, 87513, 650]) is not { } run) return;
        var (game, assets) = run;
        var (scene, overlay, received) = StrategicFloorTests.FrameAt(game, guest, 4);
        var camera = new FollowCamera(CameraMode.Strategic);
        var picture = new Framebuffer(768, 432);
        var reference = new Framebuffer(picture.Width, picture.Height);
        var renderer = new SceneRenderer(assets, game.ModelNames, game.BspNames);
        using var drawing = new SoftwareDrawing(null, renderer, picture);
        using var clear = new SoftwareDrawing(null, renderer, reference);
        drawing.Scene = scene;
        // An absent terrain map and no building placements leave only the actors.
        var actors = new SceneFrame(scene.TimeMs, 999, scene.InteriorBspId, scene.Camera, scene.Atmosphere,
            scene.Objects, scene.ObjectCount, null, 0) { PartyCount = scene.PartyCount };
        var first = camera.View(scene, overlay, drawing.CameraSpace, default, 1f / 60, 0, game.SoloPoseFrame);
        var previous = first;
        var drag = default(CameraKeys) with { OrbitPixels = 10 };
        for (var i = 1; i <= 96; i++)
        {
            var view = camera.View(scene, overlay, drawing.CameraSpace, drag, 1f / 60, 0, game.SoloPoseFrame);
            Assert.True(Vector3.Distance(view.Eye, previous.Eye) < 750, $"Orbit jump at {i}");
            previous = view;
            if (i is < 32 or > 42) continue;
            drawing.World(scene, overlay, view, "", null, pickInView: true);
            clear.World(actors, overlay, view, "", null, pickInView: true);
            var count = 0;
            for (var k = 0; k < reference.Depth.Length; k++)
            {
                if (reference.Depth[k] <= 0 || reference.Pick[k] != ScenePick.None) continue;
                Assert.Equal(reference.Depth[k], picture.Depth[k]);
                count++;
            }
            Assert.True(count > 70, $"Only {count} member pixels at angle {i}");
        }
        Assert.True(Vector3.Distance(first.Eye, previous.Eye) < 1);
        GC.KeepAlive(received);
        GC.KeepAlive(game);
    }

    [Fact]
    public void AWallCrossingTheMemberDuringAnOrbitFadesGradually()
    {
        var room = new StrategicRoom(Vector3.Zero, 4608);
        var camera = new Vector3(0, 4000, 1700);
        var previous = 1f;
        for (var z = -512; z <= 0; z += 16)
        {
            var amount = room.Foreground(camera, new Vector3(400, 200, z), 0);
            Assert.InRange(previous - amount, 0, 0.05f);
            previous = amount;
        }
        Assert.Equal(0, previous);
    }

    [Fact]
    public void OnlyTheNearSideOfTheDoorIsVisibleUntilItMoves()
    {
        var door = new MeshBatch([
            0, -1200, -2000, 0, 0, 1, 0, 0,  0, 1200, -2000, 0, 0, 1, 0, 0,
            0, -1200,  2000, 0, 0, 1, 0, 0,  0, 1200,  2000, 0, 0, 1, 0, 0,
        ], [0, 1, 2, 1, 3, 2], new TextureImage(1, 1, [255, 255, 255, 255]), null, default);
        var eye = new Vector3(100, 200, 300);
        var floor = new StrategicFloor();
        floor.Collect(door, new Vector3(1600, 0, 0), null);
        var room = floor.Build(eye, eye.Y - 1536, 1000);
        Assert.Equal(1, room.Coverage(eye + new Vector3(1600, -1000, -85)));
        Assert.Equal(0, room.Coverage(eye + new Vector3(2000, -1000, 0)));
        Assert.Equal(0, room.Coverage(eye + new Vector3(0, 1000, 0)));
        Assert.Equal(0, room.Coverage(eye + new Vector3(0, -3000, 0)));
        Assert.InRange(room.Coverage(eye + new Vector3(1500, 1000, 0)), 0.5f, 0.6f);
        floor.Clear();
        floor.Collect(door, new Vector3(1600, 0, 3200), null);
        var open = floor.Build(eye, eye.Y - 1536, 1000);
        Assert.Equal(1, open.Coverage(eye + new Vector3(2000, -1000, 0)));
    }

    [Fact]
    public void ForegroundLeavesRevealTheCentreAndLeaveDistantFoliageIntact()
    {
        var renderer = new TriangleRasterizer { TreeDepth = 6000, CutCanopy = true, CurrentPick = 42 };
        var camera = new SceneCamera(new SceneVec3(0, 6000, 0), DebugCamera.Axes(0, -MathF.PI / 2), 2);
        var view = ViewTransform.For(camera, 128, 128);
        var picture = new Framebuffer(128, 128);
        picture.Clear(0, 0, 0);
        var leaves = CameraTestMesh.Quad(new(-8000, 0, -8000), new(8000, 0, -8000), new(-8000, 0, 8000));
        var identity = DebugCamera.Axes(0, 0);
        renderer.Draw(picture, view, new PlacedBatch(leaves, identity, new SceneVec3(0, -1500, 0), 1f));
        renderer.CurrentPick = 99;
        renderer.Draw(picture, view, new PlacedBatch(leaves, identity, new SceneVec3(0, 2000, 0), 1f));
        renderer.FinishCeiling(picture);
        Assert.Equal(42, picture.Pick[64 * 128 + 64]);
        // Halfway from the centre to the edge, a surviving leaf dot must let the click through.
        Assert.Equal(42, picture.Pick[64 * 128 + 96]);
        Assert.Equal(99, picture.Pick[64 * 128 + 126]);
    }

    [Fact]
    public void CeilingDotsChangeColourWithoutTakingDepthOrClicksFromTheFloor()
    {
        var room = new StrategicRoom(Vector3.Zero, 1000);
        room.Flat();
        Array.Fill(room.Ranges, 1800);
        var renderer = new TriangleRasterizer { Room = room };
        var camera = new SceneCamera(new SceneVec3(0, 6000, 0), DebugCamera.Axes(0, -MathF.PI / 2), 2);
        var view = ViewTransform.For(camera, 128, 128);
        var picture = new Framebuffer(128, 128);
        picture.Clear(0, 0, 0);
        var plane = new MeshBatch([
            -3000, 0, -3000, 0, 0, 1, 0, 0,  3000, 0, -3000, 0, 0, 1, 0, 0,
            -3000, 0,  3000, 0, 0, 1, 0, 0,  3000, 0,  3000, 0, 0, 1, 0, 0,
        ], [0, 1, 2, 1, 3, 2], new TextureImage(1, 1, [255, 255, 255, 255]), null, default);
        var identity = DebugCamera.Axes(0, 0);
        renderer.CurrentPick = 42;
        renderer.Draw(picture, view, new PlacedBatch(plane, identity, default, 0.5f));
        var floor = picture.Rgba.ToArray();
        var depth = picture.Depth.ToArray();
        var picks = picture.Pick.ToArray();
        Assert.Contains(42, picks);
        renderer.CurrentPick = 99;
        renderer.Draw(picture, view, new PlacedBatch(plane, identity, new SceneVec3(0, 1000, 0), 1f));
        renderer.FinishCeiling(picture);
        Assert.False(floor.AsSpan().SequenceEqual(picture.Rgba));
        Assert.Equal(depth, picture.Depth);
        Assert.Equal(picks, picture.Pick);
    }

    [Fact]
    public void TheCryptOpensAboveTheCeilingOnBothSidesOfTheFrameCodec()
    {
        var folder = TestSettings.GameFolder();
        var save = folder is null ? null : Path.Combine(folder, "../../fixtures/crypt-game00.sav");
        if (folder is null || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: the strategic cutaway needs the game copy and the crypt save");
            return;
        }
        var files = new FolderGameFiles(folder);
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files));
        var output = game.Frame(new FrameInput(0, 33, 0, 320, 200, ScenePick.None));
        var level = NetFrame.Level(game.ModelNames, game.BspNames, output.Scene.Water);
        var host = NetFrame.Of(output, game.LastOverlay, PanelValues.Empty, level);
        var guest = FrameCodec.Decode(FrameCodec.Encode(host, null), null);
        var assets = SceneAssets.ForMultiplayer(files);
        var first = Cutaway(host);
        var second = Cutaway(guest);
        Assert.Equal(first.Eye, second.Eye);
        Assert.Equal(first.Ranges, second.Ranges);
        for (var i = 0; i < first.Columns.Length; i++) Assert.Equal(first.Columns[i], second.Columns[i]);
        Assert.True(guest.SameAs(host));

        StrategicRoom Cutaway(NetFrame frame)
        {
            var scene = frame.Output().Scene;
            var space = new CameraSpace(assets, frame.ModelNames, frame.BspNames);
            var view = new FollowCamera(CameraMode.Strategic).View(scene, frame.Overlay, space, default, 0.033f, 0);
            var room = Assert.IsType<StrategicRoom>(view.Subject?.Strategy?.Room);
            Assert.True(view.Eye.Y > room.Eye.Y + room.Ceiling);
            Assert.Contains(room.Ranges, range => range < StrategicRoom.Radius);
            return room;
        }
    }
}

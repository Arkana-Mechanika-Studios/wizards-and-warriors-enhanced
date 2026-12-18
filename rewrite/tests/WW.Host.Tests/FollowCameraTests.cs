using System.Numerics;
using SDL;
using WW.Host.Sdl;
using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Net;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

[Collection("console")]
public sealed unsafe class FollowCameraTests
{
    private static readonly SceneCamera Eye = new(new SceneVec3(0, 1550, 0), DebugCamera.Axes(0, 0), 2);
    private static readonly WalkOverlay Guest = new([], [new MemberPanel("Guest", 10, 10, false, true) { Slot = 1 }]);

    private static SceneObject Body(int slot, bool visible = false) => new(new SceneObjectId(slot), SceneObjectKind.Creature,
        0, default, Eye.ViewMatrix, 103, 0, visible, 31, 0, SceneObjectId.None, -1);

    private static SceneFrame Scene(SceneObject* objects, int count) =>
        new(0, 999, 0, Eye, default, objects, count, null, 0) { PartyCount = 2 };

    [Theory]
    [InlineData(640, 480, false)]
    [InlineData(800, 600, true)]
    [InlineData(1280, 720, true)]
    public void TheCameraWarningLeavesBothPartyColumnsUntouched(int width, int height, bool translated)
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: the camera warning needs the game interface");
            return;
        }

        var assets = new InterfaceAssets(new FolderGameFiles(folder));
        var skin = new SkinPainter(new SkinPictures(Skin.Classic, assets) { Report = false });
        if (translated)
        {
            skin.Texts = skin.Texts.Over(new Dictionary<string, string>
            {
                ["menus.notice.followCamera"] = "Vue à la troisième personne | Expérimentale, des erreurs sont possibles | Retour avec F7",
            });
        }
        var picture = new Framebuffer(width, height);
        var canvas = new FramebufferCanvas(picture);
        skin.World(Guest, canvas, 1, null);
        var before = picture.Rgba.ToArray();
        CameraCaption.Draw(canvas, new FollowSubject(1, 0), "", skin);

        Assert.False(before.AsSpan().SequenceEqual(picture.Rgba));
        var panel = height * 100 / 480;
        for (var y = 0; y < height; y++)
        {
            var left = y * width * 4;
            var right = left + (width - panel) * 4;
            Assert.True(before.AsSpan(left, panel * 4).SequenceEqual(picture.Rgba.AsSpan(left, panel * 4)));
            Assert.True(before.AsSpan(right, panel * 4).SequenceEqual(picture.Rgba.AsSpan(right, panel * 4)));
        }
    }

    [Fact]
    public void FirstPersonIsTheDefaultAndOnlyExperimentalViewsShowTheWarning()
    {
        var body = Body(1);
        var scene = Scene(&body, 1);
        var settings = new Runner.Menus.GameSettings();
        var camera = new FollowCamera(MenuHost.CameraOf(settings.Camera.StartView));
        string Caption() => CameraCaption.Text(camera.View(scene, Guest, null, default, 0.03f, 0).Subject, "", Runner.Menus.MenuTexts.English);

        Assert.False(camera.Enabled);
        Assert.Empty(Caption());
        camera.Select(CameraMode.Follow);
        Assert.Contains("Third person | Experimental - expect bugs", Caption());
        camera.Select(CameraMode.Strategic);
        Assert.Contains("Strategic | Experimental - expect bugs", Caption());
        camera.Select(CameraMode.Party);
        Assert.Empty(Caption());
    }

    [Fact]
    public void AStrategicDragPersistsUntilRecenterWithoutTurningTheMember()
    {
        var body = Body(1);
        var scene = Scene(&body, 1);
        var camera = new FollowCamera(CameraMode.Strategic);
        var start = camera.View(scene, Guest, null, default, 0.03f, 0);
        var drag = default(CameraKeys) with { OrbitPixels = 240 };
        var side = camera.View(scene, Guest, null, drag, 0.03f, 0);
        Assert.True(side.Eye.X < -4000);
        Assert.True(Vector3.Dot(side.Forward, start.Right) > 0);
        Assert.Equal(start.Subject?.Strategy?.Heading, side.Subject?.Strategy?.Heading);
        Assert.Equal(body.Orientation, FollowSubject.ForDrawing(body, 2, side.Subject, out _).Orientation);
        Assert.Equal(side.Eye, camera.View(scene, Guest, null, default, 0.1f, 0).Eye);
        var center = default(CameraKeys) with { Recenter = true };
        Assert.Equal(start.Eye, camera.View(scene, Guest, null, center, 0.03f, 0).Eye);
        camera.Select(CameraMode.Follow);
        var shoulder = camera.View(scene, Guest, null, default, 0.03f, 0);
        Assert.Equal(shoulder.Eye, camera.View(scene, Guest, null, drag, 0.03f, 0).Eye);
    }

    [Fact]
    public void StrategicWheelMotionEasesToRestWithoutChangingTheMember()
    {
        var body = Body(1);
        var scene = Scene(&body, 1);
        var camera = new FollowCamera(CameraMode.Strategic);
        var before = camera.View(scene, Guest, null, default, 0.016f, 0);
        var first = camera.View(scene, Guest, null, default, 0.016f, -1);
        var next = camera.View(scene, Guest, null, default, 0.016f, 0);
        Assert.True(before.Eye.Y < first.Eye.Y && first.Eye.Y < next.Eye.Y);
        for (var i = 0; i < 10; i++) camera.View(scene, Guest, null, default, 0.1f, 0);
        var settled = camera.View(scene, Guest, null, default, 0.1f, 0);
        Assert.Equal(settled.Eye, camera.View(scene, Guest, null, default, 0.1f, 0).Eye);
        Assert.Equal(before.Subject?.Strategy?.Heading, settled.Subject?.Strategy?.Heading);
    }

    [Fact]
    public void LookingPastVerticalDoesNotReverseTheStrategicView()
    {
        var body = Body(1);
        var level = Scene(&body, 1);
        var steep = level with { Camera = Eye with { ViewMatrix = DebugCamera.Axes(0, 1.73f) } };
        var camera = new FollowCamera(CameraMode.Strategic);
        var before = camera.View(steep, Guest, null, default, 0.03f, 0);
        var after = camera.View(level, Guest, null, default, 0.03f, 0);
        Assert.True(Vector3.Dot(before.Forward, after.Forward) > 0.999f);
    }

    [Fact]
    public void StrategicBodiesFollowTravelAndKeepFacingOnRepeatedPictures()
    {
        var objects = stackalloc SceneObject[2];
        objects[0] = Body(0, true);
        objects[1] = Body(1);
        var scene = Scene(objects, 2);
        var camera = new FollowCamera(CameraMode.Strategic);
        var first = camera.View(scene, Guest, null, default, 0.03f, 0);
        objects[0] = objects[0] with { Position = new SceneVec3(-60, 4, 0) };
        objects[1] = objects[1] with { Position = new SceneVec3(80, 5, 0) };
        for (var i = 0; i < 2; i++)
        {
            var view = camera.View(scene, Guest, null, default, 0.03f, 0);
            Assert.Equal(first.Forward, view.Forward);
            Assert.Equal(Vector2.UnitX, view.Subject?.Strategy?.Heading);
            Assert.Equal(1, FollowSubject.ForDrawing(objects[1], 2, view.Subject, out _).Orientation.M31);
            Assert.Equal(-1, FollowSubject.ForDrawing(objects[0], 2, view.Subject, out _).Orientation.M31);
            Assert.Equal(Eye.ViewMatrix, objects[1].Orientation);
        }
    }

    [Theory]
    [InlineData(true, true, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    public void OnlyAutomaticSoloTurnsKeepTheFirstBody(bool solo, bool automatic, int expected)
    {
        var objects = stackalloc SceneObject[2];
        objects[0] = Body(0);
        objects[1] = Body(1);
        var scene = Scene(objects, 2);
        var camera = new FollowCamera(CameraMode.Strategic);
        var first = new MemberPanel("First", 10, 10, true, true) { Slot = 0 };
        camera.View(scene, new WalkOverlay([], [first]), null, default, 0.03f, 0, solo ? 5 : null);
        var next = Guest with { AutomaticTurnFrom = automatic ? 0 : -1, Members = [first with { Steered = false }, Guest.Members[0]] };
        var view = camera.View(scene, next, null, default, 0.03f, 0, solo ? 18 : null);
        var subject = Assert.IsType<FollowSubject>(view.Subject);
        Assert.Equal(1, subject.Slot);
        Assert.Equal(expected, subject.BodySlot);
        Assert.Equal(solo ? 18 : 103, subject.Reveal(objects[expected]).Frame);
        var dead = next with { Members = [next.Members[0] with { HitPoints = 0 }, Guest.Members[0]] };
        Assert.Equal(1, camera.View(scene, dead, null, default, 0.03f, 0, solo ? 19 : null).Subject?.BodySlot);
    }

    [Fact]
    public void TheCameraUsesTheSteeredSlotAndOnlyRevealsItsOwnBodyAndEquipment()
    {
        var member = Body(1);
        var scene = Scene(&member, 1);
        var camera = new FollowCamera();
        var first = ViewPoint.Of(Eye);
        Assert.Equal(first, camera.View(scene, Guest, null, default, 0, 0));
        camera.Select(SdlWindow.CameraCommand(SDL_Scancode.SDL_SCANCODE_F11)!.Value);
        var right = camera.View(scene, Guest, null, default, 0.03f, 0);
        Assert.True(right.Eye.X > 0 && right.Eye.Z < 0);
        var subject = Assert.IsType<FollowSubject>(right.Subject);
        Assert.Equal(new FollowSubject(1, 103), subject);
        Assert.True(subject.Owns(member));
        Assert.False(subject.Owns(Body(0)));
        var helmet = member with { Kind = SceneObjectKind.Item, Id = new SceneObjectId(6), Parent = member.Id, Frame = 5 };
        Assert.True(subject.Owns(helmet));
        Assert.False(subject.Owns(helmet with { Kind = SceneObjectKind.Effect }));
        Assert.Equal(5, subject.Reveal(helmet).Frame);
        Assert.False(member.Visible);
        camera.Select(SdlWindow.CameraCommand(SDL_Scancode.SDL_SCANCODE_F12)!.Value);
        var left = camera.View(scene, Guest, null, default, 0.03f, 1, soloFrame: 108);
        Assert.True(left.Eye.X < 0 && left.Eye.Z > right.Eye.Z);
        Assert.Equal(new FollowSubject(1, 108), left.Subject);
        camera.Select(CameraMode.Shoulder);
        Assert.Equal(0, camera.View(scene, Guest, null, default, 0.03f, 0).Eye.X);
        var orbit = camera.View(scene, Guest, null, default(CameraKeys) with { OrbitLeft = true }, 0.1f, 0);
        Assert.True(Math.Abs(orbit.Forward.X) > 0.1f);
        Assert.Equal(first, camera.View(scene, WalkOverlay.Empty, null, default, 0.03f, 0));
        Assert.Equal(0, camera.View(scene, Guest, null, default, 0.03f, 0).Forward.X);
        var underwater = new SceneFrame(0, 999, 0, Eye, new SceneAtmosphere { Underwater = true }, &member, 1, null, 0) { PartyCount = 2 };
        Assert.Equal(first, camera.View(underwater, Guest, null, default, 0.03f, 0));
        Assert.NotNull(camera.View(scene, Guest, null, default, 0.03f, 0).Subject);
        camera.Select(SdlWindow.CameraCommand(SDL_Scancode.SDL_SCANCODE_F7)!.Value);
        Assert.Equal(first, camera.View(scene, Guest, null, default, 0.03f, 0));
    }

    [Fact]
    public void LookingUpOrDownDoesNotTipLocalOrRemotePartyModels()
    {
        var subject = new FollowSubject(1, 42);
        var level = new SceneMatrix(0, 0, -1, 0, 1, 0, 1, 0, 0);
        foreach (var pitch in new[] { -1f, 1f })
        {
            var rotation = new SceneMatrix(0, 0, -1, pitch, 0, 0, 0, -pitch, 0);
            var member = Body(1) with { Orientation = rotation };
            var shown = FollowSubject.ForDrawing(member, 2, subject, out var local);
            Assert.True(local);
            Assert.True(shown.Visible);
            Assert.Equal(42, shown.Frame);
            Assert.Equal(level, shown.Orientation);
            Assert.Equal(rotation, member.Orientation);
            var other = Body(0, true) with { Orientation = rotation };
            Assert.Equal(level, FollowSubject.ForDrawing(other, 2, subject, out local).Orientation);
            Assert.False(local);
            var npc = Body(2, true) with { Orientation = rotation };
            Assert.Equal(npc, FollowSubject.ForDrawing(npc, 2, subject, out _));
            var prop = other with { Kind = SceneObjectKind.Prop };
            Assert.Equal(prop, FollowSubject.ForDrawing(prop, 2, subject, out _));
        }
    }

    [Fact]
    public void AWallStopsTheCameraFromEitherSideAndMovesWithItsModel()
    {
        float[] triangle = [-500, -500, 0, 0, 0, 0, 0, 0, 500, -500, 0, 0, 0, 0, 0, 0, 0, 500, 0, 0, 0, 0, 0, 0];
        var wall = new MeshBatch(triangle, [0, 1, 2], new TextureImage(1, 1, [0, 0, 0, 255]), null, default);
        var line = new CameraSpace.Segment(Vector3.Zero, new Vector3(0, 0, -3000));
        float nearest = 1;
        line.InModel(new Vector3(0, 0, -2250), Eye.ViewMatrix).Trace(wall, ref nearest);
        Assert.Equal(0.75f, nearest, 5);
        line.InModel(new Vector3(0, 0, -750), Eye.ViewMatrix).Trace(wall with { Indices = [2, 1, 0] }, ref nearest);
        Assert.Equal(0.25f, nearest, 5);
        line.InModel(new Vector3(1000, 0, -300), Eye.ViewMatrix).Trace(wall, ref nearest);
        Assert.Equal(0.25f, nearest, 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuestCanChangeViewsBetweenPacketsAndPickTheOtherPlayerWithoutPickingThemselves(bool strategic)
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: guest rendering needs the game copy");
            return;
        }
        var objects = stackalloc SceneObject[2];
        objects[0] = Body(0, true) with { Position = new SceneVec3(1250, 0, 1800) };
        objects[1] = Body(1);
        string[] names = ["models/pc/HM.mdl#34.21.22.4.24.25"];
        var net = NetFrame.Of(new FrameOutput(7, 0, 0, Scene(objects, 2)), Guest, PanelValues.Empty, NetFrame.Level(names, [], default));
        var hash = FrameHasher.Hash(net.Output());
        var assets = SceneAssets.ForMultiplayer(new FolderGameFiles(folder));
        var picture = new Framebuffer(480, 270);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, names, []), picture);
        var guest = new NetPlay.GuestView();
        var size = (picture.Width, picture.Height);
        guest.Draw(drawing, net, (0, 0), size);
        var first = picture.Rgba.ToArray();
        var mode = strategic ? CameraMode.Strategic : CameraMode.Follow;
        guest.Input(default, (0, 0), size, mode);
        guest.Draw(drawing, net, (0, 0), size, seconds: 0.03f);
        Assert.False(first.AsSpan().SequenceEqual(picture.Rgba));
        Assert.DoesNotContain(1, picture.Pick);
        var target = Assert.IsType<(int X, int Y)>(TacticalPicks.VisiblePixel(picture, 0));
        var click = guest.Input(1, 33, WalkButtons.Use, target, size);
        Assert.Equal(PickSource.Tactical, click.PickSource);
        Assert.Equal(0, click.PickedObjectId);
        guest.Input(default, (0, 0), size, mode);
        guest.Draw(drawing, net, (0, 0), size);
        Assert.Equal(PickSource.Classic, guest.Input(2, 33, WalkButtons.None, (0, 0), size).PickSource);
        Assert.True(first.AsSpan().SequenceEqual(picture.Rgba));
        if (Environment.GetEnvironmentVariable("WW_TEST_GPU") == "1")
        {
            CheckGpuPick(net, assets, names, size, target, mode);
        }
        Assert.Equal(hash, FrameHasher.Hash(net.Output()));
    }

    private static void CheckGpuPick(NetFrame net, SceneAssets assets, string[] names, (int Width, int Height) size, (int X, int Y) target, CameraMode mode)
    {
        Assert.True(SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO), SDL3.SDL_GetError());
        try
        {
            using var device = GpuDevice.TryCreate(null, 1, false, out var why);
            Assert.True(device is not null, why);
            using var drawing = new GpuDrawing(device, assets, names, [], size.Width, size.Height, ownsDevice: false);
            var guest = new NetPlay.GuestView(mode);
            guest.Draw(drawing, net, (0, 0), size);
            var click = guest.Input(1, 33, WalkButtons.Use, target, size);
            Assert.Equal(PickSource.Tactical, click.PickSource);
            Assert.Equal(0, click.PickedObjectId);
        }
        finally
        {
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
        }
    }

    [Fact]
    public void TheCryptAllowsALowViewButTheWallBehindThePlayerForcesFirstPerson()
    {
        var folder = TestSettings.GameFolder();
        var save = folder is null ? null : Path.Combine(folder, "../../fixtures/crypt-game00.sav");
        if (folder is null || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: camera clearance needs the game copy and the crypt save");
            return;
        }
        var files = new FolderGameFiles(folder);
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files));
        var scene = game.Frame(new FrameInput(0, 33, 0, 320, 200, ScenePick.None)).Scene;
        var space = new CameraSpace(new SceneAssets(files), game.ModelNames, game.BspNames);
        var camera = new FollowCamera(CameraMode.Follow);
        var eye = ViewPoint.Of(scene.Camera).Eye;
        var open = camera.View(scene, game.LastOverlay, space, default, 0.033f, 0);
        Assert.NotNull(open.Subject);
        Assert.True(open.Eye.Y - eye.Y < 500);
        // Place the eye a short distance from the side wall, looking away from it.
        var wall = space.Clearance(scene, eye, -Vector3.UnitZ * 5000);
        Assert.InRange(wall, 300f, 4999f);
        var position = new SceneVec3(eye.X, eye.Y, eye.Z - wall + 200);
        var close = scene with { Camera = Eye with { Position = position } };
        Assert.Equal(ViewPoint.Of(close.Camera), camera.View(close, game.LastOverlay, space, default, 0.033f, 0));
        Assert.Null(camera.View(scene, game.LastOverlay, space, default, 0.033f, 0).Subject);
        for (var i = 0; i < 10; i++)
        {
            camera.View(scene, game.LastOverlay, space, default, 0.1f, 0);
        }
        Assert.Equal(open, camera.View(scene, game.LastOverlay, space, default, 0.033f, 0));
        GC.KeepAlive(game);
    }

    [Fact]
    public void TheShadowChangesWithThePoseAndUsesOneTexturePerRenderer()
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: animated shadows need a party on solid ground");
            return;
        }
        var files = new FolderGameFiles(folder);
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files));
        var scene = game.Frame(new FrameInput(0, 33, 0, 320, 200, ScenePick.None)).Scene;
        var hash = FrameHasher.Hash(new FrameOutput(0, 0, 0, scene));
        var assets = SceneAssets.ForMultiplayer(files);
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var view = new FollowCamera(CameraMode.Follow).View(scene, game.LastOverlay, space, default, 0.03f, 0);
        var member = Assert.IsType<FollowSubject>(view.Subject);
        var body = member.Reveal(scene.ObjectSpan.ToArray().Single(o => o.Id.Value == member.Slot));
        var first = Shadow(103);
        var rgba = first.Texture.Rgba.ToArray();
        Assert.Contains(rgba, value => value > 90);
        Assert.Contains(rgba, value => value is > 0 and < 90);
        var stride = Shadow(108);
        Assert.Same(first.Texture, stride.Texture);
        Assert.False(rgba.AsSpan().SequenceEqual(stride.Texture.Rgba));
        Assert.Null(space.Shadow(scene, body with { Visible = false }, null));
        Assert.Equal(hash, FrameHasher.Hash(new FrameOutput(0, 0, 0, scene)));
        GC.KeepAlive(game);

        MeshBatch Shadow(int frame)
        {
            var posed = body with { Frame = frame };
            var motion = assets.MemberMotion(posed, scene.PartyCount, game.ModelNames);
            return Assert.IsType<MeshBatch>(space.Shadow(scene, posed, motion));
        }
    }

    [Theory]
    [InlineData(false, "F11")]
    [InlineData(true, "F11")]
    [InlineData(false, "F9")]
    [InlineData(true, "F9")]
    public void ACameraKeyChangesThePictureInANormalPlayWindow(bool hosting, string key)
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: the play window needs the game copy and a walk save");
            return;
        }
        var files = new FolderGameFiles(folder);
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files));
        if (hosting)
        {
            game.StartSession();
        }
        var previous = Environment.GetEnvironmentVariable("SDL_VIDEODRIVER");
        try
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
            using var window = new SdlWindow("follow", 320, 180) { Script = WindowScript.Parse($"0 press {key}") };
            var renderer = new SceneRenderer(new SceneAssets(files), game.ModelNames, game.BspNames);
            using var drawing = new SoftwareDrawing(null, renderer, new Framebuffer(320, 180));
            var options = new WalkWindowOptions(5, false, _ => default, 1, null, 0, CameraMode.Party);
            var session = new WalkSession(window, drawing, game, options) { DebugViews = false };
            Assert.True(window.PollEvents());
            Assert.True(session.Step());
            var third = drawing.Picture.Rgba.ToArray();
            var scene = drawing.Scene;
            var mode = key == "F9" ? CameraMode.Strategic : CameraMode.Follow;
            var view = new FollowCamera(mode).View(scene, game.LastOverlay, drawing.CameraSpace, default, 0.03f, 0, game.SoloPoseFrame);
            Assert.NotNull(view.Subject);
            drawing.World(scene, game.LastOverlay, ViewPoint.Of(scene.Camera), "", window.MousePixel);
            Assert.False(third.AsSpan().SequenceEqual(drawing.Picture.Rgba));
            drawing.World(scene, game.LastOverlay, view, "", window.MousePixel, pickInView: true);
            Assert.True(third.AsSpan().SequenceEqual(drawing.Picture.Rgba));
            GC.KeepAlive(game);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", previous);
        }
    }
}

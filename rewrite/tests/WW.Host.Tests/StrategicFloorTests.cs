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
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

// new: The connected surface, cutaway and click mask must travel together.
[Collection("console")]
public sealed unsafe class StrategicFloorTests
{
    private const float Feet = -1536;
    private const float Cell = 384;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PackedFloorsKeepEveryColumnAfterBothWorkBuffersChange(bool repeated)
    {
        const int size = StrategicRoom.Size;
        var source = new uint[size * size];
        var scratch = new uint[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            var x = i % size;
            var y = i / size;
            source[i] = repeated ? (uint)(x % 41 < 20 ? 0 : (y / 5 << 16) + x) : (uint)i;
        }
        var expected = source.ToArray();
        var columns = new StrategicColumns(source, scratch);
        Array.Clear(source);
        Array.Clear(scratch);
        Assert.Equal(expected.Length, columns.Length);
        for (var i = 0; i < columns.Length; i++) Assert.Equal(expected[i], columns[i]);
    }

    [Fact]
    public void ReusingSceneBuffersCannotFreezeALiftOrReplaceAnEarlierPickMap()
    {
        var cache = new StrategicRoomCache();
        var placement = new SceneBspPlacement(0, default, -1000, -1000, 1000, 1000);
        var lift = new SceneBspModel(0, 1, default, default);
        var scene = new SceneFrame(0, 1, 0, default, default, null, 0, &placement, 1, &lift, 1);
        var lower = new StrategicRoom(Vector3.Zero, 512);
        lower.Flat();
        cache.Remember(scene, Feet, lower);
        Assert.Same(lower, cache.Find(scene, Vector3.Zero, Feet));
        Assert.Null(cache.Find(scene, Vector3.UnitX, Feet));
        Assert.Null(cache.Find(scene, Vector3.Zero, Feet + 320));

        lift = lift with { Offset = new SceneVec3(0, 2048, 0) };
        Assert.Null(cache.Find(scene, Vector3.Zero, Feet));
        var upper = new StrategicRoom(Vector3.Zero, 512);
        cache.Remember(scene, Feet, upper);
        Assert.Same(upper, cache.Find(scene, Vector3.Zero, Feet));
        Assert.Equal(1, lower.Coverage(Vector3.UnitY * Feet));
        placement = placement with { Origin = new SceneVec3(500, 0, 0) };
        Assert.Null(cache.Find(scene, Vector3.Zero, Feet));
    }

    [Theory]
    [InlineData(320)]
    [InlineData(-320)]
    public void TheStairAndItsLandingStayVisibleInBothDirections(int rise)
    {
        var floor = new StrategicFloor();
        for (var i = 0; i <= 10; i++)
        {
            var tread = Plane((i - 0.5f) * Cell, (i + 0.5f) * Cell);
            var height = Feet + i * rise;
            floor.Collect(tread, Vector3.UnitY * height, null);
            floor.Collect(tread, Vector3.UnitY * (height + 2048), null);
            if (i > 0)
            {
                var riser = Wall((i - 0.5f) * Cell, height, height - rise);
                floor.Collect(riser, default, null);
            }
        }
        var landing = Feet + rise * 8;
        floor.Collect(Wall(Cell * 8, landing, landing + 2048), default, null);
        var room = floor.Build(Vector3.Zero, Feet, 512);
        for (var i = 0; i <= 8; i++)
        {
            var point = new Vector3(i * Cell, Feet + i * rise, 0);
            Assert.Equal(1, room.Coverage(point));
            Assert.Equal(1, room.Coverage(point + Vector3.UnitY * 850));
            Assert.True(room.Coverage(point + Vector3.UnitY * 2048) < 1);
            Assert.Equal(0, room.Coverage(point - Vector3.UnitY * 1600));
        }
        Assert.Equal(8 * Cell, room.Ranges[0], 1);
        Assert.Equal(0, room.Coverage(new Vector3(9 * Cell, landing + rise, 0)));
    }

    [Fact]
    public void ConnectedStoneContinuesIntoShadeButHiddenTargetsStayHidden()
    {
        var floor = new StrategicFloor();
        floor.Collect(Plane(-1000, 4200), Vector3.UnitY * Feet, null);
        var room = floor.Build(Vector3.Zero, Feet, 900);
        Array.Fill(room.Ranges, 1500);
        room.ShadeCorners();
        var near = new Vector3(1800, Feet, 0);
        var far = new Vector3(2600, Feet, 0);
        Assert.True(room.Hides(near));
        Assert.Equal(0, room.Coverage(near, false, out _));
        Assert.Equal(1, room.Coverage(near, true, out var a));
        Assert.Equal(1, room.Coverage(far, true, out var b));
        Assert.True(a < 1 && a > b && b > 0);
        Assert.Equal(0, room.Coverage(new Vector3(3900, Feet, 0), true, out _));
        Assert.Equal(0, room.Coverage(near - Vector3.UnitY * 1800, true, out _));
    }

    [Fact]
    public void TheDeckContinuesUnderALowLipWithoutCreatingADestination()
    {
        var floor = new StrategicFloor();
        floor.Collect(Plane(-1000, 1700), Vector3.UnitY * Feet, null);
        floor.Collect(Plane(980, 2400), Vector3.UnitY * (Feet + 800), null);
        var room = floor.Build(Vector3.Zero, Feet, 2000);
        var deck = new Vector3(1280, Feet, 0);
        Assert.Equal(1, room.Coverage(deck, true, out _));
        Assert.True(room.Hides(deck));
        Assert.Null(room.FloorAt(new Vector2(deck.X, deck.Z)));
        Assert.Equal(0, room.Coverage(deck + Vector3.UnitY * 800, true, out _));
        Assert.Equal(0, room.Coverage(deck - Vector3.UnitY * 1800, true, out _));
    }

    [Fact]
    public void APostShadesTheFloorWithoutMakingAPathThroughIt()
    {
        var floor = new StrategicFloor();
        floor.Collect(Plane(-1000, 5000), Vector3.UnitY * Feet, null);
        var room = floor.Build(Vector3.Zero, Feet, 2000);
        // The narrow obstruction crosses the wrap at direction zero.
        for (var i = -5; i <= 5; i++) room.Ranges[(StrategicRoom.Samples + i) % StrategicRoom.Samples] = 1200;
        room.ShadeCorners();
        var behind = new Vector3(4200, Feet, 0);
        Assert.True(room.Hides(behind));
        Assert.Equal(1, room.Coverage(behind, true, out var light));
        Assert.InRange(light, 0.1f, 0.9f);
        Assert.Equal(0, room.Coverage(behind, false, out _));
    }

    [Fact]
    public void TheCeilingPatternLeavesTheRiderClear()
    {
        var room = new StrategicRoom(Vector3.Zero, 2000);
        room.Flat();
        Array.Fill(room.Ranges, 1500);
        var view = ViewTransform.For(new SceneCamera(new SceneVec3(1500, 4000, 0),
            DebugCamera.Axes(0, -MathF.PI / 2), 2), 128, 128);
        Assert.True(room.Coverage(new Vector3(1500, 2000, 0)) > 0);
        Assert.Equal(0, room.Pixel(view, 64, 64, 2000, RoomSurface.Building, out _, out _, out _));
    }

    [Fact]
    public void ADisconnectedLandingDoesNotAppearAcrossTheShaft()
    {
        var floor = new StrategicFloor();
        floor.Collect(Plane(-1000, 1000), Vector3.UnitY * Feet, null);
        floor.Collect(Plane(1800, 4800), Vector3.UnitY * Feet, null);
        floor.Collect(Plane(-4800, 4800), Vector3.UnitY * (Feet - 3000), null);
        var room = floor.Build(Vector3.Zero, Feet, 4000);
        Assert.Equal(1, room.Coverage(new Vector3(900, Feet, 0)));
        Assert.Equal(0, room.Coverage(new Vector3(2200, Feet, 0)));
        Assert.Equal(0, room.Coverage(new Vector3(1250, Feet - 3000, 0)));
        Assert.Equal(0, room.Coverage(new Vector3(2200, Feet, 0), true, out _));
        Assert.Equal(0, room.Coverage(new Vector3(1250, Feet - 3000, 0), true, out _));
    }

    [Fact]
    public void TwoViewsAtTheSameCoordinatesKeepDifferentStoreys()
    {
        var floor = new StrategicFloor();
        var upper = Build(2048);
        var lower = Build(0);
        foreach (var x in new[] { -850, 0, 850 })
        {
            Assert.Equal(1, lower.Coverage(new Vector3(x, 0, 0)));
            Assert.Equal(0, upper.Coverage(new Vector3(x, 0, 0)));
            Assert.Equal(0, upper.Coverage(new Vector3(x, 0, 0), true, out _));
            Assert.Equal(1, upper.Coverage(new Vector3(x, 2048, 0)));
            Assert.Equal(0, lower.Coverage(new Vector3(x, 2048, 0)));
            Assert.Equal(0, lower.Coverage(new Vector3(x, 2048, 0), true, out _));
        }

        StrategicRoom Build(float feet)
        {
            floor.Clear();
            var eye = Vector3.UnitY * (feet - Feet);
            foreach (var height in new[] { 0, 2048, 4096 })
            {
                floor.Collect(Plane(-3000, 3000), Vector3.UnitY * height - eye, null);
            }
            return floor.Build(eye, feet, 512);
        }
    }

    [Theory]
    [InlineData("save100-game00", 275840, 8224, 150272, 768, 4000)]
    [InlineData("save100-game00", 275840, 2656, 150272, 768, 600)]
    [InlineData("save100-game00", 274120, 4928, 154500, 256, 1200)]
    [InlineData("made-fix4b-lift2", 266300, 5664, 310500, 256, 2400)]
    [InlineData("crypt-game00", 303580, -7136, 204032, 256, 1900)]
    public void TheCameraKeepsTheBuildingFloorThroughoutTheClimb(string save, int x, int y, int z, int heading, int rise)
    {
        if (Load(save, [x, y, z, heading]) is not { } run) return;
        var (game, assets) = run;
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var camera = new FollowCamera(CameraMode.Strategic);
        for (uint frame = 0; frame <= 80; frame++)
        {
            var input = WalkScript.For(frame, [], null, idle: true, forward: (3, 81));
            var scene = game.Frame(input).Scene;
            if (frame % 4 != 0) continue;
            var feet = scene.ObjectSpan[0].Position;
            var view = camera.View(scene, game.LastOverlay, space, default, 0.033f, 0);
            var room = Assert.IsType<StrategicRoom>(view.Subject?.Strategy?.Room);
            Assert.True(room.HasBuildingFloor, $"Lost the floor at frame {frame}");
            Assert.Equal(1, room.Coverage(new Vector3(feet.X, feet.Y, feet.Z)));
            Assert.True(view.Eye.Y - feet.Y > 4800);
            if (frame == 48 && y == 8224)
            {
                Assert.Equal(1, room.Coverage(new Vector3(270784, 11264, 150272)));
            }
            if (frame == 16 && y == 2656)
            {
                // This sloping wall is directly under a later turn of the staircase.
                for (var i = 0; i <= 20; i++)
                {
                    var point = Vector3.Lerp(new(273301, 4200, 149880), new(275328, 4200, 149120), i / 20f);
                    Assert.Equal(1, room.Coverage(point));
                }
            }
            if (frame == 80) Assert.True(feet.Y >= y + rise);
        }
    }

    [Fact]
    public void OnlyTheNearLandingGetsInTheWayOfTheLens()
    {
        var room = new StrategicRoom(Vector3.Zero, 4608);
        var camera = new Vector3(0, 4000, 1700);
        Assert.Equal(0, room.Foreground(camera, new Vector3(0, 3200, 1500), 0.3f));
        Assert.Equal(1, room.Foreground(camera, new Vector3(0, 3200, -2500), 0.3f));
        Assert.Equal(0, room.Foreground(camera, new Vector3(0, 200, 600), 0));
        Assert.Equal(1, room.Foreground(camera, new Vector3(0, 200, -600), 0));
        Assert.Equal(1, room.Foreground(camera, new Vector3(0, Feet, 600), 0));
    }

    [Fact]
    public void TheLiftLandingAndStairWallsHaveDepthWithoutNewPicks()
    {
        CheckSeams("made-fix4b-lift2", [255750, 6176, 276218, 768], 4, 0, (200, 380), (420, 103));
        CheckSeams("crypt-game00", [303580, -7136, 204032, 256], 30, 0, (693, 258));
        CheckSeams("save100-game00", [275840, 8224, 150272, 768], 48, 0, (403, 202), (399, 269));
    }

    [Theory]
    [InlineData(false, 4, 739, 524, 169)]
    [InlineData(true, 4, 739, 524, 169)]
    [InlineData(false, 44, 335, 502, 153)]
    [InlineData(true, 44, 335, 502, 153)]
    [InlineData(false, 60, 650, 282, 189)]
    [InlineData(true, 60, 650, 223, 224)]
    public void ALitWallClosesTheBlackSlitWithoutTakingAClick(bool guest, uint frame, int turn, int x, int y)
    {
        float[] start = frame switch
        {
            4 => [275840, 2656, 150272, 768],
            44 => [275840, 8224, 150272, 768],
            _ => [274120, 4928, 154500, 256],
        };
        CheckStairCut(start, guest, frame, turn, -12, (x, y), (picture, pixel) =>
        {
            Assert.True(picture.Rgba[4 * pixel] > 4);
            Assert.InRange(picture.Depth[pixel], float.Epsilon, 1f / 65536);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLowerLandingDoesNotLeaveABrightStripUnderTheReturnStairs(bool guest)
    {
        CheckStairCut([274120, 4928, 154500, 256], guest, 60, 0, 0, (662, 344), (picture, pixel) =>
        {
            Assert.True(picture.Rgba[4 * pixel] <= 4);
            Assert.InRange(picture.Depth[pixel], float.Epsilon, 1f / 65536);
            // The real landing immediately above the strip must still be visible.
            Assert.True(picture.Rgba[4 * (pixel - 11 * picture.Width)] > 20);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNearWallStillBlocksClicksThroughTheBend(bool guest)
    {
        CheckStairCut([273000, 4224, 152540, 0], guest, 4, 375, -12, (402, 71), (picture, pixel) =>
            Assert.InRange(picture.Depth[pixel], 1f / 9600, 1f / 9400));
    }

    private static void CheckStairCut(float[] start, bool guest, uint frame, int turn, int zoom,
        (int X, int Y) point, Action<Framebuffer, int> check)
    {
        if (Load("save100-game00", start) is not { } run) return;
        var (game, assets) = run;
        var (scene, overlay, received) = FrameAt(game, guest, frame);
        var picture = new Framebuffer(960, 540);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        drawing.Scene = scene;
        var camera = new FollowCamera(CameraMode.Strategic);
        var keys = default(CameraKeys) with { OrbitPixels = turn };
        var view = camera.View(scene, overlay, drawing.CameraSpace, keys, 0.01667f, zoom, game.SoloPoseFrame);
        drawing.World(scene, overlay, view, "", null, pickInView: true);

        check(picture, point.Y * picture.Width + point.X);
        Assert.Equal(ScenePick.None, drawing.PickAt(point));
        Assert.Null(drawing.GroundAt(view, point, (picture.Width, picture.Height)));
        GC.KeepAlive(received);
        GC.KeepAlive(game);
    }

    [Fact]
    public void RotatedStairSeamsAreSceneryOnly()
    {
        CheckSeams("save100-game00", [274120, 4928, 154500, 256], 4, 480, (361, 345), (383, 383));
        CheckSeams("save100-game00", [275840, 8224, 150272, 768], 44, -360, (329, 301), (349, 273));
        CheckSeams("crypt-game00", [303580, -7136, 204032, 256], 30, -240, (619, 371), (641, 369));
    }

    private static void CheckSeams(string save, float[] start, uint frame, int drag, params (int X, int Y)[] pixels)
    {
        if (Load(save, start) is not { } run) return;
        var (game, assets) = run;
        var picture = new Framebuffer(960, 540);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        for (uint f = 0; f <= frame; f++)
        {
            var input = WalkScript.For(f, [], null, idle: true, forward: frame > 4 || drag != 0 ? (3, 81) : null);
            drawing.Scene = game.Frame(input).Scene;
        }
        var camera = new FollowCamera(CameraMode.Strategic);
        var keys = default(CameraKeys) with { OrbitPixels = drag };
        var view = camera.View(drawing.Scene, game.LastOverlay, drawing.CameraSpace, keys, 0.033f, 0, game.SoloPoseFrame);
        drawing.World(drawing.Scene, game.LastOverlay, view, "", null, pickInView: true);
        foreach (var pixel in pixels)
        {
            Assert.True(picture.Depth[pixel.Y * picture.Width + pixel.X] > 0, $"Gap in {save} at {pixel}");
            Assert.Equal(ScenePick.None, drawing.PickAt(pixel));
            if (drag != 0) Assert.Null(drawing.GroundAt(view, pixel, (picture.Width, picture.Height)));
        }
        GC.KeepAlive(game);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheUpperFlightCannotHideTheMemberOrTakeALowerFloorClick(bool guest)
    {
        if (Load("save100-game00", [275840, 2656, 150272, 768]) is not { } run) return;
        var (game, assets) = run;
        var (scene, overlay, received) = FrameAt(game, guest, 4);
        var picture = new Framebuffer(480, 270);
        var reference = new Framebuffer(picture.Width, picture.Height);
        var renderer = new SceneRenderer(assets, game.ModelNames, game.BspNames);
        using var drawing = new SoftwareDrawing(null, renderer, picture);
        using var clear = new SoftwareDrawing(null, renderer, reference);
        var camera = new FollowCamera(CameraMode.Strategic);
        drawing.Scene = scene;
        // Keep the same pose and camera but omit the building for the reference silhouette.
        var actors = new SceneFrame(scene.TimeMs, scene.Spoke, scene.InteriorBspId, scene.Camera, scene.Atmosphere,
            scene.Objects, scene.ObjectCount, null, 0) { PartyCount = scene.PartyCount };
        for (var angle = 0; angle < 16; angle++)
        {
            var keys = default(CameraKeys) with { OrbitPixels = angle == 0 ? 0 : 60 };
            var view = camera.View(scene, overlay, drawing.CameraSpace, keys, 0.033f, 0, game.SoloPoseFrame);
            drawing.World(scene, overlay, view, "", null, pickInView: true);
            clear.World(actors, overlay, view, "", null, pickInView: true);
            var body = 0;
            for (var k = 0; k < reference.Depth.Length; k++)
            {
                if (reference.Depth[k] <= 0 || reference.Pick[k] != ScenePick.None) continue;
                body++;
                Assert.Equal(reference.Depth[k], picture.Depth[k]);
            }
            Assert.True(body > 100);
            if (angle != 13) continue;
            var ground = drawing.GroundAt(view, (250, 160), (picture.Width, picture.Height));
            Assert.InRange(Assert.IsType<Vector3>(ground).Y, 2303, 2305);
        }
        GC.KeepAlive(received);
        GC.KeepAlive(game);
    }

    [Fact]
    public void TheTempleLiftIsOutsideTheRecordedBuildingBounds()
    {
        if (Load("made-fix4b-lift2") is not { } run) return;
        var (game, assets) = run;
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var scene = game.Frame(WalkScript.For(0)).Scene;
        var p = scene.ObjectSpan[0].Position;
        var feet = new Vector3(p.X, p.Y, p.Z);
        Assert.Equal(-14336f, space.Floor(scene, feet));
        var room = Assert.IsType<StrategicRoom>(space.Room(scene, ViewPoint.Of(scene.Camera).Eye, feet.Y));
        Assert.Equal(1, room.Coverage(feet));
        GC.KeepAlive(game);
    }

    [Fact]
    public void ATargetMovingBehindTheCeilingNeedsANewVisibilityRay()
    {
        if (Load("save100-game00", [275840, 2656, 150272, 768]) is not { } run) return;
        var (game, assets) = run;
        var scene = game.Frame(WalkScript.For(0)).Scene;
        var eye = ViewPoint.Of(scene.Camera).Eye;
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var room = Assert.IsType<StrategicRoom>(space.Room(scene, eye, scene.ObjectSpan[0].Position.Y));
        var target = new SceneObjectId(1);
        var near = eye - Vector3.UnitY * 64;
        var above = eye + Vector3.UnitY * (room.Ceiling + 512);
        Assert.True(space.CanSee(scene, target, eye, near, room));
        Assert.False(space.CanSee(scene, target, eye, above, room));
        Assert.True(space.CanSee(scene, target, eye, near, room));
        GC.KeepAlive(game);
    }

    [Fact]
    public void TheGuestCanOrbitBetweenUpdatesWhileTheHostWalksUpstairs()
    {
        if (Load("save100-game00", [275840, 2656, 150272, 768]) is not { } run) return;
        var (game, assets) = run;
        var guestSlot = game.World.World.Party.First(id => id != game.World.Steered);
        var seat = game.AddSeat([guestSlot]);
        var hostSpace = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var guestSpace = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var hostCamera = new FollowCamera(CameraMode.Strategic);
        var guestCamera = new FollowCamera(CameraMode.Strategic);
        var turn = default(CameraKeys) with { OrbitRight = true };
        for (uint frame = 0; frame <= 24; frame++)
        {
            var walk = WalkScript.For(frame, [], null, idle: true, forward: (3, 25));
            var pair = game.Frames([walk, WalkScript.For(frame, [], null, idle: true)]);
            if (frame % 8 != 0) continue;
            var level = NetFrame.Level(game.ModelNames, game.BspNames, pair[1].Scene.Water);
            var sent = NetFrame.Of(pair[1], seat.LastOverlay, PanelValues.Empty, level);
            var received = FrameCodec.Decode(FrameCodec.Encode(sent, null), null);
            var scene = received.Output().Scene;
            var overlay = received.Overlay;
            var host = hostCamera.View(pair[0].Scene, game.LastOverlay, hostSpace, default, 0.033f, 0);
            var guest = guestCamera.View(scene, overlay, guestSpace, default, 0.033f, 0);
            var orbit = guestCamera.View(scene, overlay, guestSpace, turn, 0.033f, 0);
            var room = Assert.IsType<StrategicRoom>(guest.Subject?.Strategy?.Room);
            Assert.Equal(guestSlot, guest.Subject?.Slot);
            Assert.NotEqual(host.Subject?.Slot, guest.Subject?.Slot);
            Assert.NotSame(host.Subject?.Strategy?.Room, room);
            Assert.Same(room, orbit.Subject?.Strategy?.Room);
            Assert.NotEqual(guest.Eye, orbit.Eye);
            if (frame == 24) Assert.NotEqual(host.Subject?.Strategy?.Eye, room.Eye);
            Assert.True(sent.SameAs(received));
        }
    }

    [Fact]
    public void TheDescendingCryptLiftCarriesTheCutawayOnTheHostAndGuest()
    {
        if (Load("made-fix3b-g15a") is not { } run) return;
        var (game, assets) = run;
        var hostSpace = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var guestSpace = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var camera = new FollowCamera(CameraMode.Strategic);
        var guestCamera = new FollowCamera(CameraMode.Strategic);
        float start = 0;
        for (uint frame = 0; frame <= 110; frame++)
        {
            var output = game.Frame(new FrameInput(frame, 33, 0, 320, 200, ScenePick.None));
            if (frame is not (0 or 40 or 60 or 82 or 110)) continue;
            var scene = output.Scene;
            var level = NetFrame.Level(game.ModelNames, game.BspNames, scene.Water);
            var host = NetFrame.Of(output, game.LastOverlay, PanelValues.Empty, level);
            var guest = FrameCodec.Decode(FrameCodec.Encode(host, null), null);
            var view = camera.View(scene, game.LastOverlay, hostSpace, default, 0.033f, 0);
            var other = guestCamera.View(guest.Output().Scene, guest.Overlay, guestSpace, default, 0.033f, 0);
            var room = Assert.IsType<StrategicRoom>(view.Subject?.Strategy?.Room);
            var copy = Assert.IsType<StrategicRoom>(other.Subject?.Strategy?.Room);
            var feet = scene.ObjectSpan[0].Position;
            if (frame == 0) start = feet.Y;
            if (frame == 82) Assert.True(start - feet.Y > 1900);
            var centre = StrategicRoom.Size / 2 * (StrategicRoom.Size + 1);
            var platform = room.Eye.Y + StrategicRoom.Ground(room.Columns[centre]);
            Assert.InRange(feet.Y - platform, 28, 38);
            Assert.Equal(1, room.Coverage(new Vector3(feet.X, platform, feet.Z)));
            Assert.InRange(view.Eye.Y - feet.Y, 5400, 5600);
            Assert.Equal(view.Eye, other.Eye);
            for (var i = 0; i < room.Columns.Length; i++) Assert.Equal(room.Columns[i], copy.Columns[i]);
            Assert.Equal(room.Ranges, copy.Ranges);
            Assert.Equal(room.Indirect, copy.Indirect);
            Assert.NotSame(room, copy);
            Assert.Same(copy, guestSpace.Room(guest.Output().Scene, copy.Eye, feet.Y));
            Assert.True(guest.SameAs(host));
            if (frame == 110) CheckLandingLights(game, assets, scene, room);
        }
    }

    private static void CheckLandingLights(WalkGame game, SceneAssets assets, SceneFrame scene, StrategicRoom room)
    {
        var first = ViewPoint.Of(scene.Camera);
        var all = new List<SceneSprite>();
        var visible = new List<SceneSprite>();
        assets.GlowSprites(scene, game.ModelNames, game.BspNames, first.Eye, first.Forward, all);
        assets.GlowSprites(scene, game.ModelNames, game.BspNames, first.Eye, first.Forward, visible, room.Hides);
        Assert.True(visible.Count < all.Count);
    }

    [Fact]
    public void TheSoftwareAndGpuPickPassesAgreeOnTheLowerLanding()
    {
        if (Environment.GetEnvironmentVariable("WW_TEST_GPU") != "1") return;
        if (Load("made-fix3b-g15a") is not { } run) return;
        var (game, assets) = run;
        for (uint frame = 0; frame < 82; frame++)
        {
            game.Frame(WalkScript.For(frame, [], null, idle: true));
        }
        var scene = game.Frame(WalkScript.For(82, [], null, idle: true)).Scene;
        var renderer = new SceneRenderer(assets, game.ModelNames, game.BspNames);
        var camera = new FollowCamera(CameraMode.Strategic);
        var view = camera.View(scene, game.LastOverlay, renderer.CameraSpace, default, 0, 0, game.SoloPoseFrame);
        Assert.NotNull(view.Subject?.Strategy?.Room);
        var picture = new Framebuffer(960, 540);
        using var drawing = new SoftwareDrawing(null, renderer, picture);
        drawing.World(scene, game.LastOverlay, view, "", null, pickInView: true);
        var lift = ScenePick.BspModel(1, 23);
        var pixel = Assert.IsType<(int X, int Y)>(TacticalPicks.VisiblePixel(picture, lift));
        Assert.True(SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO), SDL3.SDL_GetError());
        try
        {
            using var device = GpuDevice.TryCreate(null, 1, false, out var why);
            Assert.True(device is not null, why);
            using var gpu = new GpuRenderer(device, assets, game.ModelNames, game.BspNames);
            Assert.Equal(lift, gpu.Pick(scene, picture.Width, picture.Height, pixel, view));
            GC.KeepAlive(game);
        }
        finally
        {
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
        }
    }

    internal static (SceneFrame, WalkOverlay, NetFrame?) FrameAt(WalkGame game, bool guest, uint frame)
    {
        var seat = guest ? game.AddSeat([game.World.World.Party.First(id => id != game.World.Steered)]) : null;
        FrameOutput output = default;
        for (uint f = 0; f <= frame; f++)
        {
            var step = WalkScript.For(f, [], null, idle: true, forward: (3, 81));
            output = guest ? game.Frames([WalkScript.For(f, [], null, idle: true), step])[1] : game.Frame(step);
        }
        if (seat is null) return (output.Scene, game.LastOverlay, null);
        var level = NetFrame.Level(game.ModelNames, game.BspNames, output.Scene.Water);
        var sent = NetFrame.Of(output, seat.LastOverlay, PanelValues.Empty, level);
        var received = FrameCodec.Decode(FrameCodec.Encode(sent, null), null);
        return (received.Output().Scene, received.Overlay, received);
    }

    internal static (WalkGame Game, SceneAssets Assets)? Load(string name, float[]? placement = null)
    {
        var folder = TestSettings.GameFolder();
        var save = folder is null ? null : Path.Combine(folder, $"../../fixtures/{name}.sav");
        if (folder is null || !File.Exists(save))
        {
            TestSettings.NotRun($"NOT RUN: the strategic floor needs the game copy and {name}.sav");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var start = LevelLoader.LoadSave(File.ReadAllBytes(save), files);
        return (new WalkGame(placement is null ? start : LevelLoader.Placed(start, placement)), SceneAssets.ForMultiplayer(files));
    }

    private static MeshBatch Plane(float left, float right) =>
        Quad(new(left, 0, -1800), new(right, 0, -1800), new(left, 0, 1800));

    private static MeshBatch Wall(float x, float bottom, float top) =>
        Quad(new(x, bottom, -1800), new(x, top, -1800), new(x, bottom, 1800));
}

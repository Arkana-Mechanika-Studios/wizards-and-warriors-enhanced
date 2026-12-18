using System.Numerics;
using SDL;
using WW.Host.Common.Gpu;
using WW.Host.Sdl;
using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

// new: Check the real footprint separately from the ring's position on the screen.
[Collection("console")]
public sealed unsafe class SelectionRingTests
{
    [Theory]
    [InlineData(384, 610)]
    [InlineData(1800, 448)]
    public void TheRingFitsBesideAWallButKeepsItsSizeAcrossAStep(int height, int radius)
    {
        var faces = new List<ShadowFace>();
        Add(faces, Floor(-1200, 512, 0));
        Add(faces, Floor(512, 1200, height));
        Add(faces, Quad(new(512, 0, -1200), new(512, height, -1200), new(512, 0, 1200)));
        var (map, mesh) = Draw(faces);
        Assert.Equal(6, Assert.IsType<MeshBatch>(mesh).Indices.Length);
        // All triangles share one ring. Look along both axes, including across the step.
        const int centre = ShadowMap.Size / 2 * (ShadowMap.Size + 1);
        var offset = radius / 24;
        foreach (var direction in new[] { -1, 1, -ShadowMap.Size, ShadowMap.Size })
            Assert.Equal(1, map.Owner[centre + direction * offset]);
        Assert.Equal(0, map.Owner[centre + (radius == 448 ? 610 : 448) / 24]);
    }

    [Fact]
    public void TheFloorGridAloneCannotBridgeAHoleOrBorrowAnotherStorey()
    {
        var faces = new List<ShadowFace>();
        Add(faces, Floor(-1200, 1200, -1500));
        Add(faces, Floor(-1200, 1200, 1800));
        Assert.Null(Draw(faces).Mesh);
        Add(faces, Floor(-1200, 0, 0));
        var (map, mesh) = Draw(faces);
        Assert.NotNull(mesh);
        Assert.Contains(1, map.Owner);
        for (var i = 0; i < map.Owner.Length; i++)
            if (i % ShadowMap.Size >= ShadowMap.Size / 2) Assert.Equal(0, map.Owner[i]);
    }

    [Fact]
    public void TheHostsRingStaysGoldWhereTheTwoRingsCross()
    {
        if (StrategicFloorTests.Load("crypt-game00", [303580, -7136, 204032, 256]) is not { } run) return;
        var (game, assets) = run;
        game.AddSeat([game.World.World.Party.First(id => id != game.World.Steered)]);
        FrameOutput host = default;
        for (uint frame = 0; frame <= 20; frame++)
        {
            var walk = WalkScript.For(frame, [], null, idle: true, forward: (3, 81));
            host = game.Frames([walk, WalkScript.For(frame, [], null, idle: true)])[0];
        }
        var scene = host.Scene;
        var picture = new Framebuffer(960, 540);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        drawing.Scene = scene;
        var camera = new FollowCamera(CameraMode.Strategic);
        var keys = default(CameraKeys) with { OrbitPixels = 207 };
        var view = camera.View(scene, game.LastOverlay, drawing.CameraSpace, keys, 0.033f, 0, game.SoloPoseFrame);
        drawing.World(scene, game.LastOverlay, view, "", null, pickInView: true);
        // Twin at frame 20. Both strokes cross to the right of the host's feet.
        Assert.True(HasInk(picture.Rgba, 516, 268, gold: true), "Host ring lost on software");
        if (Environment.GetEnvironmentVariable("WW_TEST_GPU") != "1") return;
        Assert.True(SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO), SDL3.SDL_GetError());
        try
        {
            using var device = GpuDevice.TryCreate(null, 4, false, out var why);
            Assert.True(device is not null, why);
            using var gpu = new GpuDrawing(device, assets, game.ModelNames, game.BspNames, 960, 540, ownsDevice: false);
            gpu.Scene = scene;
            gpu.World(scene, game.LastOverlay, view, "", null, pickInView: true);
            Assert.True(HasInk(gpu.Picture.Rgba, 516, 268, gold: true), "Host ring lost on GPU");
        }
        finally
        {
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
            GC.KeepAlive(game);
        }
    }

    [Theory]
    [InlineData(false, 80, 480)] // Twin, facing back along the wall
    [InlineData(true, 44, -300)] // Broken, with the other member on the bend
    public void StoneDoesNotBreakTheArcAndRingsCannotTintActors(bool guest, uint frame, int orbit)
    {
        float[] start = guest ? [303422, -1888, 181555, 512] : [303580, -7136, 204032, 256];
        if (StrategicFloorTests.Load("crypt-game00", start) is not { } run) return;
        var (game, assets) = run;
        var (scene, overlay, received) = StrategicFloorTests.FrameAt(game, guest, frame);
        var picture = new Framebuffer(960, 540);
        var reference = new Framebuffer(960, 540);
        var renderer = new SceneRenderer(assets, game.ModelNames, game.BspNames);
        using var drawing = new SoftwareDrawing(null, renderer, picture);
        using var plain = new SoftwareDrawing(null, renderer, reference);
        drawing.Scene = scene;
        var camera = new FollowCamera(CameraMode.Strategic);
        var keys = default(CameraKeys) with { OrbitPixels = orbit };
        var view = camera.View(scene, overlay, drawing.CameraSpace, keys, 0.033f, 0, game.SoloPoseFrame);
        drawing.World(scene, overlay, view, "", null, pickInView: true);
        var subject = Assert.IsType<FollowSubject>(view.Subject);
        var focus = Assert.IsType<StrategicFocus>(subject.Strategy);
        var unmarked = view with { Subject = subject with { Strategy = focus with { Amount = 0 } } };
        plain.World(scene, overlay, unmarked, "", null, pickInView: true);
        Assert.True(picture.Depth.AsSpan().SequenceEqual(reference.Depth), "Ring changed depth");
        Assert.True(picture.Pick.AsSpan().SequenceEqual(reference.Pick), "Ring changed picks");

        // Omit the building to locate the silhouettes. Compare actor colours
        // using the same lighting and background, with and without the ink.
        var colours = reference.Rgba.ToArray();
        var actors = new SceneFrame(scene.TimeMs, scene.Spoke, scene.InteriorBspId, scene.Camera, scene.Atmosphere,
            scene.Objects, scene.ObjectCount, null, 0) { PartyCount = scene.PartyCount };
        plain.World(actors, overlay, view, "", null, pickInView: true);
        var checkedPixels = 0;
        for (var i = 0; i < reference.Depth.Length; i++)
        {
            if (reference.Depth[i] <= 0 || picture.Depth[i] != reference.Depth[i]) continue;
            Assert.True(picture.Rgba.AsSpan(i * 4, 3).SequenceEqual(colours.AsSpan(i * 4, 3)),
                $"Actor tint at ({i % 960}, {i / 960})");
            checkedPixels++;
        }
        Assert.True(checkedPixels > 100, "Missing silhouette");
        CheckArc(scene, view, picture, subject.BodySlot, gold: true);
        if (guest) CheckArc(scene, view, picture, 0, gold: false);
        GC.KeepAlive(received);
        GC.KeepAlive(game);
    }

    // The arcs nearest the viewer used to disappear into the wall cut.
    private static void CheckArc(SceneFrame scene, ViewPoint view, Framebuffer picture, int slot, bool gold)
    {
        var (across, up) = view.HalfTangents(960f / 540);
        var back = Vector3.Normalize(new Vector3(-view.Forward.X, 0, -view.Forward.Z));
        var body = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature && o.Id.Value == slot);
        var feet = new Vector3(body.Position.X, body.Position.Y, body.Position.Z);
        for (var i = -10; i <= 10; i++)
        {
            var angle = i * MathF.PI / 36;
            var direction = back * MathF.Cos(angle) + view.Right * MathF.Sin(angle);
            var ray = feet + direction * (gold ? 448 : 610) - view.Eye;
            var depth = Vector3.Dot(ray, view.Forward);
            var x = (int)(480 * (1 + Vector3.Dot(ray, view.Right) / depth / across));
            var y = (int)(270 * (1 - Vector3.Dot(ray, view.Up) / depth / up));
            Assert.True(HasInk(picture.Rgba, x, y, gold), $"Missing ring for slot {slot} at ({x}, {y})");
        }
    }

    // Sample within one pixel of the projected centreline to allow for rounding.
    private static bool HasInk(byte[] rgba, int x, int y, bool gold)
    {
        for (var row = y - 1; row <= y + 1; row++)
        {
            for (var col = x - 1; col <= x + 1; col++)
            {
                var i = (row * 960 + col) * 4;
                var contrast = rgba[i] - rgba[i + 2];
                if (gold ? contrast > 50 : contrast < -50) return true;
            }
        }
        return false;
    }

    private static (ShadowMap Map, MeshBatch? Mesh) Draw(List<ShadowFace> faces)
    {
        var floor = new StrategicFloor();
        var eye = Vector3.UnitY * 1536;
        floor.Collect(Floor(-1200, 1200, 0), -eye, null);
        var focus = new StrategicFocus(eye, Vector2.UnitX, 1) { Room = floor.Build(eye, 0, 3000) };
        var map = new ShadowMap();
        var atlas = new ShadowAtlas();
        SelectionRing.Draw(new PartyMarker(focus, true, default), new Vector3(0, 6000, -3500), faces, map, atlas);
        return (map, atlas.Mesh());
    }

    private static MeshBatch Floor(float left, float right, float height) =>
        Quad(new(left, height, -1200), new(right, height, -1200), new(left, height, 1200));

    private static void Add(List<ShadowFace> faces, MeshBatch mesh)
    {
        for (var i = 0; i < mesh.Indices.Length; i += 3)
            faces.Add(ShadowFace.From(mesh, i, default, null));
    }
}

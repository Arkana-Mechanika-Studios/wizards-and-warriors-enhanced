using System.Numerics;
using WW.HostApi;
using WW.Net;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

[Collection("console")]
public sealed class PartyShadowTests
{
    private static readonly SceneMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);
    private static readonly MeshBatch Pose = Quad(new(0, 0, -250), new(0, 1650, -250), new(0, 0, 250));
    private static readonly MeshBatch Floor = Quad(new(-4000, 0, -4000), new(4000, 0, -4000), new(-4000, 0, 4000));
    private static readonly ShadowLight Sun = new(Vector2.UnitX, 0.6f);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFirstWallTakesTheUpperShadowAndHidesTheFloorBehindIt(bool wallFirst)
    {
        var shadow = new PartyShadow();
        shadow.Begin(0);
        var wall = Quad(new(600, 0, -2000), new(600, 3000, -2000), new(600, 0, 2000));
        shadow.Receive(wallFirst ? wall : Floor, default, null);
        shadow.Receive(wallFirst ? Floor : wall, default, null);
        shadow.Receive(wall, new Vector3(200, 0, 0), null);
        shadow.Receive(Floor, new Vector3(0, 2100, 0), null);
        var mesh = Draw(shadow);
        var points = Points(mesh);
        Assert.Contains(points, p => p.X < 100 && p.Y < 10);
        Assert.Contains(points, p => p.X is > 580 and < 600 && p.Y > 850);
        Assert.All(points, p => Assert.InRange(p.X, -250, 660));
        Assert.DoesNotContain(points, p => p.Y > 1350);
    }

    [Theory]
    [InlineData(480)]
    [InlineData(3000)]
    public void TheOutdoorMarkerSkipsTheGateAndItsStoneBase(int height)
    {
        var shadow = new PartyShadow();
        shadow.Begin(0);
        shadow.Receive(Quad(new(1200, 0, -800), new(1200, height, -800), new(1200, 0, 800)), default, null);
        var focus = new StrategicFocus(Vector3.UnitY * 1536, Vector2.UnitX, 1)
        {
            RaisedEye = new Vector3(-1800, 5400, 0),
        };
        var marker = new PartyMarker(focus, true, Vector3.Zero);
        Assert.Null(shadow.Project([], Identity, default, default, marker));

        shadow.Begin(0);
        shadow.Receive(Floor, default, null);
        Assert.NotNull(shadow.Project([], Identity, default, default, marker));
    }

    [Fact]
    public void TheShadowFollowsBothHalvesOfABentRamp()
    {
        var shadow = new PartyShadow();
        shadow.Begin(0);
        shadow.Receive(Quad(new(-1000, 0, -1600), new(500, 0, -1600), new(-1000, 0, 1600)), default, null);
        shadow.Receive(Quad(new(500, 0, -1600), new(3500, 1500, -1600), new(500, 0, 1600)), default, null);
        var points = Points(Draw(shadow));
        Assert.Contains(points, p => p.X < 200);
        Assert.Contains(points, p => p.Y > 300);
        foreach (var p in points)
        {
            var surface = Math.Max(0, (p.X - 500) * 0.5f);
            Assert.InRange(p.Y - surface, 0, 12);
        }
    }

    [Fact]
    public void NoTriangleConnectsTheEdgesAcrossAnEmptyDrop()
    {
        var shadow = new PartyShadow();
        shadow.Begin(0);
        shadow.Receive(Quad(new(-2000, 0, -1200), new(450, 0, -1200), new(-2000, 0, 1200)), default, null);
        shadow.Receive(Quad(new(1300, -600, -1200), new(3000, -600, -1200), new(1300, -600, 1200)), default, null);
        var mesh = Draw(shadow);
        var points = Points(mesh);
        Assert.Contains(points, p => p.Y < -580);
        Assert.Contains(points, p => p.Y > 0);
        foreach (var triangle in mesh.Indices.Chunk(3))
        {
            Assert.True(triangle.All(i => points[i].X < 460) || triangle.All(i => points[i].X > 1280));
        }
    }

    [Fact]
    public void ASlidingAndTurningDoorReleasesTheShadowToTheFloor()
    {
        var shadow = new PartyShadow();
        var door = Quad(new(-1200, 0, 0), new(1200, 0, 0), new(-1200, 2200, 0));
        var turned = new SceneMatrix(0, 0, -1, 0, 1, 0, 1, 0, 0);
        var closed = Project(turned, 0);
        Assert.Contains(closed, p => p.Y > 800 && p.X is > 580 and < 600);
        Assert.All(Project(turned, 3000), p => Assert.InRange(p.Y, 0, 10));
        Assert.Contains(Project(Identity, 0), p => p.X > 1500);

        Vector3[] Project(SceneMatrix rotation, float travel)
        {
            shadow.Begin(0);
            shadow.Receive(Floor, default, null);
            shadow.Receive(door, new Vector3(600, 0, travel), rotation);
            return Points(Draw(shadow));
        }
    }

    [Fact]
    public void TwoLightsReachOppositeWallsAndNoProjectionSurvivesTheNextMember()
    {
        var shadow = new PartyShadow();
        shadow.Begin(0);
        var wall = Quad(new(0, 0, -1200), new(0, 2300, -1200), new(0, 0, 1200));
        shadow.Receive(wall, Vector3.UnitX * 500, null);
        shadow.Receive(wall, -Vector3.UnitX * 500, null);
        var points = Points(Assert.IsType<MeshBatch>(shadow.Project([Pose], Identity, default,
            (new ShadowLight(Vector2.UnitX, 0.3f), new ShadowLight(-Vector2.UnitX, 0.2f)))));
        Assert.Contains(points, p => p.X > 480 && p.Y > 900);
        Assert.Contains(points, p => p.X < -480 && p.Y > 900);
        shadow.Begin(0);
        Assert.Null(shadow.Project([Pose], Identity, default, (Sun, default)));
    }

    [Fact]
    public void TheCryptSconceReachesTheSideWallInTheGuestScene()
    {
        var folder = TestSettings.GameFolder();
        var save = folder is null ? null : Path.Combine(folder, "../../fixtures/crypt-game00.sav");
        if (folder is null || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: wall shadows need the game copy and the crypt save");
            return;
        }
        var files = new FolderGameFiles(folder);
        var start = LevelLoader.LoadSave(File.ReadAllBytes(save), files);
        var game = new WalkGame(LevelLoader.Placed(start, [291600, 2080, 150920, 864]));
        var output = game.Frame(new FrameInput(0, 33, 0, 320, 200, ScenePick.None));
        var level = NetFrame.Level(game.ModelNames, game.BspNames, output.Scene.Water);
        var host = NetFrame.Of(output, game.LastOverlay, PanelValues.Empty, level);
        var guest = FrameCodec.Decode(FrameCodec.Encode(host, null), null);
        var scene = guest.Output().Scene;
        var assets = SceneAssets.ForMultiplayer(files);
        var space = new CameraSpace(assets, guest.ModelNames, guest.BspNames);
        var view = new FollowCamera(CameraMode.Follow).View(scene, guest.Overlay, space, default, 0.03f, 0);
        var subject = Assert.IsType<FollowSubject>(view.Subject);
        var body = subject.Reveal(scene.ObjectSpan.ToArray().Single(o => o.Id.Value == subject.Slot));
        var motion = assets.MemberMotion(body, scene.PartyCount, guest.ModelNames, following: true);
        var mesh = Assert.IsType<MeshBatch>(space.Shadow(scene, body, motion));
        Assert.Contains(Points(mesh), p => p.Y > 800 && p.Z is > 600 and < 650);
        var pixels = mesh.Texture.Rgba.ToArray();
        var turned = scene with { Camera = scene.Camera with { ViewMatrix = DebugCamera.Axes(1.7f, 0) } };
        var other = Assert.IsType<MeshBatch>(space.Shadow(turned, body, motion));
        Assert.Equal(mesh.Vertices, other.Vertices);
        Assert.Equal(pixels, other.Texture.Rgba);
        Assert.True(guest.SameAs(host));
    }

    private static MeshBatch Draw(PartyShadow shadow) =>
        Assert.IsType<MeshBatch>(shadow.Project([Pose], Identity, default, (Sun, default)));

    private static Vector3[] Points(MeshBatch mesh) =>
        mesh.Vertices.Chunk(MeshBatch.Stride).Select(v => new Vector3(v)).ToArray();

}

// new: Two triangles forming a floor, wall or model in camera tests.
internal static class CameraTestMesh
{
    public static MeshBatch Quad(Vector3 a, Vector3 b, Vector3 c)
    {
        var vertices = new float[4 * MeshBatch.Stride];
        var i = 0;
        foreach (var p in new[] { a, b, c, b + c - a })
        {
            p.CopyTo(vertices, i);
            i += MeshBatch.Stride;
        }
        return new MeshBatch(vertices, [0, 1, 2, 1, 3, 2], new TextureImage(1, 1, [0, 0, 0, 255]), null, default);
    }
}

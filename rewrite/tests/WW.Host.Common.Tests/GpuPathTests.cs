using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>
/// The GPU renderer's own logic, without a GPU: its projection agrees with the software renderer's in the 4:3 view and widens only at the
/// sides; the pick's pixel crop; culling; the lightmap pages; the debug camera's axes; the day's light.
/// </summary>
// new: no original counterpart; ordinary tests of host drawing code
public sealed class GpuPathTests
{
    private static readonly SceneMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    // a turned and tilted camera, as the game's matrix is: rows are the world axes in camera space
    private static SceneMatrix Turned()
    {
        var axes = DebugCamera.Axes(0.7f, -0.3f);
        return axes;
    }

    /// <summary>At 4:3 a point lands on the same pixel as in the software renderer (ViewTransform: 90 degrees across at zoom 2).</summary>
    [Fact]
    public void TheFourByThreeViewProjectsAsTheSoftwareRenderer()
    {
        const int width = 640, height = 480;
        var eye = new SceneVec3(1000, 500, -2000);
        var camera = new SceneCamera(eye, Turned(), 2f);
        var soft = ViewTransform.For(camera, width, height);
        var clip = ViewPoint.Of(camera).ViewProjection(width / (float)height);
        var random = new Random(7);
        for (var i = 0; i < 200; i++)
        {
            var p = new Vector3(eye.X + random.Next(-5000, 5000), eye.Y + random.Next(-2000, 2000), eye.Z + random.Next(-5000, 5000));
            var (cx, cy, cz) = soft.ToCamera(p.X, p.Y, p.Z);
            if (cz < 100)
            {
                continue;
            }
            var (sx, sy) = (soft.CenterX + (soft.FocalLength * cx / cz), soft.CenterY - (soft.FocalLength * cy / cz));
            var c = Vector4.Transform(new Vector4(p, 1), clip);
            var (gx, gy) = ((c.X / c.W + 1) * width / 2, (1 - (c.Y / c.W)) * height / 2);
            Assert.InRange(gx - sx, -0.01, 0.01);
            Assert.InRange(gy - sy, -0.01, 0.01);
            Assert.InRange(c.Z / c.W, 0f, 1f);                  // reverse depth: between the near plane (1) and infinity (0)
        }
    }

    /// <summary>A wider picture sees as high as the 4:3 one and further to the sides; a taller one keeps the 90 degrees across.</summary>
    [Fact]
    public void AWidePictureWidensOnlyAtTheSides()
    {
        var view = new ViewPoint(Vector3.Zero, Identity, 2f);
        var (across43, up43) = view.HalfTangents(4f / 3f);
        var (across169, up169) = view.HalfTangents(16f / 9f);
        var (acrossTall, _) = view.HalfTangents(1f);
        Assert.Equal(1f, across43, 5);
        Assert.Equal(up43, up169, 5);
        Assert.True(across169 > across43);
        Assert.Equal(1f, acrossTall, 5);
    }

    /// <summary>The pick's crop makes one pixel the whole 1 x 1 target: a point on that pixel lands inside it, a point on the next pixel outside.</summary>
    [Fact]
    public void ThePixelCropKeepsOnlyItsPixel()
    {
        const int width = 800, height = 600, x = 512, y = 77;
        var view = new ViewPoint(Vector3.Zero, Identity, 2f);
        var aspect = width / (float)height;
        var clip = view.ViewProjection(aspect) * ViewPoint.PixelCrop(x, y, width, height);
        var (across, up) = view.HalfTangents(aspect);
        Vector3 OnPixel(float px, float py, float z) => new(((px / width * 2) - 1) * across * z, (1 - (py / height * 2)) * up * z, z);
        Vector2 Ndc(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p, 1), clip);
            return new Vector2(c.X / c.W, c.Y / c.W);
        }
        var inside = Ndc(OnPixel(x + 0.5f, y + 0.5f, 3000));
        Assert.InRange(inside.X, -1f, 1f);
        Assert.InRange(inside.Y, -1f, 1f);
        var next = Ndc(OnPixel(x + 1.5f, y + 0.5f, 3000));
        Assert.True(next.X > 1f);
    }

    /// <summary>Culling: what is behind the eye, past the edges or past the farthest distance is not drawn; what is in front is.</summary>
    [Fact]
    public void CullingDropsOnlyWhatCannotShow()
    {
        var view = new ViewPoint(Vector3.Zero, Identity, 2f);
        Assert.True(view.Sees(new Vector3(0, 0, 5000), 100, 4f / 3f, 40000));
        Assert.False(view.Sees(new Vector3(0, 0, -5000), 100, 4f / 3f, 40000));
        Assert.False(view.Sees(new Vector3(-8000, 0, 5000), 100, 4f / 3f, 40000));
        Assert.True(view.Sees(new Vector3(-5050, 0, 5000), 100, 4f / 3f, 40000));     // just past the edge, but its sphere reaches in
        Assert.False(view.Sees(new Vector3(0, 0, 50000), 100, 4f / 3f, 40000));
    }

    /// <summary>Lightmap pages: no two maps overlap, each map's border repeats its edge, and a face without a lightmap reads white.</summary>
    [Fact]
    public void LightmapPagesKeepEveryFaceApartAndBordered()
    {
        var random = new Random(3);
        var maps = Enumerable.Range(0, 400).Select(i => i % 7 == 0 ? null : Map(random.Next(1, 40), random.Next(1, 40), (byte)i)).ToList();
        var atlas = new LightmapAtlas(maps);
        var used = new HashSet<(int, int, int)>();
        for (var i = 0; i < maps.Count; i++)
        {
            var at = atlas.Places[i];
            var page = atlas.Pages[at.Page];
            if (maps[i] is not { } map)
            {
                Assert.Equal(255, page.Rgba[(((at.Y * page.Width) + at.X) * 4) + 1]);
                continue;
            }
            for (var y = -1; y <= map.Height; y++)
            {
                for (var x = -1; x <= map.Width; x++)
                {
                    Assert.True(used.Add((at.Page, at.X + x, at.Y + y)), $"map {i} overlaps another at {at.X + x},{at.Y + y}");
                    Assert.Equal(map.Rgba[0], page.Rgba[((((at.Y + y) * page.Width) + at.X + x) * 4)]);   // every luxel of a map is its own colour, the border too
                }
            }
            var (u, v) = atlas.Map(i, map, 0.5f, 0.5f);
            Assert.Equal((at.X + (map.Width / 2f)) / page.Width, u, 5);
            Assert.Equal((at.Y + (map.Height / 2f)) / page.Height, v, 5);
        }
    }

    private static TextureImage Map(int width, int height, byte colour) => new(width, height, [.. Enumerable.Range(0, width * height * 4).Select(_ => colour)]);

    /// <summary>The debug camera's axes are a rotation of the game's handedness (right = up x forward), heading 0 looking along +z.</summary>
    [Fact]
    public void TheDebugCamerasAxesAreTheGamesKind()
    {
        foreach (var (yaw, pitch) in new[] { (0f, 0f), (1.2f, -0.5f), (-2.5f, 0.9f), (0.3f, -1.55f) })
        {
            var view = new ViewPoint(Vector3.Zero, DebugCamera.Axes(yaw, pitch), 2f);
            Assert.Equal(1f, view.Right.Length(), 4);
            Assert.Equal(1f, view.Up.Length(), 4);
            Assert.Equal(1f, view.Forward.Length(), 4);
            Assert.True(Vector3.Distance(view.Right, Vector3.Cross(view.Up, view.Forward)) < 1e-4f);
        }
        Assert.True(Vector3.Distance(new ViewPoint(Vector3.Zero, DebugCamera.Axes(0, 0), 2f).Forward, Vector3.UnitZ) < 1e-6f);
    }

    /// <summary>The party's mode draws the game's own view untouched; a mode's key pressed again goes back to it; free flight starts at the party's view.</summary>
    [Fact]
    public void TheDebugCameraStartsAndEndsAtThePartysView()
    {
        var party = new ViewPoint(new Vector3(100, 2000, 300), DebugCamera.Axes(0.4f, -0.1f), 2f);
        var camera = new DebugCamera();
        Assert.Equal(party, camera.View(party, default, 0.1f, 0));
        camera.Select(CameraMode.Free, party);
        var free = camera.View(party, default, 0.1f, 0);
        Assert.Equal(party.Eye, free.Eye);
        Assert.True(Vector3.Distance(party.Forward, free.Forward) < 1e-4f);
        Assert.True(camera.TakesWalkKeys);
        camera.Select(CameraMode.Free, party);
        Assert.Equal(CameraMode.Party, camera.Mode);
        camera.Select(CameraMode.Overhead, party);
        Assert.True(camera.View(party, default, 0.1f, 0).Eye.Y > party.Eye.Y + 1000);
        Assert.False(camera.TakesWalkKeys);
    }

    /// <summary>The day's light: full at noon, its least at midnight, rising through the morning.</summary>
    [Fact]
    public void TheDaysLightFollowsTheClock()
    {
        Assert.Equal(1f, Atmosphere.DayLight(1200), 4);
        Assert.Equal(0.35f, Atmosphere.DayLight(0), 4);
        var morning = new[] { 400, 500, 600, 700, 730 }.Select(Atmosphere.DayLight).ToArray();
        Assert.True(morning.Zip(morning.Skip(1)).All(p => p.First <= p.Second));
    }
}

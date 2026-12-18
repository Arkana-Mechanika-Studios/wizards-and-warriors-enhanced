using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Tests;

// new: a building can cover an entire lake, part of its shore, or a separate pool below it.
public sealed class WaterTilesTests
{
    private static MeshBatch BlueTile() => WaterTiles.Quad(new TextureImage(1, 1, [0, 0, 200, 255]));

    [Fact]
    public unsafe void OnlyTheOutdoorSurfaceAtTheSameHeightReplacesTheBuildingFace()
    {
        SceneWaterTile* tiles = stackalloc SceneWaterTile[] { new(1, false), new(1, false), new(0, false) };
        SceneWave* waves = stackalloc SceneWave[] { default, new(80, 24, 1, 1) };
        var water = new SceneWater(3, 1, tiles, waves, 2);
        var face = BlueTile();
        var corners = face.Vertices;
        Assert.True(WaterTiles.Fill(water, 0, 0, corners));
        Assert.True(WaterTiles.InteriorOnly(face, 0, water, default));
        Assert.False(WaterTiles.InteriorOnly(face, 1, water, default));
        Assert.False(WaterTiles.InteriorOnly(face with { Style = MeshStyle.None }, 0, water, default));
        Assert.True(WaterTiles.Covered(water, new SceneVec3(1024, 0, 0), corners));
        Assert.False(WaterTiles.Covered(water, new SceneVec3(0, -80, 0), corners));
        Assert.False(WaterTiles.Covered(water, new SceneVec3(1536, 0, 0), corners));
        Assert.False(WaterTiles.Covered(water, new SceneVec3(-1, 0, 0), corners));
        Assert.False(WaterTiles.Covered(default, default, corners));
        corners[1] += 1;
        Assert.False(WaterTiles.Covered(water, default, corners));
        Assert.False(WaterTiles.Fill(water, 2, 0, corners));
    }

    [Fact]
    public unsafe void OnlyWetCornersMoveAndTheShoreStaysAtRest()
    {
        SceneWaterTile* tiles = stackalloc SceneWaterTile[] { new(1, true), new(1, false) };
        SceneWave* waves = stackalloc SceneWave[] { default, new(80, 24, 1, 1) };
        var water = new SceneWater(2, 1, tiles, waves, 2);
        var corners = BlueTile().Vertices;
        Assert.True(WaterTiles.Fill(water, 0, 0, corners));
        WaterTiles.ApplyWaves(corners, 0);
        Assert.Equal(104, corners[1]);
        Assert.Equal(80, corners[MeshBatch.Stride + 1]);
        Assert.Equal(80, corners[^7]);
        Assert.True(WaterTiles.Fill(water, 0, 0, corners));
        WaterTiles.ApplyWaves(corners, 512);
        Assert.Equal(56f, corners[1], 3);
    }

    [Fact]
    public unsafe void TheSurfaceBlendsOverASubmergedObjectWithoutTakingItsPick()
    {
        SceneWaterTile tile = new(1, false);
        SceneWave* waves = stackalloc SceneWave[] { default, new(0, 0, 0, 0) };
        var quad = BlueTile();
        Assert.True(WaterTiles.Fill(new SceneWater(1, 1, &tile, waves, 2), 0, 0, quad.Vertices));
        WaterTiles.ApplyWaves(quad.Vertices, 0);
        var identity = new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1);
        var down = new SceneMatrix(1, 0, 0, 0, 0, -1, 0, 1, 0);
        var view = ViewTransform.For(new SceneCamera(new SceneVec3(512, 512, 512), down, 2), 64, 64);
        var target = new Framebuffer(64, 64);
        target.Clear(0, 0, 0);
        var rasterizer = new TriangleRasterizer { CurrentPick = 42 };
        var red = quad with { Style = MeshStyle.None, Texture = new TextureImage(1, 1, [200, 0, 0, 255]) };
        rasterizer.Draw(target, view, new PlacedBatch(red, identity, new SceneVec3(0, -128, 0), 1f));
        rasterizer.CurrentPick = ScenePick.None;
        rasterizer.Draw(target, view, new PlacedBatch(quad, identity, default, 1f));
        Assert.Equal(42, target.PickAt(30, 34));
        var at = (34 * 64 + 30) * 4;
        Assert.Equal(100, target.Rgba[at]);
        Assert.Equal(100, target.Rgba[at + 2]);
    }
}

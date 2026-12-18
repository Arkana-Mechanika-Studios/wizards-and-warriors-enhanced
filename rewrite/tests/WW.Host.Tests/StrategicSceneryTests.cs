using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Tests;

public sealed class StrategicSceneryTests
{
    [Fact]
    public void TheUpperFlightCanCloseAGapWithoutLeavingABrightStripAboveTheLowerWall()
    {
        var room = new StrategicRoom(Vector3.Zero, 4700);
        const int size = StrategicRoom.Size;
        var cells = new uint[size * size];
        var centre = size * (size / 2) + size / 2;
        cells[centre] = room.EncodeColumn(-3871, -415);
        cells[centre + 2] = room.EncodeColumn(97, 4193);
        room.SetColumns(new StrategicColumns(cells, new uint[cells.Length]));
        var view = Overhead() with { CenterX = 64.5f, CenterY = 64.5f };
        var cover = room.Pixel(view, 64, 64, 3700, RoomSurface.Wall, out var light, out var pick, out var backdrop);
        Assert.Equal(1, cover);
        Assert.True(backdrop);
        Assert.Equal(0, light);
        Assert.False(pick);
        Assert.Equal(-3871, room.FloorAt(Vector2.Zero));
        Assert.True(room.Hides(Vector3.UnitY * 2300));
    }

    [Fact]
    public void FineStripesBlendGraduallyWithoutChangingTheNearView()
    {
        var texture = new SceneryTexture(new TextureImage(2, 1, [0, 0, 0, 255, 255, 255, 255, 255]));
        Assert.Equal(new Vector4(0, 0, 0, 255), texture.Sample(0.25f, 0, 1));
        Assert.Equal(new Vector4(64, 64, 64, 255), texture.Sample(0.25f, 0, 2));
        Assert.Equal(new Vector4(128, 128, 128, 255), texture.Sample(0.25f, 0, 4));
        Assert.Equal(new Vector4(128, 128, 128, 255), texture.Sample(-0.15f, 0, 128));
    }

    [Fact]
    public void AThinOddTextureKeepsItsLastTexelInTheAverage()
    {
        var texture = new SceneryTexture(new TextureImage(1, 3, [0, 0, 0, 255, 0, 0, 0, 255, 255, 120, 45, 255]));
        Assert.Equal(new Vector4(85, 40, 15, 255), texture.Sample(0.5f, 0.125f, 16));
    }

    [Fact]
    public void LeafCoverageKeepsTheLastColumnOfAnOddMask()
    {
        var texture = new SceneryTexture(new TextureImage(3, 1, [9, 6, 3, 0, 9, 6, 3, 0, 9, 6, 3, 255]));
        Assert.Equal(new Vector4(9, 6, 3, 85), texture.Sample(0.5f, 0, 16));
    }

    [Theory]
    [InlineData(0.49f, 17)]
    [InlineData(0.51f, 42)]
    public void AFloatedLeafBlendsOverTheGroundButUsesTheOriginalMaskForPicking(float u, int expectedPick)
    {
        var renderer = new TriangleRasterizer { CurrentPick = 17 };
        var picture = new Framebuffer(128, 128);
        var ground = new TextureImage(1, 1, [0, 0, 200, 255]);
        var leaves = new TextureImage(2, 1, [0, 0, 0, 0, 200, 0, 0, 255]);
        var rotation = DebugCamera.Axes(0, 0);
        renderer.Draw(picture, Overhead(), new PlacedBatch(Plane(ground), rotation, default, 1));
        renderer.CurrentPick = 42;
        // The same sprite drawn as a crown would open over the party.
        renderer.TreeDepth = 9000;
        var leaf = Plane(leaves, u, MeshStyle.Masked);
        renderer.Draw(picture, Overhead(), new PlacedBatch(leaf, rotation, new SceneVec3(0, 500, 0), 1));
        const int centre = 64 * 128 + 64;
        Assert.InRange(picture.Rgba[4 * centre], (byte)95, (byte)105);
        Assert.InRange(picture.Rgba[4 * centre + 2], (byte)95, (byte)105);
        Assert.Equal(expectedPick, picture.Pick[centre]);
        Assert.Equal(expectedPick == 17 ? 1f / 6000 : 1f / 5500, picture.Depth[centre], 7);
        picture.Clear(0, 0, 0);
        renderer.CutCanopy = true;
        renderer.Draw(picture, Overhead(), new PlacedBatch(leaf, rotation, new SceneVec3(0, 500, 0), 1));
        Assert.Equal(0, picture.Rgba[4 * centre]);
        Assert.Equal(ScenePick.None, picture.Pick[centre]);
    }

    [Theory]
    [InlineData(1, 0, 128)]
    [InlineData(0.5f, 0, 255)]
    [InlineData(0.5f, -28, 247)]
    [InlineData(0.5f, 28, 247)]
    public void DistantLeavesAverageSmallHolesButKeepTheOriginalPick(float texelsPerPixel, int offset, int farRed)
    {
        var renderer = new TriangleRasterizer { CurrentPick = 42 };
        var view = Overhead() with { CenterX = 64.5f, CenterY = 64.5f };
        var picture = new Framebuffer(128, 128);
        var leaves = Plane(new TextureImage(2, 2, [
            255, 0, 0, 255, 255, 0, 0, 0,
            255, 0, 0, 0,   255, 0, 0, 255,
        ]), style: MeshStyle.Masked);
        // All three positions hit the same opaque texel. Distant leaves
        // at the edges move faster than the ones beside the character.
        var repeats = texelsPerPixel * view.FocalLength / 2;
        for (var i = 0; i < 4; i++)
        {
            leaves.Vertices[i * MeshBatch.Stride + 3] = 0.25f + ((i & 1) - 0.5f) * repeats;
            leaves.Vertices[i * MeshBatch.Stride + 4] = 0.25f + ((i >> 1) - 0.5f) * repeats;
        }
        Assert.InRange(Red(8600), 254, 255);
        Assert.InRange(Red(20000), farRed - 1, farRed + 1);

        int Red(float distance)
        {
            renderer.TreeDepth = distance;
            picture.Clear(0, 0, 0);
            renderer.Draw(picture, view, new PlacedBatch(leaves, DebugCamera.Axes(0, 0), default, 1));
            var pixel = 64 * 128 + 64 + offset;
            Assert.Equal(42, picture.Pick[pixel]);
            return picture.Rgba[4 * pixel];
        }
    }

    [Fact]
    public void TheShadowUnderAFlightChangesSmoothlyWithoutMovingTheFloorCut()
    {
        var room = new StrategicRoom(Vector3.Zero, 3488);
        var low = room.EncodeColumn(-5728, -2144);
        var high = StrategicRoom.MarkStacked(room.EncodeColumn(32, 3488));
        const int size = StrategicRoom.Size;
        var cells = new uint[size * size];
        for (var i = 0; i < cells.Length; i++)
            cells[i] = i % size <= size / 2 ? low : high;
        room.SetColumns(new StrategicColumns(cells, new uint[cells.Length]));

        var previous = 1f;
        for (var x = -64; x <= 192; x += 8)
        {
            var view = Overhead() with { CenterX = 64.5f, CenterY = 64.5f, Eye = new SceneVec3(x, 6000, 0) };
            var cover = room.Pixel(view, 64, 64, 11728, RoomSurface.Tread, out var light, out var pick, out var backdrop);
            Assert.Equal(1, cover);
            Assert.Equal(x < 64, pick);
            Assert.Equal(x >= 64, backdrop);
            Assert.Equal(x < 64 ? -5728 : 32, room.FloorAt(new Vector2(x, 0)));
            Assert.InRange(previous - light, -0.00001f, 0.12f);
            if (x == 64) Assert.InRange(light, 0.1f, 0.2f);
            previous = light;
        }
        Assert.Equal(0, previous);
    }

    [Fact]
    public void DistantTilesKeepTheirColourAndPickDuringSubpixelMotion()
    {
        var renderer = new TriangleRasterizer { FilterScenery = true, CurrentPick = 42 };
        var view = Overhead();
        var picture = new Framebuffer(128, 128);
        var checker = new TextureImage(2, 2, [
            0, 0, 0, 255, 255, 255, 255, 255,
            255, 255, 255, 255, 0, 0, 0, 255,
        ]);
        var tile = Plane(checker);
        for (var i = 0; i < 4; i++)
        {
            tile.Vertices[i * MeshBatch.Stride + 3] = (i & 1) * 96;
            tile.Vertices[i * MeshBatch.Stride + 4] = (i >> 1) * 96;
        }
        for (var offset = -20; offset <= 20; offset += 5)
        {
            picture.Clear(0, 0, 0);
            renderer.Draw(picture, view, new PlacedBatch(tile, DebugCamera.Axes(0, 0), new SceneVec3(offset, 0, 0), 1));
            const int centre = 64 * 128 + 64;
            Assert.Equal(42, picture.Pick[centre]);
            Assert.Equal(128, picture.Rgba[centre * 4]);
        }
    }

    [Fact]
    public void SlopedRoofEdgesAlsoStayBehindCompanions()
    {
        var room = new StrategicRoom(Vector3.Zero, 1000);
        room.SetColumns(new StrategicColumns(room.EncodeColumn(-1536, 1000)));
        Array.Fill(room.Ranges, 1800);
        // The underside of the Broken staircase is neither a wall nor a level tread.
        var view = Overhead();
        var x = 64 + (int)(view.FocalLength * 1650 / 5000);
        room.Pixel(view, x, 64, 5000, RoomSurface.Building, out var light, out var pick, out var backdrop);
        Assert.True(backdrop);
        Assert.False(pick);
        Assert.InRange(light, 0.01f, 0.65f);
    }

    [Fact]
    public void TheWallFadesBeforeALowCeiling()
    {
        var room = new StrategicRoom(Vector3.Zero, 1400);
        room.SetColumns(new StrategicColumns(room.EncodeColumn(-1536, 1400)));
        var view = Overhead();
        var previous = 1f;
        for (var y = 840; y <= 1360; y += 20)
        {
            var cover = room.Pixel(view, 64, 64, 6000 - y, RoomSurface.Wall, out var light, out var pick, out var backdrop);
            Assert.Equal(1, cover);
            Assert.False(pick);
            Assert.True(backdrop);
            Assert.InRange(previous - light, 0, 0.06f);
            previous = light;
        }
        Assert.True(previous < 0.01f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConnectedCeilingNeverPaintsOverTheLanding(bool ceilingFirst)
    {
        var room = new StrategicRoom(Vector3.Zero, 1000);
        room.SetColumns(new StrategicColumns(room.EncodeColumn(-1536, 1000)));
        Array.Fill(room.Ranges, 1800);
        var renderer = new TriangleRasterizer { Room = room, CurrentPick = ScenePick.BspModel(1, 2) };
        var picture = new Framebuffer(128, 128);
        var plane = Plane(new TextureImage(1, 1, [255, 255, 255, 255]));
        var view = Overhead();
        picture.Clear(0, 0, 0);
        Draw(1000, 1);
        // The cut edge is shaded in the otherwise empty background.
        Assert.Contains(picture.Depth, depth => depth > 0);
        Assert.DoesNotContain(picture.Depth, depth => depth >= 1f / 65536);
        Assert.All(picture.Pick, pick => Assert.Equal(ScenePick.None, pick));
        if (!ceilingFirst) picture.Clear(0, 0, 0);
        Draw(600, 0.5f);
        if (!ceilingFirst) Draw(1000, 1);
        renderer.FinishCeiling(picture);
        var landing = 0;
        for (var i = 0; i < picture.Pick.Length; i++)
        {
            if (picture.Pick[i] != renderer.CurrentPick) continue;
            Assert.InRange(picture.Rgba[4 * i], (byte)126, (byte)128);
            landing++;
        }
        Assert.True(landing > 1000);

        void Draw(int height, float brightness) =>
            renderer.Draw(picture, view, new PlacedBatch(plane, DebugCamera.Axes(0, 0), new SceneVec3(0, height, 0), brightness));
    }

    [Theory]
    [InlineData(0, 127)]
    [InlineData(1, 127)]
    [InlineData(-1, 127)]
    [InlineData(0.25f, 0)]
    [InlineData(0.75f, 255)]
    public void SceneryFiltersAcrossTextureRepeatsButMaskedHolesStayOpen(float u, int expected)
    {
        var renderer = new TriangleRasterizer { FilterScenery = true, CurrentPick = 42 };
        var view = Overhead();
        var picture = new Framebuffer(128, 128);
        var stripes = new TextureImage(2, 1, [0, 0, 0, 0, 255, 255, 255, 255]);
        const int centre = 64 * 128 + 64;
        Paint(default);
        Assert.InRange(Math.Abs(picture.Rgba[centre * 4] - expected), 0, 1);
        Assert.Equal(42, picture.Pick[centre]);
        Paint(MeshStyle.Masked);
        Assert.Equal(u == 0.75f ? 42 : ScenePick.None, picture.Pick[centre]);
        renderer.TreeDepth = 3000;
        renderer.CutCanopy = true;
        Paint(MeshStyle.Masked);
        Assert.Equal(u == 0.75f ? 42 : ScenePick.None, picture.Pick[centre]);
        renderer.TreeDepth = 0;
        renderer.CutCanopy = false;
        renderer.FilterScenery = false;
        Paint(default);
        Assert.Equal(u == 0.75f ? 255 : 0, picture.Rgba[centre * 4]);

        void Paint(MeshStyle style)
        {
            picture.Clear(0, 0, 0);
            renderer.Draw(picture, view, new PlacedBatch(Plane(stripes, u, style), DebugCamera.Axes(0, 0), default, 1));
        }
    }

    private static ViewTransform Overhead() => ViewTransform.For(
        new SceneCamera(new SceneVec3(0, 6000, 0), DebugCamera.Axes(0, -MathF.PI / 2), 2), 128, 128);

    private static MeshBatch Plane(TextureImage texture, float u = 0, MeshStyle style = default) => new([
        -3000, 0, -3000, u, 0, 1, 0, 0,  3000, 0, -3000, u, 0, 1, 0, 0,
        -3000, 0,  3000, u, 0, 1, 0, 0,  3000, 0,  3000, u, 0, 1, 0, 0,
    ], [0, 1, 2, 1, 3, 2], texture, null, style);
}

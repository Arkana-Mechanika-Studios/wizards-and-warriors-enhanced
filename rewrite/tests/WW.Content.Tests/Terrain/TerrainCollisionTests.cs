using WW.Content.ExeTables;
using WW.Content.Scenes;
using WW.Content.Terrain;
using WW.Core;
using WW.Core.Physics;

namespace WW.Content.Tests.Terrain;

/// <summary>The terrain planes built from the map, checked on every recorded camera place of a session (a scene file: the original's own heights), and the water tables.</summary>
public sealed class TerrainCollisionTests
{
    private const float EyeHeight = 1536f;
    // the view's bob is at most 7 * 6 units high and 4 * 6 low
    private const float MostBob = 48f;

    /// <summary>The camera stands 1,536 units above the ground it walks on, give or take the bob: the plane built from the map must give that height wherever the party walked on the plain ground.</summary>
    [Fact]
    public void ThePlanesGiveTheGroundOfARecordedWalk()
    {
        var scene = GameFiles.SceneFile();
        if (GameFiles.Directory is not { } game || string.IsNullOrEmpty(scene) || !File.Exists(scene))
        {
            GameFiles.ReportNotRun(nameof(ThePlanesGiveTheGroundOfARecordedWalk), "the game copy and WW_SCENE_FILE");
            return;
        }
        var tiles = TerrainCollisionBuilder.Tiles(TerrainMapReader.Parse(File.ReadAllBytes(Path.Combine(game, "SPOKE00.TMR"))));
        var frames = SceneFileReader.Parse(File.ReadAllBytes(scene)).Frames;
        int close = 0, compared = 0;
        foreach (var frame in frames.Where(f => f.Spoke == 0))
        {
            var ground = new Vec3(frame.CameraPosition[0], 0f, frame.CameraPosition[2]);
            if (tiles.AdjustBase(ref ground, true) != true)
            {
                continue;
            }
            compared++;
            close += Math.Abs(frame.CameraPosition[1] - EyeHeight - ground.Y) <= MostBob ? 1 : 0;
        }
        Assert.True(compared > 5000, $"only {compared} frames compared");
        // the recording also stands on buildings and is in the air for some frames; on the ground the planes must agree
        Assert.True(close > compared * 0.9, $"{close} of {compared} frames within {MostBob} units of the plane");
    }

    /// <summary>Each plane goes through the three corners of its triangle, for both ways the diagonal runs: this settles the corner order
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)2)]
    [InlineData((byte)8)]
    public void EachPlaneGoesThroughItsTriangle(byte flags)
    {
        short[] h = [10, 200, 300, 450];
        TerrainTile Tile(short height) => new(1, height, default, default, 0, flags, 0, 0);
        var names = new string[1024];
        Array.Fill(names, "");
        var map = new TerrainMap(2, 2, default, names, [Tile(h[0]), Tile(h[1]), Tile(h[2]), Tile(h[3])]);
        var tiles = TerrainCollisionBuilder.Tiles(map);
        float Ground(float x, float z)
        {
            var p = new Vec3(x, 0f, z);
            Assert.True(tiles.AdjustBase(ref p, true));
            return p.Y;
        }
        // tile (0, 0); the corners (0, 0), (1024, 0), (0, 1024) and (1024, 1024): a point just inside each triangle next to each of its corners
        const float In = 1f;
        Assert.Equal(h[0], Ground(In + (flags != 0 ? 1 : 0), flags != 0 ? In / 2 : In), 0.8f);
        Assert.Equal(h[1], Ground(1024 - In, In), 0.8f);
        Assert.Equal(h[2], Ground(In, 1024 - In), 0.8f);
        Assert.Equal(h[3], Ground(1024 - In, 1024 - In), 0.8f);
    }

    [Fact]
    public void TheWaterTablesAreTheGames()
    {
        if (GameFiles.Directory is not { } game)
        {
            GameFiles.ReportNotRun(nameof(TheWaterTablesAreTheGames), "the game copy");
            return;
        }
        var tables = WaterTableReader.Read(ExeImage.Open(File.ReadAllBytes(Path.Combine(game, "deep6.exe"))));
        Assert.Equal(WaterTableReader.TableCount, tables.Length);
        Assert.Equal(new WaveTable(0, 24, 4.7f, 3.3f), tables[1]);
        Assert.Equal(new WaveTable(7936, 8, 4.7f, 3.3f), tables[3]);
        Assert.Equal(new WaveTable(5120, 16, 4.7f, 3.3f), tables[5]);
    }
}

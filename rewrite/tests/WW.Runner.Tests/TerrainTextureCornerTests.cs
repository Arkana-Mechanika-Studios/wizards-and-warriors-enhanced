using WW.TestSupport;
using WW.Content.Terrain;
using WW.Runner.Assets;

namespace WW.Runner.Tests;

/// <summary>
/// Which corner of a tile's picture lands on which corner of the tile, per rotation step: the four corner sets of RenderTile_, and
/// the game's own rotated tile files, which are the canonical file turned as the drawing turns it.
/// </summary>
// new: test of TerrainMesh.TextureCorner; replaces nothing in the original
public sealed class TerrainTextureCornerTests
{
    // the tile corners in RenderTile_'s polygon order: vertex 0 (x, z+1), 1 (x+1, z+1), 2 (x+1, z), 3 (x, z)
    private static readonly (int X, int Z)[] PolygonCorners = [(0, 1), (1, 1), (1, 0), (0, 0)];

    /// <summary>
    /// The uv of the polygon's four vertices for mipflag 0..3, as the cases of the jump table write them (0.5 and size - 0.5 shown as 0 and 1).
    /// </summary>
    [Theory]
    [InlineData(0, new[] { 0, 0, 1, 0, 1, 1, 0, 1 })] //
    [InlineData(1, new[] { 1, 0, 1, 1, 0, 1, 0, 0 })] //
    [InlineData(2, new[] { 1, 1, 0, 1, 0, 0, 1, 0 })] //
    [InlineData(3, new[] { 0, 1, 0, 0, 1, 0, 1, 1 })] //
    public void TheCornersAreRenderTilesCases(int steps, int[] uv)
    {
        for (var vertex = 0; vertex < PolygonCorners.Length; vertex++)
        {
            var (u, v) = TerrainMesh.TextureCorner(PolygonCorners[vertex].X, PolygonCorners[vertex].Z, steps);
            Assert.Equal((uv[2 * vertex], uv[(2 * vertex) + 1]), ((int)u, (int)v));
        }
    }

    /// <summary>
    /// Every rotated tile file of the game (e.g. 11H1 beside 111H) is the canonical file drawn with the name's rotation steps, pixel for pixel: the drawing turns
    /// the picture the way the game's artists turned it. Tiles 801..806 from the game folder (NOT RUN without one).
    /// </summary>
    [Fact]
    public void TheGamesRotatedTileFilesAreTheCanonicalOnesTurned()
    {
        var game = WalkGameTests.GameFolder();
        if (string.IsNullOrWhiteSpace(game) || !Directory.Exists(Path.Combine(game, "tiles", "801")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheGamesRotatedTileFilesAreTheCanonicalOnesTurned needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheGamesRotatedTileFilesAreTheCanonicalOnesTurned needs WW_GAME_DIR");
            return;
        }
        var compared = 0;
        for (var directory = 801; directory <= 806; directory++)
        {
            var folder = Path.Combine(game, "tiles", directory.ToString());
            var names = Directory.GetFiles(folder, "*.mip").Select(Path.GetFileNameWithoutExtension).OfType<string>().Where(n => n.Length == 4).ToHashSet();
            foreach (var name in names)
            {
                var (canonical, steps) = TileNames.Canonical(name);
                if (steps == 0 || !names.Contains(canonical))
                {
                    continue;
                }
                var source = Picture(folder, canonical);
                var rotated = Picture(folder, name);
                Assert.True(Drawn(source, steps).SequenceEqual(rotated), $"{directory}/{name} is not {canonical} turned {steps} steps");
                compared++;
            }
        }
        Assert.True(compared > 300, $"only {compared} rotated tile files compared");
    }

    private static byte[] Picture(string folder, string name) =>
        TileTextureReader.Parse(File.ReadAllBytes(Path.Combine(folder, name + ".mip"))).Indices.ToArray();

    // the picture a tile drawn with `steps` shows, as a picture of its own (row 0 along the north side): each pixel centre's tile place mapped through the
    // corners' uv (the map is affine) and sampled from `source`
    private static byte[] Drawn(byte[] source, int steps)
    {
        const int Size = TileTexture.Size;
        var (u00, v00) = TerrainMesh.TextureCorner(0, 0, steps);
        var (u10, v10) = TerrainMesh.TextureCorner(1, 0, steps);
        var (u01, v01) = TerrainMesh.TextureCorner(0, 1, steps);
        var drawn = new byte[Size * Size];
        for (var row = 0; row < Size; row++)
        {
            for (var column = 0; column < Size; column++)
            {
                var x = (column + 0.5f) / Size;
                var z = 1 - ((row + 0.5f) / Size);
                var u = u00 + ((u10 - u00) * x) + ((u01 - u00) * z);
                var v = v00 + ((v10 - v00) * x) + ((v01 - v00) * z);
                drawn[(row * Size) + column] = source[((int)(v * Size) * Size) + (int)(u * Size)];
            }
        }
        return drawn;
    }
}

using WW.TestSupport;
using WW.Content.Terrain;
using WW.Runner.Assets;

namespace WW.Runner.Tests;

/// <summary>
/// The terrain mesh's walls and canopy: one wall a side flag and a diagonal one a flagged half, as RenderTile_ draws them,
/// standing from the ground to the corners' wall heights; the canopy at the walls' tops. All one-sided: a wall faces out of its flagged tile or half, the ground
/// and the canopy face up ("Polish 4"). Spoke 0 from the game folder (NOT RUN without one).
/// </summary>
// new: test of TerrainMesh's walls; replaces nothing in the original
public sealed class TerrainWallsTests
{
    private const int SideFlags = 0xF0, AllHalves = 0x0F;

    /// <summary>Every flagged side and half pair of the map is a wall of the right picture size, as high as the wall heights; flagged halves have a canopy.</summary>
    [Fact]
    public void TheMapsWallFlagsBecomeWalls()
    {
        var game = WalkGameTests.GameFolder();
        if (string.IsNullOrWhiteSpace(game) || !File.Exists(Path.Combine(game, "SPOKE00.TMR")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheMapsWallFlagsBecomeWalls needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheMapsWallFlagsBecomeWalls needs WW_GAME_DIR");
            return;
        }
        var files = new FolderGameFiles(game);
        var map = TerrainMapReader.Parse(files.Read("SPOKE00.TMR"));
        var mesh = new TerrainMesh(map, files, 0);
        int walls = 0, canopies = 0;
        for (var cz = 0; cz * TerrainMesh.ChunkTiles < mesh.Height; cz++)
        {
            for (var cx = 0; cx * TerrainMesh.ChunkTiles < mesh.Width; cx++)
            {
                // the ground's batches come first, one a tile picture the chunk uses; the walls' and the canopy's after them (TerrainMesh.Chunk), opaque as the ground
                var grounds = ChunkTiles(map, cx, cz).Where(t => t.TextureIndex != 0 && map.IsTextureLoaded(t.TextureIndex) && HasGround(t))
                    .Select(t => t.TextureIndex).Distinct().Count();
                foreach (var batch in mesh.Chunk(cx, cz).Take(grounds))
                {
                    Assert.Equal(MeshStyle.OneSided, batch.Style);
                    AssertFacesUp(batch);
                }
                foreach (var batch in mesh.Chunk(cx, cz).Skip(grounds))
                {
                    Assert.Equal(MeshStyle.OneSided, batch.Style);
                    Assert.DoesNotContain(batch.Texture.Rgba.Where((_, i) => i % 4 == 3), alpha => alpha != 255);    // index 0 drawn too (black)
                    var tall = batch.Texture.Height == 512;
                    Assert.Equal(128, batch.Texture.Width);
                    if (tall)
                    {
                        walls += batch.Indices.Length / 6;
                        AssertWallsStand(batch);
                        AssertWallsFaceOut(map, batch);
                    }
                    else
                    {
                        canopies += batch.Indices.Length / 3;
                        AssertFacesUp(batch);
                    }
                }
            }
        }
        var expectedWalls = 0;
        var expectedCanopies = 0;
        foreach (var tile in map.Tiles.Where(t => t.TextureIndex != 0 && map.IsTextureLoaded(t.TextureIndex) && t.WallFlags != 0))
        {
            var halves = tile.WallFlags & AllHalves;
            expectedWalls += int.PopCount(tile.WallFlags & SideFlags);
            if (halves is not 0 and not AllHalves)
            {
                expectedWalls += int.PopCount(halves);
            }
            expectedCanopies += ((halves & 3) != 0 ? 1 : 0) + ((halves & 12) != 0 ? 1 : 0);
        }
        Assert.True(expectedWalls > 1000, $"spoke 0 has {expectedWalls} walls");
        Assert.Equal(expectedWalls, walls);
        Assert.Equal(expectedCanopies, canopies);
    }

    // a tile keeps a ground triangle: not both of its layout's halves are flagged (2 and 8 when its diagonal runs the other way, else 4 and 1)
    private static bool HasGround(TerrainTile tile) => (tile.WallFlags & 10) != 0 ? (tile.WallFlags & 10) != 10 : (tile.WallFlags & 5) != 5;

    // the tiles of a chunk
    private static IEnumerable<TerrainTile> ChunkTiles(TerrainMap map, int cx, int cz)
    {
        for (var y = cz * TerrainMesh.ChunkTiles; y < Math.Min((cz + 1) * TerrainMesh.ChunkTiles, map.Height); y++)
        {
            for (var x = cx * TerrainMesh.ChunkTiles; x < Math.Min((cx + 1) * TerrainMesh.ChunkTiles, map.Width); x++)
            {
                yield return map[x, y];
            }
        }
    }

    // a triangle's normal: the second corner less the first, crossed with the third less the first (the side MeshStyle.OneSided shows)
    private static System.Numerics.Vector3 Normal(MeshBatch batch, int t)
    {
        System.Numerics.Vector3 At(int k)
        {
            var i = batch.Indices[t + k] * MeshBatch.Stride;
            return new(batch.Vertices[i], batch.Vertices[i + 1], batch.Vertices[i + 2]);
        }
        return System.Numerics.Vector3.Cross(At(1) - At(0), At(2) - At(0));
    }

    // the ground and the canopy are seen from above
    private static void AssertFacesUp(MeshBatch batch)
    {
        for (var t = 0; t < batch.Indices.Length; t += 3)
        {
            Assert.True(Normal(batch, t).Y > 0, $"triangle {t / 3} faces down");
        }
    }

    // a wall is seen from outside what it bounds: just behind its middle lies its flagged tile (a side wall) or its flagged half (a diagonal one)
    private static void AssertWallsFaceOut(TerrainMap map, MeshBatch batch)
    {
        const int East = 0x10, North = 0x20, West = 0x40, South = 0x80, NorthEast = 1, NorthWest = 2, SouthWest = 4, SouthEast = 8;
        for (var t = 0; t < batch.Indices.Length; t += 6)
        {
            var n = System.Numerics.Vector3.Normalize(Normal(batch, t));
            var first = batch.Indices[t] * MeshBatch.Stride;
            var second = batch.Indices[t + 1] * MeshBatch.Stride;
            var middle = new System.Numerics.Vector2(batch.Vertices[first] + batch.Vertices[second], batch.Vertices[first + 2] + batch.Vertices[second + 2]) / 2;
            var behind = middle - (new System.Numerics.Vector2(n.X, n.Z) * 8f);
            var (x, z) = ((int)MathF.Floor(behind.X / 1024f), (int)MathF.Floor(behind.Y / 1024f));
            var (fx, fz) = ((behind.X / 1024f) - x, (behind.Y / 1024f) - z);
            var flags = map[x, z].WallFlags;
            var side = Math.Abs(n.X) > 0.99f || Math.Abs(n.Z) > 0.99f;
            var flag = side ? (n.X > 0.5f ? East : n.X < -0.5f ? West : n.Z > 0.5f ? North : South)
                : MathF.Abs(n.X - n.Z) < 0.01f ? (fx + fz > 1 ? NorthEast : SouthWest) : (fz > fx ? NorthWest : SouthEast);
            Assert.True((flags & flag) != 0, $"the wall at {middle} faces into tile ({x}, {z}) without flag {flag:X2} ({flags:X2})");
        }
    }

    // each wall quad: the picture's top row (v 0) at the wall height (4,096 in every shipped tile) above the ground under it (v 1)
    private static void AssertWallsStand(MeshBatch batch)
    {
        var v = batch.Vertices;
        for (var quad = 0; quad < batch.Vertices.Length / MeshBatch.Stride; quad += 4)
        {
            for (var k = 0; k < 2; k++)
            {
                var top = (quad + k) * MeshBatch.Stride;
                var bottom = (quad + 3 - k) * MeshBatch.Stride;
                Assert.Equal((v[top], v[top + 2]), (v[bottom], v[bottom + 2]));
                Assert.Equal(4096f, v[top + 1] - v[bottom + 1]);
                Assert.Equal((0f, 1f), (v[top + 4], v[bottom + 4]));
            }
        }
    }
}

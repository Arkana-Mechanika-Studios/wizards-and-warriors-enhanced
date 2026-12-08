using WW.HostApi;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The building faces the original draws as terrain (texinfo flag 0x20000 on a level face: <c>bsp_3DCard_PolyDraw_</c>, <c>bsp_sort_</c>,
/// <c>TerBSP_DrawBSPPolyAsTerrain_</c>): Valeia's gate front on level 0 (<c>tgatea</c>) lays such faces over the grass at the ground's height. They are not drawn
/// with their own stone picture (the play test's flickering pavement), but with the tiles under them, and where they lie on the ground they match the ground
/// itself: the same picture, the same texture place and the same light at every point, so neither shows through the other. Spoke 0 from the game folder.
/// </summary>
// new: test of BspMesh.TerrainFaces and TerrainMesh.Floor; replaces nothing in the original
public sealed class BuildingFloorTests
{
    // tgatea's place on level 0 (its SceneBspPlacement; the walk's --list-buildings)
    private static readonly SceneVec3 GateOrigin = new(206848f, 0f, 75776f);

    [Fact]
    public void TheGateFrontsFloorIsTheGroundUnderIt()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the gate's floor needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));
        var gate = assets.Building("tgatea")!;
        // its 36 level faces flagged as terrain (the 18 slanted ones are not drawn at all) are kept apart from the drawn faces
        Assert.Equal(36, gate.TerrainFaces.Count);
        var floor = assets.Floor(0, "tgatea", GateOrigin);
        Assert.NotEmpty(floor);
        var terrain = assets.Terrain(0)!;
        var matched = 0;
        foreach (var batch in floor)
        {
            for (var at = 0; at < batch.Vertices.Length; at += MeshBatch.Stride)
            {
                var (x, y, z) = (batch.Vertices[at], batch.Vertices[at + 1], batch.Vertices[at + 2]);
                // a floor corner at a tile's corner on the ground: a vertex of the ground there, of the same picture, has the same texture place (or the same
                // place a whole picture over) and the same light
                if (x % TerrainMesh.TileSize != 0f || z % TerrainMesh.TileSize != 0f)
                {
                    continue;
                }
                var chunk = terrain.Chunk((int)(x / TerrainMesh.TileSize) / TerrainMesh.ChunkTiles, (int)(z / TerrainMesh.TileSize) / TerrainMesh.ChunkTiles);
                var there = chunk.Where(g => ReferenceEquals(g.Texture, batch.Texture))
                    .SelectMany(g => Enumerable.Range(0, g.Vertices.Length / MeshBatch.Stride).Select(k => g.Vertices.AsSpan(k * MeshBatch.Stride, MeshBatch.Stride).ToArray()))
                    .Where(v => v[0] == x && v[2] == z && v[1] == y).ToList();
                if (there.Count == 0)
                {
                    continue;
                }
                matched++;
                Assert.Contains(there, v => MathF.Abs(v[5] - batch.Vertices[at + 5]) < 1e-4f && Frac(v[3] - batch.Vertices[at + 3]) < 1e-4f
                    && Frac(v[4] - batch.Vertices[at + 4]) < 1e-4f);
            }
        }
        Assert.True(matched > 0, "no corner of the gate's floor lies on the ground");
    }

    private static float Frac(float value) => MathF.Abs(value - MathF.Round(value));
}

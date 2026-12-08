using WW.TestSupport;
using WW.Runner.Assets;

namespace WW.Runner.Tests;

/// <summary>
/// The scene assets build plain meshes from the player's files: a model posed at two frames, a terrain chunk with textures, a building lit by its corners.
/// The game folder (a copy, never the install) comes from WW_GAME_DIR or local/rewrite-game-dir.txt; without it the test reports NOT RUN.
/// </summary>
// new: replaces nothing in the original; test of SceneAssets
public sealed class SceneAssetsTests
{
    [Fact]
    public void FilesBecomeTexturedMeshes()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: FilesBecomeTexturedMeshes needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));

        var skeleton = assets.PosedModel("models/monster/SKELETON.MDL", 0);
        Assert.NotEmpty(skeleton);
        Assert.All(skeleton, b => Assert.True(b.Indices.Length % 3 == 0 && b.Vertices.Length % MeshBatch.Stride == 0));
        Assert.True(skeleton.All(b => b.Indices.All(i => i < b.Vertices.Length / MeshBatch.Stride)));

        var terrain = assets.Terrain(0);
        Assert.NotNull(terrain);
        Assert.Contains(Enumerable.Range(0, 8).SelectMany(x => terrain.Chunk(x + 10, 10)), b => b.Texture.Width == 128 && b.Indices.Length > 0);

        var building = assets.Building("tgatea");
        Assert.NotNull(building);
        Assert.True(building.Batches.Count > 50);
        // the software renderer's light: each corner its own, no lightmap (BspVertexLight)
        Assert.All(building.Batches, b => Assert.Null(b.Lightmap));
        Assert.Contains(building.Batches, b => b.Vertices[5] < 1f);

        Assert.Null(assets.Building("no-such-building"));

        // a tree's crown and two bushes are one-corner polygons: sprites, with the corner's U and V as their size
        var birch = assets.PosedSprites("models/prop/tree-birch.mdl", 0);
        Assert.Equal(3, birch.Count);
        var crown = birch.MaxBy(s => s.Y)!;
        Assert.Equal((5332f, 5332f, 5148f), (crown.Width, crown.Height, crown.Y));
        Assert.Equal(307, crown.Texture.Width);
        Assert.Same(birch, assets.PosedSprites("models/prop/tree-birch.mdl", 0));
        Assert.Same(skeleton, assets.PosedModel("models/monster/SKELETON.MDL", 0));
        Assert.Empty(assets.PosedSprites("models/monster/SKELETON.MDL", 0));
    }
}

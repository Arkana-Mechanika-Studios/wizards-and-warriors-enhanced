using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The y-locked sprites: the models of the prop records whose byte +33 has bit 0x04 (the trees, the plants, the sconces,
/// candles and fires) draw their first part's sprites turned about the vertical only (Part_YLockSprite_, Part_DrawSpriteLocY_); a tree's crown, which
/// AddTreeSprite_ draws, and the other parts' sprites face the camera.
/// </summary>
// new: tests of PropModels.YLocks and MeshSprite.YLocked; replace nothing in the original
public sealed class UprightSpriteModelTests
{
    [Fact]
    public void TheTreesPlantsAndSconcesAreYLocked()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheTreesPlantsAndSconcesAreYLocked needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var props = new PropModels(new FolderGameFiles(game));
        Assert.True(props.YLocks("models/prop/tree-birch.mdl"));
        Assert.True(props.YLocks("models/prop/tree-sequoia.mdl"));
        Assert.True(props.YLocks("models/prop/sconce-dungeon.mdl"));
        Assert.False(props.YLocks("models/prop/barrel-1.mdl"));
    }

    [Fact]
    public void TheFirstPartsSpritesStandUprightButNotTheCrown()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheFirstPartsSpritesStandUprightButNotTheCrown needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));

        // the sequoia: its two small sprites and its floating one y-locked
        const string Sequoia = "models/prop/tree-sequoia.mdl";
        Assert.All(assets.PosedSprites(Sequoia, 0, apart: true), s => Assert.True(s.YLocked));
        Assert.True(assets.FloatedSprite(Sequoia, 0)!.YLocked);

        // a tree: its crown faces the camera (AddTreeSprite_ builds it in camera space)
        Assert.False(assets.TreeCrown("models/prop/tree-birch.mdl", 0)!.YLocked);

        // a creature's sprites face the camera
        Assert.All(assets.PosedSprites("models/monster/SKELETON.MDL", 0), s => Assert.False(s.YLocked));
    }
}

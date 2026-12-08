using System.Numerics;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A floating model's sprite as Part_Draw_ and Part_DrawSpriteLocY_ draw it: the models of the prop records whose byte +33 has
/// bit 0x20 (the sequoia's alone in the shipped game) keep their first part's widest sprite apart, and it moves 1024 units towards the eye along the line from the
/// object's own place to the eye.
/// </summary>
// new: tests of FloatSprite, PropModels.Floats and ModelMesh.Floated; replace nothing in the original
public sealed class FloatSpriteTests
{
    [Fact]
    public void TheSpriteMovesTowardsTheEyeAlongTheLineFromTheObjectsPlace()
    {
        // the object at the origin, the eye 3000 across and 4000 ahead: the sprite (5540 up) moves (614.4, 0, 819.2), its height unchanged
        var moved = FloatSprite.Pulled(new Vector3(0, 5540, 2), new Vector3(0, 0, 0), new Vector3(3000, 0, 4000));
        Assert.Equal(614.4f, moved.X, 0.01f);
        Assert.Equal(5540f, moved.Y, 0.01f);
        Assert.Equal(821.2f, moved.Z, 0.01f);
    }

    [Fact]
    public void TheLinesHeightIsNotHalved()
    {
        // the eye straight above the object: the whole 1024 up (a tree's crown would rise 512: TreeCrownTests)
        Assert.Equal(new Vector3(10, 1044, 30), FloatSprite.Pulled(new Vector3(10, 20, 30), new Vector3(0, 0, 0), new Vector3(0, 9000, 0)));

        // the line (0.6, 0.8, 0): 614.4 across, 819.2 up
        var moved = FloatSprite.Pulled(new Vector3(100, 200, 300), new Vector3(0, 0, 0), new Vector3(3000, 4000, 0));
        Assert.Equal(714.4f, moved.X, 0.01f);
        Assert.Equal(1019.2f, moved.Y, 0.01f);
        Assert.Equal(300f, moved.Z, 0.01f);
    }

    [Fact]
    public void AnObjectAtTheEyeLeavesItsSpriteWhereItIs() =>
        Assert.Equal(new Vector3(5, 6, 7), FloatSprite.Pulled(new Vector3(5, 6, 7), new Vector3(1, 2, 3), new Vector3(1, 2, 3)));

    [Fact]
    public void OnlyTheSequoiaFloats()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: OnlyTheSequoiaFloats needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var files = new FolderGameFiles(game);
        var props = new PropModels(files);

        // D6PROP.DAT: record 4 (Sequoia Tree, model 3) alone has bit 0x20 at +33; the trees' models (kind-0 extension) do not float
        var models = Directory.GetFiles(Path.Combine(game, "models", "prop"), "*.mdl").Select(f => "models/prop/" + Path.GetFileName(f)).ToList();
        Assert.Equal(["models/prop/tree-sequoia.mdl"], models.Where(props.Floats).Select(m => m.ToLowerInvariant()));
        Assert.False(props.IsTree("models/prop/tree-sequoia.mdl"));
        Assert.True(props.IsTree("models/prop/tree-birch.mdl"));
        Assert.False(props.Floats("models/prop/tree-birch.mdl"));
    }

    [Fact]
    public void TheSequoiaKeepsItsWidestSpriteApart()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheSequoiaKeepsItsWidestSpriteApart needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));

        // its widest sprite (2249 by 8840, at its vertex 5540 up) floats: left out on asking, the two small ones stay
        const string Sequoia = "models/prop/tree-sequoia.mdl";
        var floated = assets.FloatedSprite(Sequoia, 0);
        Assert.NotNull(floated);
        Assert.Equal((2249f, 8840f, 0f, 5540f, 2f), (floated.Width, floated.Height, floated.X, floated.Y, floated.Z));
        Assert.Equal(3, assets.PosedSprites(Sequoia, 0).Count);
        var apart = assets.PosedSprites(Sequoia, 0, apart: true);
        Assert.Equal(2, apart.Count);
        Assert.DoesNotContain(apart, s => s.Width == 2249f);

        // a tree's model does not float (its widest is its crown), nor does a creature's
        Assert.Null(assets.FloatedSprite("models/prop/tree-birch.mdl", 0));
        Assert.Null(assets.FloatedSprite("models/monster/SKELETON.MDL", 0));
    }
}

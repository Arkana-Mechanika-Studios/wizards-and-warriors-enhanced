using System.Numerics;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A tree's crown as AddTreeSprite_ draws it: the model's widest sprite, kept out of the model's own sprites when the model is
/// read as a tree's, moved 1024 units towards the eye (the line's height halved first), and not drawn when its moved centre is nearer than 512 to the eye (ours: by distance, "Pop 1").
/// </summary>
// new: tests of TreeCrown and ModelMesh.Crown; replace nothing in the original
public sealed class TreeCrownTests
{
    [Fact]
    public void TheCrownMovesTowardsTheEyeByPull()
    {
        var moved = TreeCrown.Pulled(new Vector3(0, 0, 0), new Vector3(3000, 0, 4000));
        Assert.Equal(614.4f, moved.X, 0.01f);
        Assert.Equal(0f, moved.Y, 0.01f);
        Assert.Equal(819.2f, moved.Z, 0.01f);
    }

    [Fact]
    public void TheLinesHeightIsHalvedAndNotMadeWholeAgain()
    {
        // straight up: the unit line's y of 1 becomes 0.5, so the crown rises 512, not 1024
        Assert.Equal(new Vector3(0, 512, 0), TreeCrown.Pulled(new Vector3(0, 0, 0), new Vector3(0, 9000, 0)));

        // the line (0.6, 0.8, 0) becomes (0.6, 0.4, 0): 614.4 across, 409.6 up
        var moved = TreeCrown.Pulled(new Vector3(100, 200, 300), new Vector3(3100, 4200, 300));
        Assert.Equal(714.4f, moved.X, 0.01f);
        Assert.Equal(609.6f, moved.Y, 0.01f);
        Assert.Equal(300f, moved.Z, 0.01f);
    }

    [Fact]
    public void ACrownAtTheEyeStaysWhereItIs() => Assert.Equal(new Vector3(5, 6, 7), TreeCrown.Pulled(new Vector3(5, 6, 7), new Vector3(5, 6, 7)));

    [Fact]
    public void ACrownNearerThan512IsNotDrawn()
    {
        var eye = new Vector3(1000, 2000, 3000);
        Assert.False(TreeCrown.Shown(eye + new Vector3(0, 0, 511.9f), eye));
        Assert.True(TreeCrown.Shown(eye + new Vector3(0, 0, 512f), eye));
        Assert.True(TreeCrown.Shown(eye + new Vector3(0, 0, 40000f), eye));
        Assert.False(TreeCrown.Shown(eye + new Vector3(300, -300, 0), eye));
    }

    [Fact]
    public void ACrownBesideTheEyeIsDrawnWhicheverWayTheViewLooks()
    {
        // 600 to the side: by camera z (the original's test) it would vanish as the view turns towards the side's edge; by distance it stays (Pop 1)
        var eye = new Vector3(0, 0, 0);
        Assert.True(TreeCrown.Shown(new Vector3(600, 0, 0), eye));
        Assert.True(TreeCrown.Shown(new Vector3(0, 600, 0), eye));
    }

    [Fact]
    public void ATreesModelKeepsItsWidestSpriteApart()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: ATreesModelKeepsItsWidestSpriteApart needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));

        // the birch is read as a tree's (its prop's extension of kind 0): the widest sprite (5332 wide, at its vertex 5148 up) is its crown, left out on asking
        const string Birch = "models/prop/tree-birch.mdl";
        var crown = assets.TreeCrown(Birch, 0);
        Assert.NotNull(crown);
        Assert.Equal((5332f, 5332f, 5148f), (crown.Width, crown.Height, crown.Y));
        Assert.Equal(3, assets.PosedSprites(Birch, 0).Count);
        var apart = assets.PosedSprites(Birch, 0, apart: true);
        Assert.Equal(2, apart.Count);
        Assert.DoesNotContain(apart, s => s.Width == 5332f);

        // the sequoia is not: its crown, its widest (2249 by 8840), stands at the model's origin (it floats instead: FloatSpriteTests)
        const string Sequoia = "models/prop/tree-sequoia.mdl";
        var origin = assets.TreeCrown(Sequoia, 0);
        Assert.NotNull(origin);
        Assert.Equal((2249f, 8840f, 0f, 0f, 0f), (origin.Width, origin.Height, origin.X, origin.Y, origin.Z));

        // a model without sprites has no crown
        Assert.Null(assets.TreeCrown("models/monster/SKELETON.MDL", 0));
    }
}

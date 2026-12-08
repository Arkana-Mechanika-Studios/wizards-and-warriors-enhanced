using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A model with an animated texture shows the set's frame its object's phase names; a model without one ignores phases.</summary>
// new: replaces nothing in the original; test of ModelMesh.Pose's texture phases and ModelTextureAnimations
public sealed class AnimatedTexturePoseTests
{
    private const string Sconce = "models/prop/sconce-dungeon.mdl", Fountain = "models/prop/fountain.mdl", Skeleton = "models/monster/SKELETON.MDL";

    [Fact]
    public void ASconceShowsTheFrameItsPhaseNames()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: ASconceShowsTheFrameItsPhaseNames needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));
        var slots = new ModelTextureAnimations(new FolderGameFiles(game)).Of(Sconce);
        Assert.Equal(2, Assert.Single(slots).Slot);       // TORCH-WOOD.ANT on texture slot 2 (_MDLExtend)
        Assert.Equal(14, slots[0].Set.Frames.Count);

        // the flame is a sprite (a one-corner polygon) on the animated slot: its picture is the set's frame, its size the sprite's own
        MeshSprite Flame(ulong phases) => Assert.Single(assets.PosedSprites(Sconce, 0, phases));
        var first = Flame(0);
        var later = Flame(5);
        Assert.Equal((36, 56), (first.Texture.Width, first.Texture.Height));
        Assert.NotEqual(first.Texture.Rgba, later.Texture.Rgba);
        Assert.Equal((first.Width, first.Height), (later.Width, later.Height));
        // the same phase is the same picture, and a phase past the set wraps as the original's step does
        Assert.Same(later.Texture, Flame(5).Texture);
        Assert.Same(Flame(1).Texture, Flame(15).Texture);
        // the body is not animated: its batches are the same pictures at every phase
        Assert.Equal(assets.PosedModel(Sconce, 0, 0, 0, keep: true).Select(m => m.Texture), assets.PosedModel(Sconce, 0, 5, 0, keep: true).Select(m => m.Texture));
    }

    [Fact]
    public void AModelWithoutAnimatedTexturesIgnoresPhases()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: AModelWithoutAnimatedTexturesIgnoresPhases needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));
        Assert.Same(assets.PosedModel(Skeleton, 0, 0, 0, keep: true), assets.PosedModel(Skeleton, 0, 0x7777, 0, keep: true));
        Assert.Empty(new ModelTextureAnimations(new FolderGameFiles(game)).Of(Skeleton));
        Assert.Single(new ModelTextureAnimations(new FolderGameFiles(game)).Of(Fountain));
    }
}

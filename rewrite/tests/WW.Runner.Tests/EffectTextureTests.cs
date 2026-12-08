using WW.Core.Composition;
using WW.Core.SpellAnimation;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The effects' models take the animated sets their loaders add (the eye's blink, the hoop's and collapse's burn), and their pose follows the body's phase.</summary>
// new: replaces nothing in the original; test of EffectModels' TextureFrames and ModelTextureAnimations.EffectSets
public sealed class EffectTextureTests
{
    [Fact]
    public void TheEyeAndTheHoopHaveTheirLoadersSets()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheEyeAndTheHoopHaveTheirLoadersSets needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var files = new FolderGameFiles(game);
        var frames = EffectModels.Frames(files);
        Assert.True(Assert.Single(frames[EffectModelKind.Eye].TextureFrames) > 1);
        Assert.True(Assert.Single(frames[EffectModelKind.BurnHoop].TextureFrames) > 1);
        Assert.Empty(frames[EffectModelKind.Disc].TextureFrames);

        // the eye's slot 0 shows the set's frame at the phase: another phase, another picture
        var assets = new SceneAssets(files);
        var eye = EffectModels.Files[EffectModelKind.Eye];
        Assert.Single(new ModelTextureAnimations(files).Of(eye));
        Assert.NotEqual(assets.PosedModel(eye, 0, 0, 0, keep: true).Select(b => b.Texture), assets.PosedModel(eye, 0, 1, 0, keep: true).Select(b => b.Texture));
    }
}

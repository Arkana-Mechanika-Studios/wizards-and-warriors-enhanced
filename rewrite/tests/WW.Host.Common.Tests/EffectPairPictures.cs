using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Host.Common.Tests;

/// <summary>
/// Our half of the effects' picture pairs: the party where the original's capture run puts it (beside the village's Giant Tree
/// Spider, facing it), the steered member starts an effect at the spider as <c>StartSpellEFX_</c> does, and the software renderer draws the world at the effect's ages.
/// Runs only when <c>WW_EFFECT_PAIRS_OUT</c> names a folder for the pictures; the original's captures come from <c>run_port.py</c> with the test step <c>efx</c>.
/// </summary>
// new: a picture tool for the comparison, no original counterpart
public sealed class EffectPairPictures
{
    // the original's capture runs use the oracle build's 45 ms frame step (run_port.py --oracle)
    private const uint FrameMs = 45;
    private const int Spider = 62, Width = 640, Height = 480, Frames = 100, Every = 2;

    // the fireball record, the fire storm, the breath, the fireball's explosion, the spark ball (its burst on landing)
    private static readonly int[] Kinds = [0, 61, 25, 38, 13];

    /// <summary>Writes <c>k{kind}_{frame}.png</c> for every second frame of each effect's first 4.5 seconds (<c>WW_EFFECT_PAIRS_KINDS</c>, comma-separated, picks the kinds).</summary>
    [Fact]
    public void DrawsTheEffectsBesideTheSpider()
    {
        var output = Environment.GetEnvironmentVariable("WW_EFFECT_PAIRS_OUT");
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(game))
        {
            return;
        }
        var save = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        Directory.CreateDirectory(output);
        var files = new FolderGameFiles(game);
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), files);
        var target = new Framebuffer(Width, Height);
        var chosen = Environment.GetEnvironmentVariable("WW_EFFECT_PAIRS_KINDS");
        var kinds = string.IsNullOrEmpty(chosen) ? Kinds : chosen.Split(',').Select(int.Parse).ToArray();
        foreach (var kind in kinds)
        {
            var walk = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38300f, 512f]));
            var renderer = new SceneRenderer(new SceneAssets(files), walk.Scene.ModelNames, walk.Scene.BspNames);
            uint n = 0;
            for (var i = 0; i < 10; i++)
            {
                walk.Frame(new FrameInput(n++, FrameMs, 0, 0, 0, -1));
            }
            walk.World.Effects.Making.Start(start.Game.Steered, Spider, kind);
            for (var f = 0; f <= Frames; f++)
            {
                var scene = walk.Frame(new FrameInput(n++, FrameMs, 0, 0, 0, -1)).Scene;
                if (f % Every == 0)
                {
                    renderer.Render(scene, target);
                    File.WriteAllBytes(Path.Combine(output, $"k{kind}_{f:D3}.png"), PngWriter.Encode(Width, Height, target.Rgba));
                }
            }
        }
    }
}

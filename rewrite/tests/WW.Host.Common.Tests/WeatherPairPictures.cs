using WW.Core.Atmosphere;
using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Host.Common.Tests;

/// <summary>
/// Our half of the weather's picture pairs: the party where the original's capture run puts it (beside the village's Giant Tree
/// Spider), a storm of strength 80 started as the capture run's test setup starts it (<c>D6PLAT_TEST_WEATHER=1,80</c>: StartStorm_, then the strength), or the
/// event's snow (kind 2), and the software renderer draws the world. Runs only when <c>WW_WEATHER_PAIRS_OUT</c> names a folder for the pictures.
/// </summary>
// new: a picture tool for the comparison, no original counterpart
public sealed class WeatherPairPictures
{
    private const uint FrameMs = 33;
    private const int Width = 640, Height = 480, Frames = 60, Every = 20, Strength = 80;

    /// <summary>Writes <c>rain_{frame}.png</c> and <c>snow_{frame}.png</c>.</summary>
    [Fact]
    public void DrawsTheRainAndTheSnowBesideTheSpider()
    {
        var output = Environment.GetEnvironmentVariable("WW_WEATHER_PAIRS_OUT");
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
        foreach (var (name, kind) in new[] { ("rain", Weather.Storm), ("snow", Weather.ForcedSnow) })
        {
            var walk = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38300f, 512f]));
            var renderer = new SceneRenderer(new SceneAssets(files), walk.Scene.ModelNames, walk.Scene.BspNames);
            uint n = 0;
            walk.Frame(new FrameInput(n++, FrameMs, 0, 0, 0, -1));
            // StartStorm_'s fields (atmos.c), then the strength as the capture run sets it
            var w = walk.World.Weather;
            (w.Kind, w.StormPhase, w.StormTime, w.StormMax, w.StormValue) = (kind, 1, 0, Strength, Strength);
            (w.StormDuration, w.WindSpeed, w.DropSpeed, w.DropLength) = (14400 * Strength / 100, 1f, 44, 64);
            for (var f = 1; f <= Frames; f++)
            {
                var scene = walk.Frame(new FrameInput(n++, FrameMs, 0, 0, 0, -1)).Scene;
                if (f % Every == 0)
                {
                    renderer.Render(scene, target);
                    File.WriteAllBytes(Path.Combine(output, $"{name}_{f:D2}.png"), PngWriter.Encode(Width, Height, target.Rgba));
                }
            }
        }
    }
}

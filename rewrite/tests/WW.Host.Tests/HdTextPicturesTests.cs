using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// HD interface text through both canvases: the race screen of character creation drawn by <c>--menu-pictures</c> with
/// the software canvas and with <c>--gpu-pictures</c>, in HD and in the original's lettering. The two canvases draw the same glyph atlas's quads at the same
/// window pixels: where HD's letters differ from the original's, they differ in both pictures (the masks agree), and there the two pictures agree within the
/// drivers' rounding. NOT RUN without the game folder or a GPU device.
/// </summary>
// new: no original counterpart; the HD text's canvases (TextRun drawn by ICanvas.Text)
public sealed class HdTextPicturesTests
{
    private const int Width = 1280, Height = 720;
    private const string Picture = "creation-race-human.png";

    /// <summary>The GPU canvas and the software canvas draw the same HD letters.</summary>
    [Fact]
    public void TheGpuAndTheSoftwareCanvasDrawTheSameHdLetters()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheGpuAndTheSoftwareCanvasDrawTheSameHdLetters needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheGpuAndTheSoftwareCanvasDrawTheSameHdLetters needs WW_GAME_DIR");
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-hdtext").FullName;
        try
        {
            var pictures = new Dictionary<string, byte[]>();
            foreach (var canvas in new[] { "software", "gpu" })
            {
                foreach (var text in new[] { "hd", "original" })
                {
                    var dir = Path.Combine(folder, canvas, text);
                    string[] gpu = canvas == "gpu" ? ["--gpu-pictures"] : [];
                    var output = HostProcess.Output("WW.Host.Sdl.dll", false, ["--menu-pictures", dir, .. gpu, "--tour", "creation", "--size", $"{Width}x{Height}",
                        "--text", text, "--game", game, "--no-sound"]);
                    if (output.Contains("no GPU device", StringComparison.Ordinal))
                    {
                        Console.WriteLine("NOT RUN: no GPU device or no shaders for it here");
                        return;
                    }
                    var (w, h, rgb) = HostPng.Read(Path.Combine(dir, Picture));
                    Assert.Equal((Width, Height), (w, h));
                    pictures[$"{canvas} {text}"] = rgb;
                }
            }
            var software = Letters(pictures["software hd"], pictures["software original"]);
            var gpuLetters = Letters(pictures["gpu hd"], pictures["gpu original"]);
            var both = software.Zip(gpuLetters).Count(p => p.First && p.Second);
            var either = software.Zip(gpuLetters).Count(p => p.First || p.Second);
            Assert.True(both > 2000, $"too few HD letter pixels ({both}): HD not drawn");
            Assert.True(both >= either * 0.95, $"the canvases' HD letters differ: {both} pixels in both of {either} in either");
            Assert.True(MeanDifference(pictures["software hd"], pictures["gpu hd"], software) < 4,
                "the canvases' HD letters differ in colour (mean difference over 4)");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // the pixels where HD's picture differs from the original's (a channel by more than 48): its letters and the original's
    private static bool[] Letters(byte[] hd, byte[] original)
    {
        var mask = new bool[Width * Height];
        for (var i = 0; i < mask.Length; i++)
        {
            mask[i] = Enumerable.Range(0, 3).Any(c => Math.Abs(hd[(i * 3) + c] - original[(i * 3) + c]) > 48);
        }
        return mask;
    }

    // the mean difference of two pictures' channels at the masked pixels
    private static double MeanDifference(byte[] a, byte[] b, bool[] mask)
    {
        long sum = 0, count = 0;
        for (var i = 0; i < mask.Length; i++)
        {
            if (!mask[i])
            {
                continue;
            }
            for (var c = 0; c < 3; c++)
            {
                sum += Math.Abs(a[(i * 3) + c] - b[(i * 3) + c]);
                count++;
            }
        }
        return count == 0 ? 0 : (double)sum / count;
    }
}

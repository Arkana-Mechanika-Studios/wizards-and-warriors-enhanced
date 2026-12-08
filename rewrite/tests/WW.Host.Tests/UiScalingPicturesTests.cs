using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The interface's scalings through the GPU renderer: the front menu drawn by <c>--menu-pictures
/// --gpu-pictures</c> in each scaling on both drivers. Every pipeline (the sharp-bilinear and FSR shaders among them) is made when the device starts, so
/// a run on a driver loads them all there. Each picture is the window's size and shows the menu; sharp, smooth and FSR fill the same area (their side
/// bands, the menu's own blurred enlargement, are alike), each differs from the others inside it. NOT RUN without the game folder or a GPU device.
/// </summary>
// new: no original counterpart; the host's own interface scaling
public sealed class UiScalingPicturesTests
{
    private const int Width = 960, Height = 540;           // the 4:3 screen 720 wide in the middle (2.25 x 480 / 2: 1.125 a screen pixel), bands of 120
    private const int Band = 120;

    /// <summary>The front menu in each scaling, on Vulkan (or the default driver) and on Direct3D 12.</summary>
    [Fact]
    public void EachScalingDrawsTheMenuOnBothDrivers()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: EachScalingDrawsTheMenuOnBothDrivers needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: EachScalingDrawsTheMenuOnBothDrivers needs WW_GAME_DIR");
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-uiscaling").FullName;
        try
        {
            foreach (var driver in new[] { "vulkan", "direct3d12" })
            {
                var pictures = new Dictionary<string, byte[]>();
                foreach (var scaling in new[] { "sharp", "smooth", "integer", "fsr" })
                {
                    var dir = Path.Combine(folder, driver, scaling);
                    var output = HostProcess.Output("WW.Host.Sdl.dll", false, "--menu-pictures", dir, "--gpu-pictures", "--tour", "front", "--size", $"{Width}x{Height}",
                        "--ui-scale", scaling, "--gpu-driver", driver, "--game", game, "--no-sound");
                    if (output.Contains("no GPU device", StringComparison.Ordinal))
                    {
                        Console.WriteLine($"NOT RUN: no {driver} device or no shaders for it here");
                        pictures.Clear();
                        break;
                    }
                    var (w, h, rgb) = HostPng.Read(Path.Combine(dir, "front-menu.png"));
                    Assert.Equal((Width, Height), (w, h));
                    Assert.True(rgb.Distinct().Count() > 100, $"{driver} {scaling}: the menu is not drawn");
                    pictures[scaling] = rgb;
                }
                if (pictures.Count == 0)
                {
                    continue;
                }
                string[] filling = ["sharp", "smooth", "fsr"];
                foreach (var a in filling)
                {
                    // the side bands: the menu's own enlargement, blurred, the same whatever the scaling (within the drivers' rounding)
                    Assert.True(MeanDifference(pictures[a], pictures["smooth"], 0, Band) < 1.0, $"{driver} {a}: the side band differs from smooth's");
                    foreach (var b in filling.Where(b => string.CompareOrdinal(a, b) < 0))
                    {
                        Assert.True(MeanDifference(pictures[a], pictures[b], Band, Width - Band) > 0.2, $"{driver}: {a} and {b} draw the menu alike");
                    }
                }
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // the mean difference of two pictures' channels in the columns [from, to)
    private static double MeanDifference(byte[] a, byte[] b, int from, int to)
    {
        long sum = 0, count = 0;
        for (var y = 0; y < Height; y++)
        {
            for (var x = from; x < to; x++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var i = (((y * Width) + x) * 3) + c;
                    sum += Math.Abs(a[i] - b[i]);
                    count++;
                }
            }
        }
        return (double)sum / count;
    }
}

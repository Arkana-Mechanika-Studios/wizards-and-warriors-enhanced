using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The GPU renderer on both of this machine's drivers: the host, built with DXIL and SPIR-V shaders, draws the same frame of the walk
/// on Vulkan and on Direct3D 12 (<c>--gpu-driver</c>), and the pictures agree but for the drivers' texture filtering: almost every pixel within a few levels. NOT RUN
/// where a driver is missing or the host was built without SPIR-V (no DirectXShaderCompiler release in tools\dxc).
/// </summary>
// new: no original counterpart; the renderer's two drivers
public sealed class VulkanTests
{
    private const int Width = 480, Height = 270;

    /// <summary>The village from the save's place, frame 5, on both drivers.</summary>
    [Fact]
    public void BothDriversDrawTheSameFrame()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: BothDriversDrawTheSameFrame needs WW_GAME_DIR and the fixture save");
            Console.WriteLine("NOT RUN: BothDriversDrawTheSameFrame needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-vulkan").FullName;
        try
        {
            var pictures = new Dictionary<string, byte[]>();
            foreach (var driver in new[] { "vulkan", "direct3d12" })
            {
                var path = Path.Combine(folder, driver + ".png");
                var output = HostProcess.Output("WW.Host.Sdl.dll", false, "--walk", "--save", save, "--game", game, "--idle", "--size", $"{Width}x{Height}", "--gpu-driver", driver,
                    "--png", "5", path);
                if (!output.Contains($"drawing with the GPU ({driver}", StringComparison.Ordinal))
                {
                    Console.WriteLine($"NOT RUN: no {driver} device or no shaders for it here: {output.Split('\n')[0]}");
                    return;
                }
                pictures[driver] = HostPng.Read(path).Rgb;
            }
            var (vulkan, direct3d) = (pictures["vulkan"], pictures["direct3d12"]);
            Assert.Equal(direct3d.Length, vulkan.Length);
            var far = 0;
            var sum = 0L;
            for (var i = 0; i < vulkan.Length; i++)
            {
                var d = Math.Abs(vulkan[i] - direct3d[i]);
                sum += d;
                far += d > 8 ? 1 : 0;
            }
            Console.WriteLine($"vulkan against direct3d12: mean difference {(double)sum / vulkan.Length:F3} levels, {far} of {vulkan.Length} channels past 8");
            Assert.True((double)sum / vulkan.Length < 1.0, "the drivers' pictures differ on average by a level or more");
            Assert.True(far < vulkan.Length / 100, "more than 1 % of the channels differ by more than 8 levels");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

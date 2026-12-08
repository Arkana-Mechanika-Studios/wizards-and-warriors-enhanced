using WW.TestSupport;
namespace WW.Host.Tests;

/// <summary>The visible walk must give the same combined hash on the headless host and on the SDL3 host (dummy video) for the same scripted input: the host adds nothing to the game.</summary>
// new: replaces nothing in the original; the cross-host check of the visible walk
public sealed class WalkOnBothHostsTests
{
    private const string Frames = "3000";

    [Trait("Speed", "Slow")]
    [Fact]
    public void HeadlessAndSdlHostsGiveTheSameWalk()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            var message = "NOT RUN: HeadlessAndSdlHostsGiveTheSameWalk needs WW_GAME_DIR and the fixture save";
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail(message);
            }
            Console.WriteLine(message);
            return;
        }
        var headless = HostProcess.Run("WW.Host.Headless.dll", false, "--walk", "--save", save, "--game", game, "--frames", Frames);
        var sdl = HostProcess.Run("WW.Host.Sdl.dll", true, "--walk", "--save", save, "--game", game, "--script", "--frames", Frames, "--draw-every", "50");
        Assert.Equal(headless.Split("combined hash ")[1].Trim(), sdl.Split("combined hash ")[1].Trim());
    }
}

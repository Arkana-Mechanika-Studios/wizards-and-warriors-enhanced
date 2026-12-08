using WW.TestSupport;
namespace WW.Host.Tests;

/// <summary>
/// The debug camera draws and does nothing else: the same scripted fight drawn from the party's view and from the camera behind and above
/// gives the same per-frame hash, on the GPU where there is one (else the software renderer, which draws the party's view only).
/// </summary>
// new: no original counterpart; the debug camera's promise to the rules
public sealed class DebugCameraTests
{
    private const string NextToTheSpider = "91970,2200,36300,512";

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheDebugCameraLeavesTheGameAlone()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            var message = "NOT RUN: TheDebugCameraLeavesTheGameAlone needs WW_GAME_DIR and the fixture save";
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail(message);
            }
            Console.WriteLine(message);
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-debug-camera").FullName;
        try
        {
            string[] Walk(params string[] more) => ["--walk", "--save", save, "--game", game, "--idle", "--place", NextToTheSpider, "--effect", "46@20:1013", "--size", "320x240", .. more];
            var party = HostProcess.Run("WW.Host.Sdl.dll", true, Walk("--png", "40", Path.Combine(folder, "party.png"), "--png", "80", Path.Combine(folder, "party2.png")));
            var behind = HostProcess.Run("WW.Host.Sdl.dll", true, Walk("--camera", "behind", "--png", "40", Path.Combine(folder, "behind.png"), "--png", "80", Path.Combine(folder, "behind2.png")));
            var overhead = HostProcess.Run("WW.Host.Sdl.dll", true, Walk("--camera", "overhead", "--png", "40", Path.Combine(folder, "overhead.png"), "--png", "80", Path.Combine(folder, "overhead2.png")));
            Assert.Contains("combined hash", party);
            Assert.Equal(party, behind);
            Assert.Equal(party, overhead);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

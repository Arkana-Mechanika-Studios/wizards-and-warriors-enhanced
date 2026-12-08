using WW.TestSupport;
using System.Globalization;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Tests;

/// <summary>
/// The headless proof of the scripted spider fight: two scripted walks next to the Giant Tree Spider (creature 62) give the same per-frame hashes on the headless and the SDL3 host
/// (dummy video), with the party standing still: in one the spider attacks and member 0 is hurt; in the other the fight key and a click on the spider every 30 frames
/// let the party kill it. The rules themselves are the Runner's tests (WalkFightTests); this is the hosts adding nothing.
/// </summary>
// new: replaces nothing in the original; the cross-host check of the spider fight
public sealed class SpiderFightHostHashTests
{
    private const int Spider = 62;
    private const uint CreatureTag = 0x20000000;
    private const string NextToTheSpider = "91970,2200,36300,512";
    // 12,000 frames (was 6,000): the NPCs' stock rolls at the start (LoadNPC_) draw from the game's random first; the spider dies at frame 9,095
    private const int KillFrames = 12000, ClickEvery = 30;

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheFightIsTheSameOnBothHosts()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            var message = "NOT RUN: TheFightIsTheSameOnBothHosts needs WW_GAME_DIR and the fixture save";
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail(message);
            }
            Console.WriteLine(message);
            return;
        }
        var probe = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game)));
        var pick = Enumerable.Range(0, 5000).First(p => probe.Scene.TagOf(p) == (CreatureTag | Spider));

        string[] Walk(string frames) => ["--walk", "--save", save, "--game", game, "--frames", frames, "--place", NextToTheSpider, "--idle"];
        static string Hash(string output) => output.Split("combined hash ")[^1].Trim();

        // the spider attacks: member 0's hit points fall below the test party's 9,999
        var bitten = HostProcess.Output("WW.Host.Headless.dll", false, Walk("900"));
        Assert.DoesNotContain("0:9999,", bitten.Split("members' hit points ")[1]);
        Assert.Equal(Hash(bitten), Hash(HostProcess.Run("WW.Host.Sdl.dll", true, [.. Walk("900"), "--script", "--draw-every", "100"])));

        // the party kills it: clicks on its pick (the save has every member in the fight mode already, as the original restores it;
        // the fight key would take the steered member out of it)
        var clicks = string.Join(",", Enumerable.Range(1, KillFrames / ClickEvery - 1).Select(k => string.Create(CultureInfo.InvariantCulture, $"{k * ClickEvery}:{pick}")));
        string[] kill = [.. Walk(KillFrames.ToString(CultureInfo.InvariantCulture)), "--use", clicks];
        var killed = HostProcess.Output("WW.Host.Headless.dll", false, kill);
        Assert.Contains($"creatures fallen {Spider}", killed);
        Assert.Equal(Hash(killed), Hash(HostProcess.Run("WW.Host.Sdl.dll", true, [.. kill, "--script", "--draw-every", "100"])));
    }
}

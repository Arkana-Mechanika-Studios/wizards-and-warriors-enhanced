using WW.TestSupport;
using System.Globalization;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Tests;

/// <summary>
/// The headless proof of the area walks: three scripted walks give the same per-frame hashes on the headless and the SDL3 host (dummy video): one set down in BSP 4's
/// GOTOBSP area (the party is moved into BSP 5), one in the crypt's bound area (the double door opens; the scene lists it moved), one next to the lever of switch 1 that
/// clicks it by a scripted pick (the switch turns on). The rules themselves are the Runner's tests (WalkEventsTests); this is the hosts adding nothing.
/// </summary>
// new: replaces nothing in the original; the cross-host check of the area walks
public sealed class AreaWalksHostHashTests
{
    private const string Frames = "400";
    private const int GotoX = 249400, GotoY = -4400, GotoZ = 266858;     // inside bound area 19 (BSP 4), as WalkEventsTests.AGotoBspMovesThePartyIntoTheOtherBsp
    private const int GotoShift = -17408;                                  // BSP 5's origin minus BSP 4's

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWindowFourWalksAreTheSameOnBothHosts()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            var message = "NOT RUN: TheWindowFourWalksAreTheSameOnBothHosts needs WW_GAME_DIR and the fixture save";
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail(message);
            }
            Console.WriteLine(message);
            return;
        }
        // the lever: switch 1's object, its place and its pick in the scene
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game));
        var probe = new WalkGame(start);
        var w = probe.World.Events!.World;
        var tag = (uint)w.Ids.Tag(w.Switches[1].ObjectId);
        var lever = probe.World.World.TerrainObjects[(int)(tag & 0xFFFF)].Position;
        var leverPlace = string.Create(CultureInfo.InvariantCulture, $"{lever.X + 300f},{lever.Y + 64f},{lever.Z},0");
        var pick = Enumerable.Range(0, 5000).First(p => probe.Scene.TagOf(p) == tag);
        var crypt = start.Level.Areas[0].Offset;
        var cryptPlace = string.Create(CultureInfo.InvariantCulture, $"{crypt.X - 48640f},{crypt.Y + 2048f},{crypt.Z - 47616f},0");

        string[] Walk(string place, string frames = Frames) => ["--walk", "--save", save, "--game", game, "--frames", frames, "--place", place];
        static string Hash(string output) => output.Split("combined hash ")[^1].Trim();
        var gotoPlace = $"{GotoX},{GotoY},{GotoZ},0";

        // GOTOBSP fires in the first frames, before the script walks on (from frame 30): at frame 25 the party stands in BSP 5
        var gotoEarly = HostProcess.Output("WW.Host.Headless.dll", false, Walk(gotoPlace, "25"));
        // "the party stands at X, Y, Z" in the host's culture: the numbers are separated by ", "
        var leaderX = float.Parse(gotoEarly.Split("the party stands at ")[1].Split(", ")[0].Replace(',', '.'), CultureInfo.InvariantCulture);
        Assert.InRange(leaderX, GotoX + GotoShift - 1100, GotoX + GotoShift + 1100);
        Assert.Equal(Hash(HostProcess.Run("WW.Host.Headless.dll", false, Walk(gotoPlace))), Hash(HostProcess.Run("WW.Host.Sdl.dll", true, [.. Walk(gotoPlace), "--script", "--draw-every", "100"])));

        var doorHeadless = HostProcess.Run("WW.Host.Headless.dll", false, Walk(cryptPlace));
        var doorSdl = HostProcess.Run("WW.Host.Sdl.dll", true, [.. Walk(cryptPlace), "--script", "--draw-every", "100"]);
        Assert.Equal(Hash(doorHeadless), Hash(doorSdl));

        var use = $"10:{pick}";
        var leverHeadless = HostProcess.Output("WW.Host.Headless.dll", false, [.. Walk(leverPlace), "--use", use]);
        var leverSdl = HostProcess.Run("WW.Host.Sdl.dll", true, [.. Walk(leverPlace), "--script", "--draw-every", "100", "--use", use]);
        Assert.Equal(Hash(leverHeadless), Hash(leverSdl));
        // the lever's pull (trigger 8's LOADSEGMENT 1, 1, 21, 1) takes the party down into the crypt, which save100-game00 has no segment of: built from its own
        // files, its lever (switch 21) set on as the party arrives
        Assert.Contains("switches on: 21", leverHeadless);
        var noClick = HostProcess.Output("WW.Host.Headless.dll", false, Walk(leverPlace));
        Assert.DoesNotContain("switches on: 1", noClick);
        Assert.NotEqual(Hash(noClick), Hash(leverHeadless));
    }
}

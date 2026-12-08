using WW.Host.Sdl;
using WW.Runner.Menus;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The settings on every screen and the interface look key, in the SDL host driven by scripts: the settings key and
/// Escape open the settings over each screen kind and closing them leaves the screen as it was (its hash) with no frame of the walk changed; the original's
/// own Escape (the intro, the guide's scene) still does what it did; the look key switches the file's look and back.
/// </summary>
// new: replaces nothing in the original; the host's settings on every screen
public sealed class SettingsEverywhereTests
{
    private const string Frames = "400";

    private static string Temp(string name) => Directory.CreateTempSubdirectory($"ww-settings-{name}-").FullName;

    /// <summary>
    /// A walk with the settings opened and closed by their key (a row stepped, not applied), the look switched twice by its key, and the in-game list opened by
    /// Escape: the combined hash is the headless host's, and the file's look is back to Enhanced with the player's own scaling.
    /// </summary>
    [Fact]
    public void TheSettingsAndLookKeysChangeNoFrameOfTheWalk()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the settings' walk test needs WW_GAME_DIR and the fixture save");
            return;
        }
        var settings = Path.Combine(Temp("walk"), "settings.json");
        SettingsFile.Write(settings, new GameSettings { Display = new DisplaySettings { Renderer = "cpu", Width = 640, Height = 480, UiScaling = "smooth" } });
        var headless = HostProcess.Run("WW.Host.Headless.dll", false, "--walk", "--save", save, "--game", game, "--frames", Frames);
        var sdl = HostProcess.Output("WW.Host.Sdl.dll", true, "--walk", "--save", save, "--game", game, "--script", "--frames", Frames, "--draw-every", "50",
            "--settings", settings, "--menu-keys", "100:settings,down,right,back;150:look;200:settings,look,back;250:escape,back;300:look,settings,back;350:look");
        Assert.Equal(headless.Split("combined hash ")[1].Trim(), sdl.Split('\n')[^1].Split("combined hash ")[1].Trim());
        Assert.Contains("settings: open over world at turn", sdl);
        Assert.Contains("menu: the walk resumes at frame 100", sdl);
        Assert.Contains("menu: the walk resumes at frame 200", sdl);
        Assert.Contains("menu: the in-game menu opens before frame 250", sdl);
        Assert.Contains("Interface look: Original", sdl);
        // four switches (150, 200, 300, 350): Original, Enhanced, Original, Enhanced; the player's smooth scaling back
        var written = SettingsFile.Read(settings);
        Assert.Equal(("enhanced", "smooth"), (written.Display.InterfaceLook, written.Display.UiScaling));
    }

    /// <summary>
    /// The original's front end and a new game played by the playthrough (one member), the settings key and Escape scripted at host turns that fall on each
    /// screen kind: the intro (Escape leaves it, as the original's), the main menu, creation, the inn or creation, the hub under the guide's scene (whose own Escape ends
    /// it), a building and the world. Each time the screen after the settings has the hash it had before them, and the game goes on to the world.
    /// </summary>
    // host turns that fall on each screen in this run. A scripted run is the same on every run (each turn of the screens is one design frame of 45 ms and the
    // clock's seed is fixed: MenuHost.ScriptedClock), so the turns are exact: the intro's 3 (the settings) and 7 (Escape leaves it after 6 frames), the
    // main menu's 12 and 16 (before its fade at 20), creation's 100 and 200, the guide's scene over the hub at 280 (the settings) and 290 (Escape, his), the
    // armory at 400 and 560 (Escape: the settings), the world at 1300 (the settings), 1350 (Escape: the in-game list), 1400 and 1410 (the look key, there
    // and back). A change to the screens' pace or the playthrough moves them
    private const string Script = "t3:settings,down,back;t7:escape;t12:settings,back;t16:settings,back;t100:settings,back;t200:escape,back;t280:settings,back;"
        + "t290:escape;t400:escape,back;t560:escape,back;t1300:settings,back;t1350:escape,back;t1400:look;t1410:look";

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSettingsOpenOverEachScreenAndLeaveItAsItWas()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the settings' front end test needs WW_GAME_DIR");
            return;
        }
        var folder = Temp("screens");
        var output = HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves",
            Path.Combine(folder, "saves"), "--renderer", "cpu", "--size", "640x480", "--no-sound", "--playthrough", "--playthrough-members", "1", "--frames",
            "1600", "--menu-keys", Script);
        string[] screens = ["movie: intro", "front end: Front", "new game: Creation", "new game: TownHub", "new game: Building", "world"];
        foreach (var screen in screens)
        {
            Assert.Contains($"settings: open over {screen} at turn", output);
        }
        Assert.Contains("intro: 6 of 3899 frames shown (left)", output);                     // the intro's Escape (a script leaves it after 10)
        // the settings' lines in the failure, so that it names the screen left changed
        var settings = string.Join('\n', output.Split('\n').Where(l => l.StartsWith("settings: ")));
        Assert.False(settings.Contains("changed"), settings);
        Assert.Equal(output.Split("settings: open over").Length, output.Split("settings: closed").Length);
        Assert.DoesNotContain("at turn 290", output);                                       // the guide's scene took that Escape
        Assert.Contains("the guide: the guide's scene played to its end", output);
        Assert.Contains("the gate: through gate 0", output);
        Assert.Contains("menu: the in-game menu opens before frame", output);
        Assert.Contains("Interface look: Original", output);
        Assert.Contains("Interface look: Enhanced", output);
    }
}

using WW.TestSupport;
using WW.Host.Sdl;
using WW.Runner.Menus;

namespace WW.Host.Tests;

/// <summary>
/// The SDL host's menus: the settings file's round trip and validation, the flags over it, a walk whose in-game menu is
/// opened and closed by a script keeping the headless host's hash (the menus are the host's, no frame of the game), and the menus drawn to pictures.
/// </summary>
// new: replaces nothing in the original; the menus are our own
public sealed class MenusHostTests
{
    private const string Frames = "400";

    // the tests' own folder in the project's scratch (WW_ROOT, as the other tools; a settings file written by a test stays inside the project), else the temp folder
    private static string Scratch(string name)
    {
        if (Environment.GetEnvironmentVariable("WW_ROOT") is { Length: > 0 } root && Directory.Exists(Path.Combine(root, "scratch", "rewrite")))
        {
            var folder = Path.Combine(root, "scratch", "rewrite", "menus", "tests", name);
            Directory.CreateDirectory(folder);
            return folder;
        }
        return Directory.CreateTempSubdirectory("ww-menus-").FullName;
    }

    private static GameSettings Changed() => new()
    {
        Display = new DisplaySettings { Width = 1600, Height = 900, Fullscreen = true, Vsync = false, Msaa = 8, GpuDriver = "vulkan", Renderer = "cpu", Gamma = 1.5f },
        Camera = new CameraSettings { StartView = "overhead", DebugViews = false, TacticalPick = false },
        Mouse = new MouseSettings { LookButton = 2, DeadZone = 4, SidewaysSteps = true, UpDownWalks = true, Sensitivity = 2.5f, InvertUpDown = true },
        Keys = new KeySettings().Bound("Jump", "J"),
        Gameplay = new GameplaySettings { Encounters = 2, Difficulty = 0, SafeMode = 3, MoveArrows = true, HelpCursors = false, FightSpeed = 7, ViewDistance = 100 },
        Sound = new SoundSettings { Volumes = [10, 20, 30, 40, 50] },
        Paths = new PathSettings { GameFolder = "game", SaveFolder = "saves", NewGameSave = "start.sav" },
    };

    [Fact]
    public void TheSettingsFileGivesBackWhatWasWritten()
    {
        var path = Path.Combine(Scratch("roundtrip"), "settings.json");
        var settings = Changed();
        SettingsFile.Write(path, settings);
        var read = SettingsFile.Read(path);
        Assert.Equal(SettingsFile.ToJson(settings), SettingsFile.ToJson(read));
        Assert.Equal(["J"], read.Keys.KeysOf("Jump"));
        Assert.Equal(["Keypad 8", "Up"], read.Keys.KeysOf("Forward"));
        Assert.Equal(1.5f, read.Display.Gamma);
        // a missing file is the defaults; a file of another version (an unknown field, a bad value) is read with defaults in its place
        Assert.Equal(SettingsFile.ToJson(new GameSettings()), SettingsFile.ToJson(SettingsFile.Read(Path.Combine(Scratch("roundtrip"), "missing.json"))));
        var older = SettingsFile.FromJson("""{ "display": { "msaa": 3, "future": 1 }, "gameplay": { "encounters": 0 }, }""", out var problems);
        Assert.Equal((4, 0, 2), (older.Display.Msaa, older.Gameplay.Encounters, older.Gameplay.SafeMode));
        Assert.Single(problems);
    }

    [Theory]
    [InlineData("{}", "party")]
    [InlineData("""{ "camera": null }""", "party")]
    [InlineData("""{ "display": null, "mouse": null, "keys": null, "gameplay": null, "sound": null }""", "party")]
    [InlineData("""{ "camera": { "startView": "unknown" } }""", "party")]
    [InlineData("""{ "camera": { "startView": "follow" } }""", "follow")]
    [InlineData("""{ "camera": { "startView": "strategic" } }""", "strategic")]
    public void TheStartingCameraNeedsAnExplicitValidChoice(string json, string expected)
    {
        var settings = SettingsFile.FromJson(json, out _);
        Assert.Equal(expected, settings.Camera.StartView);
        Assert.False(settings.Camera.DebugViews);
    }

    [Fact]
    public void TheFlagsWinOverTheFile()
    {
        string[] arguments = ["--size", "800x600", "--fullscreen", "--vsync", "off", "--msaa", "2", "--gpu-driver", "direct3d12", "--renderer", "cpu", "--gamma", "1.0",
            "--camera", "behind", "--debug-views", "on", "--game", "G", "--saves", "S", "--new-game", "N"];
        string? Option(string name) => Array.IndexOf(arguments, name) is var at and >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        var s = SettingsFile.WithFlags(new GameSettings(), Option, arguments);
        Assert.Equal((800, 600, true, false, 2, "direct3d12", "cpu", 1.0f), (s.Display.Width, s.Display.Height, s.Display.Fullscreen, s.Display.Vsync, s.Display.Msaa,
            s.Display.GpuDriver, s.Display.Renderer, s.Display.Gamma));
        Assert.Equal(("behind", true, "G", "S", "N"), (s.Camera.StartView, s.Camera.DebugViews, s.Paths.GameFolder, s.Paths.SaveFolder, s.Paths.NewGameSave));
        // no flag: the file's values stay
        var file = Changed();
        Assert.Equal(SettingsFile.ToJson(file), SettingsFile.ToJson(SettingsFile.WithFlags(file, _ => null, [])));
    }

    [Fact]
    public void AMenuLayoutFileGivesBackItsNumbers()
    {
        var path = Path.Combine(Scratch("layout"), "menu-layout.json");
        var layout = new MenuLayout { FirstItem = new MenuBox(1, 2, 3, 4), ItemStep = 9 };
        File.WriteAllText(path, SettingsFile.LayoutJson(layout));
        Assert.Equal(layout, SettingsFile.ReadLayout(path));
        Assert.Equal(new MenuLayout(), SettingsFile.ReadLayout(null));
    }

    /// <summary>The replay's guard on the host: a scripted walk with the in-game menu opened twice (once with the settings shown) keeps the headless host's hash.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheInGameMenuChangesNoFrameOfTheWalk()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheInGameMenuChangesNoFrameOfTheWalk needs WW_GAME_DIR and the fixture save");
            return;
        }
        // a settings file with other gameplay values: a walk started by the command line keeps its own (the replay's), as the headless host does
        var settings = Path.Combine(Scratch("walk"), "settings.json");
        SettingsFile.Write(settings, Changed() with { Display = new DisplaySettings { Renderer = "cpu", Width = 640, Height = 480 } });
        var headless = HostProcess.Run("WW.Host.Headless.dll", false, "--walk", "--save", save, "--game", game, "--frames", Frames);
        var sdl = HostProcess.Output("WW.Host.Sdl.dll", true, "--walk", "--save", save, "--game", game, "--script", "--frames", Frames, "--draw-every", "50",
            "--settings", settings, "--menu-keys", "100:down,up,enter;250:down,down,down,enter,right,right,back,back");
        Assert.Equal(headless.Split("combined hash ")[1].Trim(), sdl.Split('\n')[^1].Split("combined hash ")[1].Trim());
        Assert.Contains("menu: the in-game menu opens before frame 100", sdl);
        Assert.Contains("menu: the walk resumes at frame 100", sdl);
        Assert.Contains("menu: the in-game menu opens before frame 250", sdl);
        Assert.Contains("menu: the walk resumes at frame 250", sdl);
    }

    /// <summary>
    /// The program at its main menu, driven by scripted keys: a new game (the starting save of --new-game, the test option the menus left) played 40 frames, the in-game menu, back to the main menu,
    /// quit; then continue from the newest save of the folder, 20 frames, the same way out.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMainMenuStartsANewGameAndContinuesTheLastSave()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the main menu's test needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Scratch("flow");
        var saves = Path.Combine(folder, "saves");
        if (Directory.Exists(saves))
        {
            Directory.Delete(saves, recursive: true);
        }
        string[] common = ["--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", saves, "--new-game", save, "--renderer", "cpu", "--size", "640x480", "--plain-menus"];
        // no save yet: continue cannot be chosen, new game is selected; in the in-game menu up wraps to "quit to the main menu"; in the main menu up wraps to quit
        var fresh = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-keys", "start:enter;40:up,enter,up,enter"]);
        Assert.Contains("menu: the in-game menu opens before frame 40", fresh);
        Assert.Contains("sdl host: 40 frames", fresh);

        Directory.CreateDirectory(saves);
        File.Copy(save, Path.Combine(saves, "game03.sav"));
        var continued = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-keys", "start:enter;20:up,enter,up,enter"]);
        Assert.Contains("sdl host: 20 frames", continued);
        Assert.False(File.Exists(Path.Combine(folder, "none.json")));
    }

    /// <summary>
    /// A problem report of a scripted run (what Ctrl-F12 does): the program's walk from the starting save is recorded, the zip made beside the settings holds the
    /// report, the recording and the settings, and the headless host plays the recording back to the same hashes.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AProblemReportOfAScriptedRunReplaysToTheSameEnd()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the report test needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Scratch("report");
        var reports = Path.Combine(folder, "reports");
        if (Directory.Exists(reports))
        {
            Directory.Delete(reports, recursive: true);
        }
        HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"), "--new-game", save,
            "--renderer", "cpu", "--size", "640x480", "--plain-menus", "--menu-keys", "start:enter;40:up,enter,up,enter", "--report-at", "30");
        var zip = Assert.Single(Directory.GetFiles(reports, "ww-report-*.zip"));
        using (var opened = System.IO.Compression.ZipFile.OpenRead(zip))
        {
            var names = opened.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("report.txt", names);
            Assert.Contains("recording/recording.wwrec", names);
        }
        var replay = HostProcess.Output("WW.Host.Headless.dll", false, "--replay-report", zip, "--game", game);
        Assert.Contains("1 walk(s), 30 frames", replay);
        Assert.Contains("replay: same", replay);
    }

    /// <summary>
    /// The original's front end driven by scripted clicks (the original's flow captured from the port): the intro the first time only (a scripted run leaves it after ten frames),
    /// START THE GAME to the village's hub, its options ball (the book opened and closed, the settings written), its quit ball and "Quit The Game?"
    /// answered yes back to the main menu, the credits and back, QUIT THE GAME.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheOriginalsMainMenuStartsTheTownShowsTheCreditsAndQuits()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the front end's test needs WW_GAME_DIR");
            return;
        }
        var folder = Scratch("front");
        File.Delete(Path.Combine(folder, "INTROOFF.DAT"));
        File.Delete(Path.Combine(folder, "none.json"));
        string[] common = ["--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"), "--renderer", "cpu",
            "--size", "640x480"];
        // START (320,300); the hub's options ball (50,458) opens the book, its exit ball (119,356) closes it; the hub's quit ball (18,458), yes (210,314);
        // CREDITS (320,360), a click leaves them; QUIT THE GAME (320,390)
        var first = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-clicks", "320,300;50,458;119,356;18,458;210,314;320,360;320,240;320,390"]);
        Assert.Contains("options: the book opens", first);
        Assert.Contains("settings: written to", first);
        Assert.Contains("intro: 10 of 3899 frames shown (left)", first);
        Assert.True(File.Exists(Path.Combine(folder, "INTROOFF.DAT")));
        Assert.Contains("front: Start", first);
        Assert.Contains("front: Quit", first);
        Assert.True(first.Split("front: the main menu").Length >= 3, first);          // after the intro and after the hub's quit
        var again = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-clicks", "320,390"]);
        Assert.DoesNotContain("intro:", again);
        Assert.Contains("front: Quit", again);
    }

    /// <summary>
    /// MULTI-PLAYER CONNECT (round R5) on the original's main menu: the network is loaded only once it is chosen; its wizard's first page, Back to the main
    /// menu, quit. Single play's run says the network was never loaded.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMainMenusMultiplayerOpensTheWizardAndOnlyThenLoadsTheNetwork()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the front end's test needs WW_GAME_DIR");
            return;
        }
        var folder = Scratch("multiplayer");
        File.WriteAllBytes(Path.Combine(folder, "INTROOFF.DAT"), []);
        string[] common = ["--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"), "--renderer", "cpu",
            "--size", "640x480", "--mp-menu"];
        // QUIT THE GAME (320,390)
        var single = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-clicks", "320,390"]);
        Assert.Contains("front: Quit", single);
        Assert.Contains("network: not loaded", single);
        // MULTI-PLAYER CONNECT (320,300: under START THE GAME since 4cce017d), the wizard's Back (472,417), QUIT THE GAME
        var multi = HostProcess.Output("WW.Host.Sdl.dll", true, [.. common, "--menu-clicks", "320,300;472,417;320,390"]);
        Assert.Contains("front: Multiplayer", multi);
        Assert.Contains("multiplayer: the wizard", multi);
        Assert.Contains("front: Quit", multi);
        Assert.Contains("network: loaded", multi);
    }

    /// <summary>The settings menu from the main menu: the window size stepped, applied (written to the settings file), back, quit.</summary>
    [Fact]
    public void TheSettingsMenuWritesTheSettingsFile()
    {
        var folder = Scratch("settings");
        var path = Path.Combine(folder, "settings.json");
        File.Delete(path);
        // main menu without a game folder: continue, new game and load cannot be chosen, settings is selected first; on the display page the first row is the
        // interface look, the second the window size (right: 1280 x 720 -> 1600 x 900), ten rows below it is Apply (full screen, vertical sync,
        // anti-aliasing, brightness, the interface scaling, the interface text, the movie subtitles, the town view, the side bands); Escape leaves the settings; in the main menu
        // down goes to quit
        var output = HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", path, "--game", Path.Combine(folder, "no-game"), "--renderer", "cpu", "--plain-menus",
            "--menu-keys", "start:enter,down,right,down,down,down,down,down,down,down,down,down,down,enter,back,down,enter");
        Assert.Contains("settings: written to", output);
        var written = SettingsFile.Read(path);
        Assert.Equal((1600, 900), (written.Display.Width, written.Display.Height));
        Assert.Equal("cpu", written.Display.Renderer);   // the flags' values in use are what is written
    }

    [Fact]
    public void TheMenusAreDrawnIntoPictures()
    {
        var folder = Scratch("pictures");
        foreach (var old in Directory.GetFiles(folder, "*.png"))
        {
            File.Delete(old);
        }
        HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--menu-pictures", folder, "--size", "640x480");
        Assert.Equal(2 + SettingRows.Pages.Count, Directory.GetFiles(folder, "*.png").Length);
        Assert.False(File.Exists(Path.Combine(folder, "none.json")));   // drawing the menus writes no settings
    }
}

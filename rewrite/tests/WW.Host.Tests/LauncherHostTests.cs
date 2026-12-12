using WW.Host.Sdl;
using WW.Launcher;
using WW.Runner.Menus;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The launcher in the SDL host: its pages drawn to pictures, the settings the game starts with (the game folder resolved, the flags over the file, a saves
/// folder in the game folder refused), the settings file's default place, and the guard that a run leaves the player's game folder as it was.
/// </summary>
// new: the host half of the launcher; the launcher's own logic is tested in WW.Launcher.Tests
public sealed class LauncherHostTests
{
    private static string Scratch(string name)
    {
        if (Environment.GetEnvironmentVariable("WW_ROOT") is { Length: > 0 } root && Directory.Exists(Path.Combine(root, "scratch", "rewrite")))
        {
            var folder = Path.GetFullPath(Path.Combine(root, "scratch", "rewrite", "launcher1", "tests", name));
            Directory.CreateDirectory(folder);
            return folder;
        }
        return Directory.CreateTempSubdirectory("ww-launcher1-").FullName;
    }

    // a folder holding the game's required files, empty (only their names matter to the check)
    private static string FakeGameFolder(string name)
    {
        var folder = Path.Combine(Scratch(name), "Wizards and Warriors");
        Directory.CreateDirectory(folder);
        foreach (var file in GameFolders.RequiredFiles)
        {
            File.WriteAllBytes(Path.Combine(folder, file), []);
        }
        return folder;
    }

    [Fact]
    public void EveryPageOfTheLauncherIsDrawnToAPngFile()
    {
        var folder = Path.Combine(Scratch("pictures"), "out");
        var files = LauncherPictures.Draw(folder, new GameSettings(), Path.Combine(folder, "settings.json"), LauncherHost.Probes);
        Assert.Equal(LauncherPicture.Pages.Count, files.Count);
        var sizes = new List<long>();
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], bytes[..4]);
            sizes.Add(bytes.Length);
        }
        Assert.True(sizes.All(s => s > 2000), "a page's picture is not blank");
        Assert.Equal(files.Count, files.Select(File.ReadAllBytes).Select(Convert.ToHexString).Distinct().Count());
    }

    // a machine of neutral paths (no private one): a game in C:\Games, a second copy in D:\GOG Games, the settings and saves under X:\Player
    private static LauncherContext NeutralContext(string? gogGone, bool game)
    {
        string[] folders = [@"C:\Games\Wizards and Warriors", @"D:\GOG Games\Wizards and Warriors"];
        var files = new HashSet<string>(folders.SelectMany(f => GameFolders.RequiredFiles.Select(r => Path.Combine(f, r))), StringComparer.OrdinalIgnoreCase);
        var probes = new GameFolderProbes(files.Contains, (_, _) => null, _ => null, []);
        var settings = new GameSettings { Paths = new PathSettings { GameFolder = game ? folders[0] : "" } };
        return new LauncherContext(settings, new Dictionary<string, string>(), ProductVersion.Text, game ? LauncherReason.Asked : LauncherReason.GameNotFound, null,
            named => GameFolders.GameFolderIn(named, probes), () => game ? [.. folders.Select(f => (f, "GOG's registration"))] : [],
            @"X:\Player\Wizards and Warriors\settings.json", @"X:\Player\Wizards and Warriors\saves", GogListedGone: () => gogGone);
    }

    // WW_LAUNCHER_PICTURES names a folder to keep the neutral pictures in (the README's screenshot is launcher-files.png of the game found)
    [Trait("Speed", "Slow")]
    [Fact]
    public void ThePagesOfANeutralMachineAreDrawnWithNoPrivatePath()
    {
        var folder = Environment.GetEnvironmentVariable("WW_LAUNCHER_PICTURES") is { Length: > 0 } named ? named : Path.Combine(Scratch("neutral"), "out");
        var found = LauncherPictures.Draw(Path.Combine(folder, "game-found"), NeutralContext(null, game: true));
        var gone = LauncherPictures.Draw(Path.Combine(folder, "gog-gone"), NeutralContext(@"E:\GOG Games\Wizards and Warriors", game: false));
        Assert.Equal(LauncherPicture.Pages.Count, found.Count);
        Assert.Equal(LauncherPicture.Pages.Count, gone.Count);
        Assert.NotEqual(File.ReadAllBytes(found[0]), File.ReadAllBytes(gone[0]));                       // the hint changes the Files page
    }

    [Fact]
    public void TheGameFolderIsResolvedToTheFolderThatHoldsTheGame()
    {
        var game = FakeGameFolder("resolve");
        var settings = new GameSettings { Paths = new PathSettings { GameFolder = Path.GetDirectoryName(game)! } };
        Assert.Equal(game, LauncherHost.Resolved(settings, Path.Combine(Path.GetDirectoryName(game)!, "settings.json")).Paths.GameFolder);
    }

    [Fact]
    public void ASavesFolderInsideTheGameFolderIsReplacedByTheDefault()
    {
        var game = FakeGameFolder("inside");
        var settings = new GameSettings { Paths = new PathSettings { GameFolder = game, SaveFolder = Path.Combine(game, "saves") } };
        var beside = Path.GetDirectoryName(game)!;
        var resolved = LauncherHost.Resolved(settings, Path.Combine(beside, "settings.json"));
        Assert.Equal("", resolved.Paths.SaveFolder);
        var outside = settings with { Paths = settings.Paths with { SaveFolder = Path.Combine(beside, "mine") } };
        Assert.Equal(outside.Paths.SaveFolder, LauncherHost.Resolved(outside, Path.Combine(beside, "settings.json")).Paths.SaveFolder);
    }

    [Fact]
    public void ABadGameFlagDoesNotComeBackOverTheFolderThePlayerChose()
    {
        var good = FakeGameFolder("badflag");
        var bad = Path.Combine(Path.GetDirectoryName(good)!, "Nothing");
        string[] arguments = ["--game", bad, "--saves", "S"];
        string? Option(string flag) => flag == "--game" ? bad : flag == "--saves" ? "S" : null;
        var chosen = new GameSettings { Paths = new PathSettings { GameFolder = good } };
        // the bad folder holds no game, so the row was un-fixed; the saves flag still fixes its row
        Assert.Null(GameFolders.GameFolderIn(bad, LauncherHost.Probes));
        var fixedRows = new Dictionary<string, string> { [SettingNames.SaveFolder] = "--saves" };
        var run = LauncherHost.AfterLauncher(chosen, Option, arguments, fixedRows);
        Assert.Equal(good, run.Paths.GameFolder);
        Assert.Equal("S", run.Paths.SaveFolder);
        // a game flag that stayed fixed still wins
        fixedRows[SettingNames.GameFolder] = "--game";
        Assert.Equal(bad, LauncherHost.AfterLauncher(chosen, Option, arguments, fixedRows).Paths.GameFolder);
    }

    [Fact]
    public void WithNoLauncherTheSettingsAreTheFilesWithTheFlagsOver()
    {
        var game = FakeGameFolder("flags");
        var path = Path.Combine(Path.GetDirectoryName(game)!, "settings.json");
        var file = new GameSettings { Display = new DisplaySettings { Width = 1600, Height = 900 }, Paths = new PathSettings { GameFolder = game } };
        SettingsFile.Write(path, file);
        string[] arguments = ["--no-launcher", "--size", "800x600"];
        string? Option(string name) => Array.IndexOf(arguments, name) is var at and >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        var settings = LauncherHost.Prepare(path, SettingsFile.Read(path), Option, arguments)!;
        Assert.Equal((800, 600), (settings.Display.Width, settings.Display.Height));
        Assert.Equal(game, settings.Paths.GameFolder);
        Assert.Equal(1600, SettingsFile.Read(path).Display.Width);      // nothing was written
    }

    /// <summary>
    /// The launcher is told why a game folder's deep6.exe is refused (an empty file here: its size differs from the GOG build's); a folder without one
    /// gets no refusal (the folder check names the missing file instead).
    /// </summary>
    [Fact]
    public void ARefusedExeIsNamedForTheLauncher()
    {
        var game = FakeGameFolder("refused-exe");
        Assert.StartsWith("deep6.exe: its size (0 bytes", LauncherHost.ExeRefusal(game)!(MenuTexts.English));
        Assert.Null(LauncherHost.ExeRefusal(Path.GetDirectoryName(game)!));
    }

    /// <summary>
    /// The launcher's Mods page gets the installed mods (the usable ones, then the refused ones with why) and the clashes of mods chosen together: two that set
    /// one field to different values clash, two that set it to the same value combine.
    /// </summary>
    [Fact]
    public void TheLauncherListsTheInstalledModsAndTheirClashes()
    {
        var problems = new List<string>();
        WW.Runner.Mods.InstalledMod Mod(string id, string name) =>
            WW.Runner.Mods.ModShelf.Read(id, "1.0", id + " mod", [("data/items.json", "items/164/name", name)], problems)!;
        var shelf = new WW.Runner.Mods.ModShelf([Mod("gems", "Topaz Gem"), Mod("yellow", "Yellow Gem"), Mod("same", "Topaz Gem")],
            new Dictionary<string, string> { ["broken"] = "mod.json is not JSON" });
        Assert.Empty(problems);
        var (mods, clashes) = LauncherHost.ModsFor(shelf);
        Assert.Equal(["gems", "yellow", "same", "broken"], mods.Select(m => m.Id));
        Assert.Equal(("gems mod", "1.0", (string?)null, "mod.json is not JSON"), (mods[0].Name, mods[0].Version, mods[0].Refused, mods[3].Refused));
        // yellow sets the name differently from both gems and same (which agree): two clashes, gems and yellow first
        var found = clashes(["gems", "yellow", "same", "missing"]);
        Assert.Equal(2, found.Count);
        var clash = found[0];
        Assert.Equal(("gems", "yellow", "gems mod and yellow mod both change items 164 name"), (clash.First, clash.Second, clash.Text));
        Assert.Equal(2, clashes(["yellow", "gems", "same"]).Count);
        Assert.Empty(clashes(["gems", "same"]));
    }

    /// <summary>
    /// The Mods page also lists each folder or zip of the packs folders that is not a pack the program uses, with why in the launcher's words (issue #1: a
    /// folder of portraits without a mod.json), and marks a look mod.
    /// </summary>
    [Fact]
    public void TheLauncherSaysWhyAFolderIsNotAModAndMarksLookMods()
    {
        var root = Directory.CreateTempSubdirectory("ww-launcher-mods-").FullName;
        try
        {
            var packs = Path.Combine(root, Common.Packs.PackCatalog.FolderName);
            Directory.CreateDirectory(Path.Combine(packs, "mods", "portraits", "portrait"));
            File.WriteAllBytes(Path.Combine(packs, "mods", "portraits", "portrait", "PCHEAD00.BMP"), [0]);
            Directory.CreateDirectory(Path.Combine(packs, "languages", "deutsch"));
            File.WriteAllText(Path.Combine(packs, "languages", "deutsch", "pack.json"), "{ not json");
            var look = Path.Combine(packs, "mods", "faces");
            Directory.CreateDirectory(Path.Combine(look, "textures"));
            File.WriteAllText(Path.Combine(look, "mod.json"),
                """{ "format": 1, "id": "faces", "name": "Faces", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["textures"] }""");
            File.WriteAllBytes(Path.Combine(look, "textures", "shadow00.png"), WW.TestSupport.TestPng.Rgba(1, 1, [0, 0, 0, 255]));
            var catalog = Common.Packs.PackCatalog.Find([packs], ProductVersion.Text);
            var (mods, _) = LauncherHost.ModsFor(Common.Packs.ModPacks.Shelf(catalog), catalog);
            Assert.Equal(["faces", "languages/deutsch", "mods/portraits"], mods.Select(m => m.Id));
            Assert.True(mods[0].Look);
            var texts = WW.Runner.Menus.MenuTexts.English;
            Assert.Equal("portraits: no mod.json, so it is not a mod (see SETTINGS.md, Packs)", mods[2].Why!(texts));
            Assert.StartsWith("deutsch: not used: pack.json", mods[1].Why!(texts));
            Assert.All(mods.Skip(1), m => Assert.NotNull(m.Refused));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheScriptedAndPictureFlagsNeverShowTheLauncher()
    {
        foreach (var flag in new[] { "--menu-keys", "--menu-clicks", "--playthrough", "--profile-tour", "--menu-pictures", "--launcher-pictures", "--no-launcher" })
        {
            string[] arguments = [flag, "x"];
            Assert.True(LauncherHost.NoLauncher(name => Array.IndexOf(arguments, name) is var at and >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null, arguments), flag);
        }
        Assert.False(LauncherHost.NoLauncher(_ => null, []) && Environment.GetEnvironmentVariable("SDL_VIDEODRIVER") != "dummy");
    }

    [Fact]
    public void TheOriginalsOwnSavesFolderIsTheOnePlaceAllowedInTheGameFolder()
    {
        var game = FakeGameFolder("original-saves");
        var beside = Path.GetDirectoryName(game)!;
        var settingsPath = Path.Combine(beside, "settings.json");
        var named = new GameSettings { Paths = new PathSettings { GameFolder = game, SaveFolder = Path.Combine(game, "save") } };
        Assert.Equal(Path.Combine(game, "save"), LauncherHost.Resolved(named, settingsPath).Paths.SaveFolder);
        foreach (var other in new[] { Path.Combine(game, "save", "deeper"), Path.Combine(game, "other"), game })
        {
            Assert.Equal("", LauncherHost.Resolved(named with { Paths = named.Paths with { SaveFolder = other } }, settingsPath).Paths.SaveFolder);
        }
    }

    [Fact]
    public void SavesInTheGameFolderUseItsSaveFolderWhereItCanBeWrittenAndBesideTheProgramWhereNot()
    {
        var game = FakeGameFolder("in-game");
        var settingsPath = Path.Combine(Path.GetDirectoryName(game)!, "settings.json");
        var chosen = new GameSettings { Paths = new PathSettings { GameFolder = game, SavesInGameFolder = true } };
        Assert.Equal(Path.Combine(game, "save"), LauncherHost.Resolved(chosen, settingsPath, _ => true).Paths.SaveFolder);
        Assert.Equal("", LauncherHost.Resolved(chosen, settingsPath, _ => false).Paths.SaveFolder);
        Assert.Equal("", LauncherHost.Resolved(chosen with { Paths = chosen.Paths with { GameFolder = "" } }, settingsPath, _ => true).Paths.SaveFolder);
        // a folder named by --saves or the file wins over the choice
        var mine = chosen with { Paths = chosen.Paths with { SaveFolder = Path.Combine(Path.GetDirectoryName(game)!, "mine") } };
        Assert.Equal(mine.Paths.SaveFolder, LauncherHost.Resolved(mine, settingsPath, _ => true).Paths.SaveFolder);
    }

    [Fact]
    public void TheRosterAndShopFilesStayBesideTheProgramWhenTheSlotsAreInTheGameFolder()
    {
        var game = FakeGameFolder("work-files");
        var slots = Path.Combine(game, "save");
        var work = Path.Combine(Path.GetDirectoryName(game)!, "work");
        var folder = new DirectorySaveFolder(slots, work);
        folder.Write(3, [1, 2, 3]);
        folder.WriteFile("ROSTER.DAT", [9]);
        Assert.Equal(["game03.sav"], Directory.GetFiles(slots).Select(Path.GetFileName));
        Assert.Equal([9], folder.ReadFile("ROSTER.DAT"));
        Assert.True(File.Exists(Path.Combine(work, "ROSTER.DAT")));
    }

    private static string NoSuch(string name) => Path.Combine(Scratch("places"), name);

    [Fact]
    public void TheSettingsAreBesideTheProgramByDefault()
    {
        var program = Directory.CreateDirectory(NoSuch("program-a")).FullName;
        var place = SettingsFile.PlaceOf(_ => null, null, program, NoSuch("appdata-a"), File.Exists, _ => true);
        Assert.Equal(Path.Combine(program, "settings.json"), place.Path);
        Assert.Null(place.ReadFrom);
        Assert.Null(place.Notice);
        Assert.Equal(Path.Combine(program, "saves"), SettingsFile.DefaultSaveFolder(place.Path));
    }

    [Fact]
    public void TheSettingsFlagAndTheEnvironmentKeepWinning()
    {
        Assert.Equal("a.json", SettingsFile.PlaceOf(o => o == "--settings" ? "a.json" : null, "b.json", "P", "A", _ => true, _ => true).Path);
        Assert.Equal("b.json", SettingsFile.PlaceOf(_ => null, "b.json", "P", "A", _ => true, _ => true).Path);
    }

    [Fact]
    public void AnEarlierSettingsFileInTheApplicationDataFolderIsReadOnceThenTheSettingsLiveBesideTheProgram()
    {
        var appData = Directory.CreateDirectory(NoSuch("appdata-b")).FullName;
        var legacy = Path.Combine(appData, "settings.json");
        File.WriteAllText(legacy, "{}");
        var settingsBeside = Path.Combine(Directory.CreateDirectory(NoSuch("program-b")).FullName, "settings.json");
        File.Delete(settingsBeside);                                                       // a run before this one left it (the scratch folder stays)
        var program = Directory.CreateDirectory(NoSuch("program-b")).FullName;
        var place = SettingsFile.PlaceOf(_ => null, null, program, appData, File.Exists, _ => true);
        Assert.Equal(Path.Combine(program, "settings.json"), place.Path);
        Assert.Equal(legacy, place.ReadFrom);
        Assert.Contains("read once", place.Notice);
        // once a file is beside the program it is the one used
        File.WriteAllText(place.Path, "{}");
        Assert.Null(SettingsFile.PlaceOf(_ => null, null, program, appData, File.Exists, _ => true).ReadFrom);
    }

    [Fact]
    public void AProgramFolderThatCannotBeWrittenKeepsTheSettingsAndSavesInTheApplicationDataFolder()
    {
        var appData = NoSuch("appdata-c");
        var place = SettingsFile.PlaceOf(_ => null, null, NoSuch("program-c"), appData, File.Exists, _ => false);
        Assert.Equal(Path.Combine(appData, "settings.json"), place.Path);
        Assert.Contains("cannot be written", place.Notice);
        Assert.Equal(Path.Combine(appData, "saves"), SettingsFile.DefaultSaveFolder(place.Path));
    }

    [Fact]
    public void TheSettingsFileAndTheSavesAreBesideTheProgramOrBesideEachOther()
    {
        var folder = Scratch("defaults");
        Assert.Equal(Path.Combine(folder, "saves"), SettingsFile.DefaultSaveFolder(Path.Combine(folder, "settings.json")));
        var previous = Environment.GetEnvironmentVariable("WW_SETTINGS");
        Environment.SetEnvironmentVariable("WW_SETTINGS", null);
        try
        {
            var place = SettingsFile.PathOf(_ => null);
            Assert.Equal(Path.Combine(AppContext.BaseDirectory, "settings.json"), place);
        }
        finally
        {
            Environment.SetEnvironmentVariable("WW_SETTINGS", previous);
        }
    }

    /// <summary>The game folder is read, never written: a run of the main menu's new game and continue leaves every file of it with its size and time.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ARunLeavesTheGameFolderAsItWas()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Scratch("untouched");
        var saves = Path.Combine(folder, "saves");
        if (Directory.Exists(saves))
        {
            Directory.Delete(saves, recursive: true);
        }
        var before = Snapshot(game);
        HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", saves, "--new-game", save, "--renderer", "cpu",
            "--size", "640x480", "--plain-menus", "--menu-keys", "start:enter;40:up,enter,up,enter");
        Assert.True(Directory.Exists(saves), "the run wrote its saves into its own folder");
        Assert.Equal(before, Snapshot(game));
    }

    // every file of a folder with its size and last write, and the folders
    private static List<string> Snapshot(string folder) =>
    [
        .. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(e => File.Exists(e) ? $"{e} {new FileInfo(e).Length} {File.GetLastWriteTimeUtc(e).Ticks}" : e),
    ];
}

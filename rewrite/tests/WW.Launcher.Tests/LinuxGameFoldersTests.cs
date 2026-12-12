using WW.Launcher;

namespace WW.Launcher.Tests;

// new: the Linux half of the game-folder search (after Darklands Restoration's LinuxLauncherTests and GameFolderSearch tests), run on any system with a fake
// home folder: the places are only names here, nothing is read from the disk
public sealed class LinuxGameFoldersTests
{
    private const string Home = "/home/player";

    private static string P(params string[] parts) => Path.Combine(parts);

    // a Linux machine: these subfolders, these files' texts, these environment variables, and the game's files in these folders
    private static GameFolderProbes Linux(IReadOnlyDictionary<string, string[]>? subFolders = null, IReadOnlyDictionary<string, string>? texts = null,
        IReadOnlyDictionary<string, string>? environment = null, IEnumerable<string>? games = null)
    {
        var files = new HashSet<string>((games ?? []).SelectMany(f => GameFolders.RequiredFiles.Select(r => Path.Combine(f, r))), StringComparer.Ordinal);
        var places = new LinuxPlaces(Home, name => environment?.GetValueOrDefault(name), folder => subFolders?.GetValueOrDefault(folder) ?? [], ["/run/media", "/mnt"]);
        return new GameFolderProbes(files.Contains, (_, _) => null, p => texts?.GetValueOrDefault(p), [], places);
    }

    [Fact]
    public void OnLinuxTheSearchLooksAtHeroicThenTheGogFoldersThenTheWinePrefixesAndNeverAtWindowsPlaces()
    {
        var heroicList = P(Home, ".config", "heroic", "gog_store", "installed.json");
        var texts = new Dictionary<string, string>
        {
            [heroicList] = "{\"installed\":[{\"appName\":\"1\",\"install_path\":\"/x\"},{\"appName\":\"" + GameFolders.GogId + "\",\"install_path\":\"/games/WW\"}]}",
        };
        var sources = GameFolders.Candidates("/opt/wwe", Linux(texts: texts)).ToList();
        Assert.Equal(("/opt/wwe", "the program's folder"), sources[0]);
        Assert.Equal(("/games/WW", "Heroic's installed games"), sources[2]);
        Assert.Contains((P(Home, "Games", "Heroic", "Wizards and Warriors"), "a GOG / Heroic / Lutris folder"), sources);
        Assert.Contains((P(Home, ".wine", "drive_c", "GOG Games", "Wizards and Warriors"), "a Wine prefix (" + P(Home, ".wine") + ")"), sources);
        Assert.DoesNotContain(sources, s => s.Folder.StartsWith(@"C:\", StringComparison.Ordinal) || s.Source.Contains("registration", StringComparison.Ordinal));
    }

    [Fact]
    public void OnLinuxAGameInAFolderInsideTheProgramsIsFoundAfterTheOneAbove()
    {
        var game = P("/opt/wwe", "game");
        var probes = Linux(games: [game]) with { SubFolders = f => f == "/opt/wwe" ? [P("/opt/wwe", "packs"), game] : [] };
        var sources = GameFolders.Candidates("/opt/wwe", probes).ToList();
        Assert.Equal((game, "a folder inside the program's folder"), sources[2]);
        Assert.Equal([game], GameFolders.Found("/opt/wwe", probes).Select(f => f.Folder));
    }

    [Fact]
    public void ThePrefixesOfWineprefixLutrisBottlesAndProtonAreLookedIn()
    {
        var lutris = P(Home, "Games", "wizards-and-warriors");
        var bottle = P(Home, ".local", "share", "bottles", "bottles", "GOG");
        var proton = P(Home, ".steam", "steam", "steamapps", "compatdata", "4000000001");
        var card = P("/run/media", "deck", "card");
        var cardProton = P(card, "steamapps", "compatdata", "4000000002");
        var subFolders = new Dictionary<string, string[]>
        {
            [P(Home, "Games")] = [lutris],
            [P(Home, ".local", "share", "bottles", "bottles")] = [bottle],
            [P(Home, ".steam", "steam", "steamapps", "compatdata")] = [proton],
            ["/run/media"] = [P("/run/media", "deck")],
            [P("/run/media", "deck")] = [card],
            [P(card, "steamapps", "compatdata")] = [cardProton],
        };
        var environment = new Dictionary<string, string> { ["WINEPREFIX"] = "/wine/ww" };
        var folders = GameFolders.Candidates("/opt/wwe", Linux(subFolders, environment: environment)).Select(c => c.Folder).ToList();
        foreach (var prefix in new[] { "/wine/ww", lutris, bottle, P(proton, "pfx"), P(cardProton, "pfx") })
        {
            Assert.Contains(P(prefix, "drive_c", "GOG Games", "Wizards and Warriors"), folders);
            Assert.Contains(P(prefix, "drive_c", "Program Files (x86)", "GOG Galaxy", "Games", "Wizards and Warriors"), folders);
        }
        Assert.Contains(P(card, "Games", "Wizards and Warriors"), folders);
        Assert.True(folders.IndexOf(P("/wine/ww", "drive_c", "GOG Games", "Wizards and Warriors")) < folders.IndexOf(P(lutris, "drive_c", "GOG Games", "Wizards and Warriors")));
    }

    [Fact]
    public void AGameInALutrisPrefixIsFound()
    {
        var lutris = P(Home, "Games", "gog-wizards");
        var game = P(lutris, "drive_c", "GOG Games", "Wizards and Warriors");
        var found = GameFolders.Found("/opt/wwe", Linux(new Dictionary<string, string[]> { [P(Home, "Games")] = [lutris] }, games: [game]));
        Assert.Equal([(game, "a Wine prefix (" + lutris + ")")], found);
    }

    [Fact]
    public void HeroicsListIsReadByTheGameIdAndAnythingElseIsIgnored()
    {
        Assert.Equal("/g", GameFolders.HeroicInstallPath("[{\"appName\":\"" + GameFolders.GogId + "\",\"install_path\":\"/g\"}]", GameFolders.GogId));
        Assert.Null(GameFolders.HeroicInstallPath("{\"installed\":[{\"appName\":\"2\",\"install_path\":\"/g\"}]}", GameFolders.GogId));
        Assert.Null(GameFolders.HeroicInstallPath("not json", GameFolders.GogId));
        Assert.Null(GameFolders.HeroicInstallPath("{\"installed\":[{\"appName\":" + GameFolders.GogId + ",\"install_path\":\"/g\"}]}", GameFolders.GogId));
    }

    [Fact]
    public void XdgFoldersMoveTheConfigAndDataPlaces()
    {
        var environment = new Dictionary<string, string> { ["XDG_CONFIG_HOME"] = "/cfg", ["XDG_DATA_HOME"] = "/data" };
        var texts = new Dictionary<string, string> { [P("/cfg", "heroic", "gog_store", "installed.json")] = "[{\"appName\":\"" + GameFolders.GogId + "\",\"install_path\":\"/h\"}]" };
        var subFolders = new Dictionary<string, string[]> { [P("/data", "bottles", "bottles")] = [P("/data", "bottles", "bottles", "b")] };
        var sources = GameFolders.Candidates("/opt/wwe", Linux(subFolders, texts, environment)).ToList();
        Assert.Contains(("/h", "Heroic's installed games"), sources);
        Assert.Contains(sources, s => s.Folder == P("/data", "bottles", "bottles", "b", "drive_c", "GOG Games", "Wizards and Warriors"));
    }
}

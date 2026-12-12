using WW.Launcher;

namespace WW.Launcher.Tests;

// new: the game-folder check and the search (after Darklands Restoration's GameFolderSearchTests, with this product's files and places)
public sealed class GameFoldersTests
{
    [Fact]
    public void AFolderWithEveryRequiredFileIsAGameFolder()
    {
        var probes = Machines.Machine([Machines.Game]);
        Assert.True(GameFolders.IsGameFolder(Machines.Game, probes));
        Assert.Empty(GameFolders.Missing(Machines.Game, probes));
    }

    [Fact]
    public void AFolderMissingTheExecutableOrADataFileIsNot()
    {
        var files = GameFolders.RequiredFiles.Select(f => Path.Combine(Machines.Game, f)).Where(f => !f.EndsWith("deep6.exe", StringComparison.Ordinal)).ToHashSet();
        var probes = new GameFolderProbes(files.Contains, (_, _) => null, _ => null, []);
        Assert.False(GameFolders.IsGameFolder(Machines.Game, probes));
        Assert.Equal(["deep6.exe"], GameFolders.Missing(Machines.Game, probes));
        Assert.Equal(GameFolders.RequiredFiles.Count, GameFolders.Missing(@"C:\Nowhere", probes).Count);
    }

    [Fact]
    public void TheRequiredFilesAreTheExecutableAndTheDataTheReadersOpen()
    {
        Assert.Contains("deep6.exe", GameFolders.RequiredFiles);
        Assert.Contains("D6ARCHIV.DAT", GameFolders.RequiredFiles);
        Assert.Contains("D6WORLD.DAT", GameFolders.RequiredFiles);
        Assert.Equal(GameFolders.RequiredFiles.Count, GameFolders.RequiredFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void TheNamedFolderOrItsGameSubfolderIsTheGameFolder()
    {
        var probes = Machines.Machine([Machines.Game]);
        Assert.Equal(Machines.Game, GameFolders.GameFolderIn(Machines.Game, probes));
        Assert.Equal(Machines.Game, GameFolders.GameFolderIn(@"C:\Games", probes));
        Assert.Null(GameFolders.GameFolderIn(@"C:\Other", probes));
        Assert.Null(GameFolders.GameFolderIn("", probes));
        Assert.Null(GameFolders.GameFolderIn(null, probes));
    }

    [Fact]
    public void AGameInAFolderInsideTheProgramsIsFoundAfterTheProgramsFolderAndTheOneAbove()
    {
        const string Program = @"C:\Enhanced";
        string In(string name) => Path.Combine(Program, name);
        // the program's own folders, a game in game\ and another in a folder of any name; a game in our own folder is not looked for
        string[] inside = [In("packs"), In("Saves"), In("logs"), In("reports"), In("docs"), In("Workshop"), In("game"), In("My copy")];
        var machine = Machines.Machine([In("game"), In("My copy"), In("packs")]) with { SubFolders = f => f == Program ? inside : [] };
        var sources = GameFolders.Candidates(Program, machine).ToList();
        Assert.Equal((Program, "the program's folder"), sources[0]);
        Assert.Equal(("C:\\", "the folder above the program"), sources[1]);
        // in name order, our own folders passed over, before GOG's registration and the rest
        Assert.Equal([(In("game"), "a folder inside the program's folder"), (In("My copy"), "a folder inside the program's folder")], sources[2..4]);
        Assert.DoesNotContain(sources, s => GameFolders.OwnFolders.Contains(Path.GetFileName(s.Folder), StringComparer.OrdinalIgnoreCase));
        Assert.Equal([In("game"), In("My copy")], GameFolders.Found(Program, machine).Select(f => f.Folder));
        // without the probe (a machine that cannot list folders) nothing inside is looked in
        Assert.DoesNotContain(GameFolders.Candidates(Program, Machines.Machine()), s => s.Source == "a folder inside the program's folder");
    }

    [Fact]
    public void TheSearchLooksFirstNearTheProgramThenInGogsRegistrationThenSteamThenTheDefaults()
    {
        var registry = new Dictionary<string, string>
        {
            [@"SOFTWARE\WOW6432Node\GOG.com\Games\" + GameFolders.GogId + "|path"] = @"D:\GOG\W&W",
            [@"Software\Valve\Steam|SteamPath"] = @"C:\Steam",
        };
        var texts = new Dictionary<string, string> { [@"C:\Steam\steamapps\libraryfolders.vdf"] = "\"1\" { \"path\" \"E:\\\\Library\" }" };
        var sources = GameFolders.Candidates(@"C:\Program\Launcher", Machines.Machine(registry: registry, texts: texts, drives: [@"F:\"])).ToList();
        Assert.Equal((@"C:\Program\Launcher", "the program's folder"), sources[0]);
        Assert.Equal(("C:\\Program", "the folder above the program"), sources[1]);
        Assert.Equal((@"D:\GOG\W&W", "GOG's registration"), sources[2]);
        Assert.Contains((Path.Combine(@"C:\Steam", "steamapps", "common", "Wizards and Warriors"), "Steam's library"), sources);
        Assert.Contains((Path.Combine(@"E:\Library", "steamapps", "common", "Wizards and Warriors"), "Steam's library"), sources);
        Assert.Contains((@"C:\GOG Games\Wizards and Warriors", "GOG's default folder"), sources);
        Assert.Contains((@"C:\Program Files (x86)\Steam\steamapps\common\Wizards and Warriors", "Steam's default folder"), sources);
        Assert.Contains((Path.Combine(@"F:\", "Games", "Wizards and Warriors"), "a usual folder"), sources);
        Assert.True(sources.FindIndex(c => c.Source == "GOG's registration") < sources.FindIndex(c => c.Source == "Steam's library"));
    }

    [Fact]
    public void TheFoundFoldersAreTheCandidatesThatHoldTheGameEachOnce()
    {
        var registry = new Dictionary<string, string>
        {
            [@"SOFTWARE\WOW6432Node\GOG.com\Games\" + GameFolders.GogId + "|path"] = Machines.Game,
            [@"SOFTWARE\GOG.com\Games\" + GameFolders.GogId + "|path"] = Machines.Game.ToUpperInvariant(),
        };
        var found = GameFolders.Found(@"C:\Elsewhere\Program", Machines.Machine([Machines.Game, Machines.Game.ToUpperInvariant()], registry));
        Assert.Single(found);
        Assert.Equal("GOG's registration", found[0].Source);
    }

    [Fact]
    public void NothingFoundIsAnEmptyList()
    {
        Assert.Empty(GameFolders.Found(@"C:\Program", Machines.Machine()));
    }

    [Fact]
    public void SteamLibrariesAreReadFromItsLibraryFile()
    {
        const string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"E:\\\\SteamLibrary\"\n\t}\n}";
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"E:\SteamLibrary"], GameFolders.SteamLibraries(vdf));
    }

    [Theory]
    [InlineData(@"C:\Games\Wizards and Warriors", true)]
    [InlineData(@"C:\Games\Wizards and Warriors\saves", true)]
    [InlineData(@"c:\games\wizards and warriors\SAVES\", true)]
    [InlineData(@"C:\Games\Wizards and Warriors2", false)]
    [InlineData(@"C:\Games", false)]
    [InlineData(@"D:\Saves", false)]
    public void AFolderInsideTheGameFolderIsRecognised(string folder, bool inside) =>
        Assert.Equal(inside, GameFolders.IsInside(folder, Machines.Game));

    [Theory]
    [InlineData(@"C:\Games\Wizards and Warriors\save", false)]
    [InlineData(@"C:\Games\Wizards and Warriors\SAVE\", false)]
    [InlineData(@"C:\Games\Wizards and Warriors\save\sub", true)]
    [InlineData(@"C:\Games\Wizards and Warriors\saves", true)]
    [InlineData(@"C:\Games\Wizards and Warriors", true)]
    [InlineData(@"D:\Saves", false)]
    public void OnlyTheOriginalsOwnSavesFolderIsAllowedInTheGameFolder(string folder, bool refused) =>
        Assert.Equal(refused, GameFolders.IsRefused(folder, Machines.Game));
}

using WW.Content.Mods;
using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Mods;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// Ludmeister's mod v1.1 as a converted pack installed beside the program (its values compiled, nothing copied): a save of 1.0 marked "ludmeister 1.1" maps
/// onto the pack and plays its data and rules; saved, the game names the pack; loaded where the pack is not installed it plays without it, says so and keeps
/// the mark; an original save plays no mod; a new game plays the settings' mods, its town's tables included; a load of another game in the walk changes its
/// town's data. Needs the game copy, the fixture and the mod's files (NOT RUN without the mod's).
/// </summary>
// new: tests ModShelf, ModdedGameFiles, ModsAtLoad, ProgramFlow's mods of new games and TownGame.Play
public sealed class ModPackGameTests
{
    private const string LongPlay = "lastparty-game00.sav";
    private const int Topaz = 164;

    [Fact]
    public void AOnePointZeroSaveMarkedLudmeisterPlaysTheConvertedPack()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var marked = Marked(f.Save, RulePreset.Classic, new ModMark("ludmeister", "1.1"));
        var start = LevelLoader.LoadSave(marked, f.Modded);
        var walk = new WalkGame(start);
        Assert.Equal("Classic + Ludmeister mod v1.1", walk.RulesLine);
        Assert.Equal(new EncounterTimers(4096, 180000, 6000), walk.World.Encounters.GameRules.ModRules.Encounters[1]);
        Assert.Null(walk.TakeRulesNotice());
        // the mod's data: item 164 as the mod names it, read through the files the load gives the game
        Assert.Equal("Topaz Gem", Item(start.Files!, Topaz));
        Assert.NotEqual("Topaz Gem", Item(f.Plain, Topaz));
        Assert.Empty((LevelLoader.LoadSave(f.Save, f.Modded).Files ?? f.Plain).Played);
        // saved, it names the pack; where the pack is not installed it plays without it, says so once, and a save still names it
        var saved = walk.SaveFileNow("mod", "");
        Assert.Equal("Classic + ludmeister 1.1", WalkGame.RulesOfSave(saved));
        var awayStart = LevelLoader.LoadSave(saved, f.Plain);
        var away = new WalkGame(awayStart);
        Assert.Equal("Classic", away.RulesLine);
        Assert.Equal("This game was saved with the mod ludmeister 1.1, which is not installed (packs/mods): it plays without it, and a save still names it.",
            away.TakeRulesNotice());
        Assert.Null(away.TakeRulesNotice());
        Assert.NotEqual("Topaz Gem", Item(awayStart.Files ?? f.Plain, Topaz));
        Assert.Equal("Classic + ludmeister 1.1", WalkGame.RulesOfSave(away.SaveFileNow("away", "")));
        // another version installed plays, with a sentence
        var newer = new WalkGame(LevelLoader.LoadSave(Marked(f.Save, RulePreset.Fixed, new ModMark("ludmeister", "1.0")), f.Modded));
        Assert.Equal("Fixed + Ludmeister mod v1.1", newer.RulesLine);
        Assert.Equal("This game was saved with the mod ludmeister 1.0; version 1.1 is installed and plays.", newer.TakeRulesNotice());
    }

    [Fact]
    public void AnOriginalSavePlaysNoModAndANewGamePlaysTheSettingsMods()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        Assert.Equal("Classic", new WalkGame(LevelLoader.LoadSave(f.Save, f.Modded)).RulesLine);
        var flow = new ProgramFlow(f.Modded, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 10, 10, 0, 0)), () => 17, null)
        {
            Settings = new Menus.GameSettings { Packs = new Menus.PackSettings { Mods = ["ludmeister", "absent"] } },
        };
        flow.BeginNewGame(atHub: true);
        var town = flow.NewGame!.Town;
        Assert.Equal("Fixed + Ludmeister mod v1.1", flow.NewGame.Rules().ToString());
        Assert.Equal(["ludmeister"], town.Files.Played.Select(m => m.Mod.Id));
        Assert.NotEqual<byte>(f.Plain.Read("deep6.exe"), town.Files.Read("deep6.exe"));   // the mod's class tables laid into the program's
        Assert.Equal<byte>(f.Plain.Read("D6NPC.DAT"), town.Files.Read("D6NPC.DAT"));
        // a game loaded in the walk without the mod gives its town the plain files back
        flow.StartFromSave(Marked(f.Save, RulePreset.Fixed, new ModMark("ludmeister", "1.1")));
        Assert.Equal(["ludmeister"], flow.Walk!.Home!.Files.Played.Select(m => m.Mod.Id));
        var home = flow.Walk.Home;
        flow.StartFromSave(f.Save);
        Assert.Empty(flow.Walk.Home!.Files.Played);
        Assert.NotSame(home, flow.Walk.Home);
    }

    [Fact]
    public void TwoModsThatClashCannotBeLoadedTogether()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var problems = new List<string>();
        var other = ModShelf.Read("gems", "1", "Gem names", [("data/items.json", "items/164/name", "Yellow Gem")], problems)!;
        var shelf = new ModShelf([.. f.Modded.Shelf.Mods, other], new Dictionary<string, string>());
        var files = ModdedGameFiles.Over(f.Plain, shelf);
        var both = Marked(f.Save, RulePreset.Fixed, new ModMark("ludmeister", "1.1"), new ModMark("gems", "1"));
        var refused = Assert.Throws<Content.ContentFormatException>(() => LevelLoader.LoadSave(both, files));
        Assert.Equal("This game's mods cannot be played together: Ludmeister mod v1.1 and Gem names both change items 164 name.", refused.Message);
        var (missing, clashes) = (new List<string>(), new List<string>());
        Assert.Single(shelf.Choose(["gems"], missing, clashes));
        Assert.Equal(2, shelf.Choose(["ludmeister", "gems", "none"], missing, clashes).Count);
        Assert.Equal(["the mod \"none\" is not installed (packs/mods): new games play without it"], missing);
        Assert.Single(clashes);
    }

    /// <summary>
    /// A mod's shop lists: a new game's shop of the mod starts from the mod's list (the game folder's stock file of it left out); a save that names the mod as
    /// waiting (not installed when saved) restocks the shop once at the load the mod joins; the game saved after that keeps its shops through later loads.
    /// </summary>
    [Fact]
    public void AModsShopListsApplyAtANewGameAndOnceWhenTheModJoins()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        // the shop whose stock file the fixture's archive holds, and a mod that gives that shop a list of its own
        var archive = GameArchive.OfSave(f.Save);
        var shop = Enumerable.Range(0, ModTables.ShopFilePrefixes.Count).First(s => Enumerable.Range(0, 3).Any(t => archive.File($"{ModTables.ShopFilePrefixes[s]}{t:00}.DAT") is not null));
        var file = Enumerable.Range(0, 3).Select(t => $"{ModTables.ShopFilePrefixes[shop]}{t:00}.DAT").First(n => archive.File(n) is not null);
        var problems = new List<string>();
        var shops = ModShelf.Read("shops", "1", "Shop lists", [("data/shops.json", $"shops/{shop + 1}/stock.0.item", 164L), ("data/shops.json", $"shops/{shop + 1}/stock.0.count", 3L)], problems)!;
        Assert.Empty(problems);
        // the armory's list (the game folder ships the first town's armory's stock file, D6SMIT00.DAT)
        var armory = ModShelf.Read("armory", "1", "Armory list", [("data/shops.json", "shops/4/stock.0.item", 164L)], problems)!;
        Assert.Empty(problems);
        var files = ModdedGameFiles.Over(f.Plain, new ModShelf([shops, armory], new Dictionary<string, string>()));

        // a new game with the mod: the game folder's stock file of the armory is not taken, so the armory starts from the mod's list in the program
        Assert.NotNull(NewTown(files, []).Folder.Files.File("D6SMIT00.DAT"));
        var town = NewTown(files, ["armory"]);
        Assert.Null(town.Folder.Files.File("D6SMIT00.DAT"));
        var exe = WW.Content.ExeTables.ExeImage.Open(town.Files.Read("deep6.exe"));
        Assert.Equal((short)164, exe.ReaderAt(ModTables.Shops.AddressOf(4), 2).ReadInt16());

        // the mod joins a game that named it waiting: the shop's stock file goes, once
        var joined = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 10, 10, 0, 0)), () => 17, null);
        joined.StartFromSave(Marked(f.Save, RulePreset.Fixed, new ModMark("shops", "1") { Waiting = true }));
        Assert.Equal("Fixed + Shop lists", joined.Walk!.RulesLine);
        Assert.Null(joined.Walk.Home!.Folder.Files.File(file));
        // saved after it joined, the game names the mod as played: a later load keeps the shop's stock
        var saved = joined.Walk.SaveFileNow("joined", "");
        Assert.False(ExtrasRecord.Mods(SaveGap.Extras(SaveFile.Parse(saved).Gap)).Single(m => m.Id == "shops").Waiting);
        var later = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 10, 10, 0, 0)), () => 17, null);
        later.StartFromSave(Marked(f.Save, RulePreset.Fixed, new ModMark("shops", "1")));
        Assert.Equal(archive.File(file), later.Walk!.Home!.Folder.Files.File(file));
    }

    // the town of a new game over the files, playing the mods chosen
    private static Screens.TownGame NewTown(IGameFiles files, IReadOnlyList<string> mods)
    {
        var flow = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 10, 10, 0, 0)), () => 17, null)
        {
            Settings = new Menus.GameSettings { Packs = new Menus.PackSettings { Mods = mods } },
        };
        flow.BeginNewGame(atHub: true);
        return flow.NewGame!.Town;
    }

    private static string Item(IGameFiles files, int number) => Content.Records.ItemDatabase.Parse(files.Read("D6ITEM.DAT")).Records[number - 1].Name;

    // the save with a rules record of the preset and an extras record naming the mods (as 1.0 and 1.1 write them)
    private static byte[] Marked(byte[] save, RulePreset preset, params ModMark[] marks)
    {
        var file = SaveFile.Parse(save);
        file.Gap = SaveGap.Join(RulesRecord.Write(preset), ExtrasRecord.Write(null, marks));
        return file.Bytes();
    }

    // the plain game folder, the folder with the converted pack installed, and the fixture save
    private static (IGameFiles Plain, ModdedGameFiles Modded, byte[] Save)? Folders()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", LongPlay));
        if (game is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: ModPackGameTests needs the game folder and fixtures/{LongPlay}");
            return null;
        }
        if (TestSettings.LudmeisterModFolder(game) is not { } mod)
        {
            Console.WriteLine("NOT RUN: ModPackGameTests needs Ludmeister's mod");
            return null;
        }
        var plain = new FolderGameFiles(game);
        var problems = new List<string>();
        var values = ModShelf.ConvertLudmeister(Reader(game), Reader(mod), problems)!;
        var (id, version, name) = ModShelf.Ludmeister;
        var installed = ModShelf.Read(id, version, name, values, problems);
        Assert.Empty(problems);
        return (plain, ModdedGameFiles.Over(plain, new ModShelf([installed!], new Dictionary<string, string>())), File.ReadAllBytes(path));
    }

    private static Func<string, byte[]?> Reader(string folder) => name =>
        Directory.EnumerateFiles(folder).FirstOrDefault(p => string.Equals(Path.GetFileName(p), name, StringComparison.OrdinalIgnoreCase)) is { } file
            ? File.ReadAllBytes(file) : null;
}

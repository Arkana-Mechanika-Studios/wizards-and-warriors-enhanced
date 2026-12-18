using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Mods;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// Look mods: a mod of pictures only plays over every game the settings tick it for, a loaded save that never named it
/// included, and no save names it, so a save of it loads without it and asks for nothing; a save of 1.1.0 that names one plays it where it is installed and
/// its next save drops the mark; a data mod keeps the rule that the save's mods win; and the frames of a walk are the same with and without a look mod (it
/// changes no hash). Needs the game copy and the fixture save.
/// </summary>
// new: tests InstalledMod.IsLook, ModsAtLoad's look mods and ProgramFlow's
public sealed class LookModTests
{
    private const string LongPlay = "lastparty-game00.sav";
    private const short InViewX = 320, InViewY = 200;

    // a mod of a portrait and the shadow, and a mod that renames an item
    private static readonly InstalledMod Look = ModShelf.Read("portraits", "1.0", "Fixed portraits", [], [],
        [("textures/portrait/PCHEAD00.BMP", () => TestBmp.Rgb(1, 1, [1, 2, 3])), ("textures/shadow00.png", () => TestPng.Rgba(1, 1, [0, 0, 0, 128]))])!;
    private static readonly InstalledMod Gems = ModShelf.Read("gems", "1.0", "Gem names", [("data/items.json", "items/164/name", "Yellow Gem")], [])!;

    [Fact]
    public void AModOfPicturesOnlyIsALookModAndADataModIsNot()
    {
        Assert.True(Look.IsLook);
        Assert.False(Gems.IsLook);
        Assert.False(ModShelf.Read("model", "1", "Model", [], [], [("models/monster/viper.mdl", () => [1])])!.IsLook);   // the rules read a model
    }

    /// <summary>The looks of the ticked mods (ModShelf.Looks, what every screen draws with, a game or none) are the look mods among them, in order; no data mod.</summary>
    [Fact]
    public void TheLooksOfTheTickedModsAreTheLookModsOnly()
    {
        var shelf = new ModShelf([Gems, Look], new Dictionary<string, string>());
        Assert.Equal(["portraits"], shelf.Looks(["gems", "missing", "portraits"]).Select(m => m.Id));
        Assert.Empty(shelf.Looks(["gems"]));
        Assert.Empty(shelf.Looks([]));
    }

    [Fact]
    public void ATickedLookModPlaysOverALoadedSaveThatNeverNamedItAndNoSaveNamesIt()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        // the settings tick the look mod and the data mod; the save names neither: the look mod plays, the data mod does not (the save's mods win)
        var flow = Flow(f.Files, "portraits", "gems");
        flow.StartFromSave(Marked(f.Save, RulePreset.Fixed));
        var walk = flow.Walk!;
        Assert.Equal(["portraits"], walk.Files!.Played.Select(m => m.Id));
        Assert.NotNull(walk.Files.Picture("portrait/pchead00"));
        Assert.Equal("Fixed", walk.RulesLine);
        Assert.Null(walk.TakeRulesNotice());
        Assert.Equal(["portraits"], flow.Walk!.Home!.Files.Played.Select(m => m.Id));
        // saved, the game names no mod: loaded where the look mod is not installed it plays without it and says nothing
        var saved = walk.SaveFileNow("look", "");
        Assert.Equal("Fixed", WalkGame.RulesOfSave(saved));
        var away = new WalkGame(LevelLoader.LoadSave(saved, f.Plain));
        Assert.Equal("Fixed", away.RulesLine);
        Assert.Null(away.TakeRulesNotice());
        // a save that names the data mod plays it, with the look mod over it
        var named = Flow(f.Files, "portraits");
        named.StartFromSave(Marked(f.Save, RulePreset.Fixed, new ModMark("gems", "1.0")));
        Assert.Equal(["gems", "portraits"], named.Walk!.Files!.Played.Select(m => m.Id));
        Assert.Equal("Fixed + gems 1.0", WalkGame.RulesOfSave(named.Walk.SaveFileNow("both", "")));
    }

    [Fact]
    public void ANewGameOfALookModDoesNotNameIt()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var flow = Flow(f.Files, "portraits", "gems");
        flow.BeginNewGame(atHub: true);
        Assert.Equal(["portraits", "gems"], flow.NewGame!.Town.Files.Played.Select(m => m.Id));
        Assert.Equal("Fixed + Gem names", flow.NewGame.Rules().ToString());
    }

    /// <summary>A save of 1.1.0 or 1.1.1 that names a look mod: it plays where installed, ticked or not; the next save no longer names it.</summary>
    [Fact]
    public void AnOlderSaveNamingALookModPlaysItAndItsNextSaveDropsTheMark()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(Marked(f.Save, RulePreset.Classic, new ModMark("portraits", "0.9")), f.Files));
        Assert.Equal(["portraits"], walk.Files!.Played.Select(m => m.Id));
        Assert.Equal("Classic", walk.RulesLine);
        Assert.Null(walk.TakeRulesNotice());
        Assert.Equal("Classic", WalkGame.RulesOfSave(walk.SaveFileNow("again", "")));
        // where it is not installed the mark is kept, as any mod's (nothing tells it is a look mod)
        var away = new WalkGame(LevelLoader.LoadSave(Marked(f.Save, RulePreset.Classic, new ModMark("portraits", "0.9")), f.Plain));
        Assert.Equal("Classic + portraits 0.9", WalkGame.RulesOfSave(away.SaveFileNow("away", "")));
    }

    /// <summary>A ticked look mod that brings a picture a save's mod brings with other bytes clashes as two mods do: the save does not load, the message names both.</summary>
    [Fact]
    public void ALookModThatClashesWithASavesModStopsTheLoad()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var other = ModShelf.Read("hd", "1.0", "HD set", [("data/items.json", "items/165/name", "Red Gem")], [], [("textures/shadow00.png", () => TestPng.Rgba(1, 1, [9, 9, 9, 255]))])!;
        var files = ModdedGameFiles.Over(f.Plain, new ModShelf([Look, other], new Dictionary<string, string>()));
        var flow = Flow(files, "portraits");
        var refused = Assert.Throws<Content.ContentFormatException>(() => flow.StartFromSave(Marked(f.Save, RulePreset.Fixed, new ModMark("hd", "1.0"))));
        Assert.Equal("This game's mods cannot be played together: HD set and Fixed portraits both change textures/shadow00.png.", refused.Message);
    }

    /// <summary>The frames of a walk (their hashes: the state, the scene, the camera) are the same with a look mod played and without: it changes only pictures.</summary>
    [Fact]
    public void ALookModChangesNoHash()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var save = Marked(f.Save, RulePreset.Fixed);
        var with = Flow(f.Files, "portraits");
        with.StartFromSave(save);
        var without = Flow(f.Files);
        without.StartFromSave(save);
        Assert.Single(with.Walk!.Files!.Played);
        Assert.Equal(Hashes(without.Walk!), Hashes(with.Walk));
    }

    // the hashes of 60 frames of a walk turning its camera
    private static List<ulong> Hashes(WalkGame game)
    {
        var hashes = new List<ulong>();
        for (uint n = 0; n < 60; n++)
        {
            hashes.Add(FrameHasher.Hash(game.Frame(new FrameInput(n, WalkScript.FrameMs, 0, InViewX, InViewY, -1) { MouseMoveX = 7, MouseMoveY = 2 })));
        }
        return hashes;
    }

    // the program over the files with the settings' mods ticked, its clock fixed
    private static ProgramFlow Flow(IGameFiles files, params string[] mods) =>
        new(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 12, 10, 0, 0)), () => 17, null)
        {
            Settings = new Menus.GameSettings { Packs = new Menus.PackSettings { Mods = mods } },
        };

    // the save with a rules record of the preset and an extras record naming the mods (as 1.1 writes them)
    private static byte[] Marked(byte[] save, RulePreset preset, params ModMark[] marks)
    {
        var file = SaveFile.Parse(save);
        file.Gap = SaveGap.Join(RulesRecord.Write(preset), ExtrasRecord.Write(null, marks));
        return file.Bytes();
    }

    // the plain game folder, the folder with both mods installed, and the fixture save
    private static (IGameFiles Plain, ModdedGameFiles Files, byte[] Save)? Folders()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", LongPlay));
        if (game is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: LookModTests needs the game folder and fixtures/{LongPlay}");
            return null;
        }
        var plain = new FolderGameFiles(game);
        return (plain, ModdedGameFiles.Over(plain, new ModShelf([Look, Gems], new Dictionary<string, string>())), File.ReadAllBytes(path));
    }
}

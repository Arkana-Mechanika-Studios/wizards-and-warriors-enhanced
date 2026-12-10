using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A game folder patched with Ludmeister's mod v1.1 (the game copy with the mod's four files over it, read through an overlay, nothing copied): a new game and an
/// original save play the mod; the walk's rules objects get it; a save made there carries the mod's mark and keeps the mod in a plain folder, with a notice; a
/// game saved without the mod keeps none in the mod's folder, with a notice. Needs the game copy, the fixture and the mod's files (NOT RUN without the mod's).
/// </summary>
// new: tests NewGame.FolderMod, LevelLoader's settle (SavedMods), WalkGame's notice and WalkSave's mark
public sealed class LudmeisterFolderTests
{
    private const string LongPlay = "lastparty-game00.sav";

    // the game folder with the mod's files in place of the game's (the mod's readme: copy them over)
    private sealed class Patched(IGameFiles game, string mod) : IGameFiles
    {
        private static readonly string[] ModFiles = ["deep6.exe", "D6ITEM.DAT", "D6MONS.DAT", "D6TRLIST.DAT"];

        public bool Exists(string path) => game.Exists(path);

        public byte[] Read(string path) =>
            ModFiles.FirstOrDefault(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase)) is { } file
                ? File.ReadAllBytes(Directory.EnumerateFiles(mod).First(p => string.Equals(Path.GetFileName(p), file, StringComparison.OrdinalIgnoreCase)))
                : game.Read(path);
    }

    [Fact]
    public void TheModsFolderGivesNewGamesAndOriginalSavesTheMod()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        Assert.Same(GameMods.Ludmeister, NewGame.FolderMod(f.Mod));
        Assert.Null(NewGame.FolderMod(f.Plain));
        var walk = new WalkGame(LevelLoader.LoadSave(f.Save, f.Mod));
        Assert.Same(GameMods.Ludmeister, walk.Rules.Mod);
        Assert.Equal("Classic + Ludmeister mod v1.1", walk.RulesLine);
        Assert.True(walk.World.Encounters.GameRules.IsOn(RuleSwitches.ModSpawnRatesStepUp));
        Assert.Null(walk.TakeRulesNotice());
        // saved there, the game names the mod; loaded in the plain folder it keeps the mod, and says so once
        var saved = walk.SaveFileNow("mod", "");
        Assert.Same(GameMods.Ludmeister, SavedMods.RulesOf(saved).Mod);
        Assert.Equal("Classic + Ludmeister mod v1.1", WalkGame.RulesOfSave(saved));
        var away = new WalkGame(LevelLoader.LoadSave(saved, f.Plain));
        Assert.Same(GameMods.Ludmeister, away.Rules.Mod);
        Assert.StartsWith("This game was started with Ludmeister mod v1.1", away.TakeRulesNotice());
        Assert.Null(away.TakeRulesNotice());
        // back in the mod's folder: nothing to tell
        Assert.Null(new WalkGame(LevelLoader.LoadSave(saved, f.Mod)).TakeRulesNotice());
    }

    [Fact]
    public void AGameStartedWithoutTheModKeepsItsRulesInTheModsFolder()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        var file = SaveFile.Parse(f.Save);
        file.Gap = RulesRecord.Write(RulePreset.Fixed);
        var walk = new WalkGame(LevelLoader.LoadSave(file.Bytes(), f.Mod));
        Assert.Same(GameRules.Fixed, walk.Rules);
        Assert.False(walk.World.Encounters.GameRules.IsOn(RuleSwitches.ModSpawnRatesStepUp));
        Assert.StartsWith("This game was started without Ludmeister mod v1.1", walk.TakeRulesNotice());
    }

    private static (IGameFiles Plain, IGameFiles Mod, byte[] Save)? Folders()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", LongPlay));
        if (game is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: LudmeisterFolderTests needs the game folder and fixtures/{LongPlay}");
            return null;
        }
        if (TestSettings.LudmeisterModFolder(game) is not { } mod)
        {
            Console.WriteLine("NOT RUN: LudmeisterFolderTests needs Ludmeister's mod");
            return null;
        }
        var plain = new FolderGameFiles(game);
        return (plain, new Patched(plain, mod), File.ReadAllBytes(path));
    }
}

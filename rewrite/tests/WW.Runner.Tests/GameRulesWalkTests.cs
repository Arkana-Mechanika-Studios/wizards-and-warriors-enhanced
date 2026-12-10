using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Replay;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The rules belong to the saved game: a save's record is the walk's rules, reaches the traps and is written back; an original
/// save plays Classic and stays without a record; an unreadable record plays Classic and says so once; "Rules for this game" keeps a copy, saves as a new slot
/// and goes on with the other rules; a new game takes the settings' rules; a replay of the original's recording plays Classic whatever its start says.
/// </summary>
// new: tests the walk's half of the rules (WalkGame.Rules.cs, LevelLoader, WalkSave, ProgramFlow, SessionReplay)
public sealed class GameRulesWalkTests
{
    private const string LongPlay = "lastparty-game00.sav";

    [Fact]
    public void AnOriginalSavePlaysClassicAndIsSavedWithoutARecord()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(fixture.Bytes, fixture.Files));
        Assert.Same(GameRules.Classic, walk.Rules);
        Assert.Same(GameRules.Classic, walk.World.Items.Rules.GameRules);
        Assert.Null(walk.TakeRulesNotice());
        Assert.Empty(SaveFile.Parse(walk.SaveFileNow("classic", "")).Gap);
    }

    [Fact]
    public void ASavesRecordIsTheWalksRulesAndIsWrittenBack()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(WithRules(fixture.Bytes, RulePreset.Fixed), fixture.Files));
        Assert.Equal(GameRules.Fixed, walk.Rules);
        Assert.True(walk.World.Items.Rules.GameRules.IsOn(RuleSwitches.TrapKindTwoByLevel));
        var saved = RulesRecord.OfSave(walk.SaveFileNow("fixed", ""));
        Assert.Null(saved.Problem);
        Assert.Equal(GameRules.Fixed, saved.Rules);
    }

    [Fact]
    public void AnUnreadableRecordPlaysClassicAndSaysSoOnce()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var file = SaveFile.Parse(fixture.Bytes);
        file.Gap = RulesRecord.Write(RulePreset.Fixed);
        file.Gap[^1] ^= 0xFF;                                       // the check no longer matches
        var walk = new WalkGame(LevelLoader.LoadSave(file.Bytes(), fixture.Files));
        Assert.Same(GameRules.Classic, walk.Rules);
        Assert.Contains("plays Classic", walk.TakeRulesNotice());
        Assert.Null(walk.TakeRulesNotice());
    }

    [Fact]
    public void RulesForThisGameKeepsACopySavesANewSlotAndGoesOnWithTheOtherRules()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var folder = new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = fixture.Bytes }, new DateTime(2026, 12, 8, 15, 30, 0));
        var walk = new WalkGame(LevelLoader.LoadSave(fixture.Bytes, fixture.Files)) { SaveFolder = folder };
        if (walk.RulesRefusal() is { } refusal)
        {
            Assert.Fail("the long play's save can switch its rules: " + refusal);
        }
        var line = walk.SwitchRules(RulePreset.Fixed);
        Assert.Contains("slot 2", line);
        Assert.Equal(RulePreset.Fixed, walk.Rules.Preset);
        Assert.True(walk.World.Items.Rules.GameRules.IsOn(RuleSwitches.TrapKindTwoByLevel));
        // the copy is the game as it was (Classic: no record); the new slot is the same game with the Fixed record and its description marked
        var copy = folder.ReadFile($"{WalkGame.RulesCopies}/20261208-153000-classic.sav");
        Assert.NotNull(copy);
        Assert.Empty(SaveFile.Parse(copy).Gap);
        var slot = Assert.Single(folder.Written).Value;
        Assert.Equal(RulePreset.Fixed, RulesRecord.OfSave(slot).Rules.Preset);
        Assert.EndsWith("(Fixed)", SaveSlotReader.Read(slot)!.Description);
        Assert.Equal(fixture.Bytes, folder.Read(0));                // the save it was loaded from is untouched
        // and back: the game switched to Classic again is saved without a record
        walk.SwitchRules(RulePreset.Classic);
        Assert.Equal(RulePreset.Classic, walk.Rules.Preset);
        Assert.Empty(SaveFile.Parse(folder.Read(2)!).Gap);
    }

    [Fact]
    public void RulesForThisGameIsRefusedWithoutAFolderOrAFreeSlot()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(fixture.Bytes, fixture.Files));
        Assert.Contains("no save folder", walk.RulesRefusal());
        Assert.Contains("no save folder", walk.SwitchRules(RulePreset.Fixed));
        var full = new MemorySaveFolder(Enumerable.Range(0, MenuLoadScreen.Slots).ToDictionary(s => s, _ => fixture.Bytes), DateTime.Now);
        walk.SaveFolder = full;
        Assert.Contains("Every save slot", walk.RulesRefusal());
        Assert.Same(GameRules.Classic, walk.Rules);
        // a creature (not an NPC) after a member: a fight
        walk.SaveFolder = new MemorySaveFolder(new Dictionary<int, byte[]>(), DateTime.Now);
        Assert.Null(walk.RulesRefusal());
        var world = walk.World;
        var foe = Enumerable.Range(Core.Characters.Party.Size, world.Creatures.Count - Core.Characters.Party.Size)
            .First(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Species: 0 } c && (c.AiFlags & Core.Creatures.CreatureFlags.Pacifist) == 0);
        world.Creatures[foe].Target = world.World.Party[0];
        Assert.Contains("Not in a fight", walk.RulesRefusal());
    }

    [Fact]
    public void ANewGameTakesTheSettingsRulesAndAScriptedRunPlaysClassic()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: GameRulesWalkTests needs the game folder");
            return;
        }
        var files = new FolderGameFiles(game);
        GameRules RulesOf(GameSettings settings)
        {
            var flow = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), DateTime.Now), () => 1, null) { Settings = settings };
            flow.BeginNewGame(atHub: false);
            return flow.NewGame!.Rules();
        }
        Assert.Equal(RulePreset.Fixed, RulesOf(new GameSettings()).Preset);
        Assert.Equal(RulePreset.Classic, RulesOf(new GameSettings { Rules = "classic" }).Preset);
        Assert.Equal(RulePreset.Classic, RulesOf(new GameSettings().ForScriptedRun()).Preset);
    }

    [Fact]
    public void AReplayOfTheOriginalsRecordingPlaysClassicWhateverItsStartSays()
    {
        if (SessionReplayTests.Load() is not { } loaded)
        {
            return;
        }
        var start = loaded.Start with { Game = loaded.Start.Game with { GameRules = GameRules.Fixed } };
        var replay = new SessionReplay(loaded.Session, loaded.Save, start, null);
        replay.Run(1, stopWhenAllDiffer: false);
        Assert.Same(GameRules.Classic, replay.Game.World.GameRules);
        Assert.Same(GameRules.Classic, replay.Game.World.Items.Rules.GameRules);
    }

    // the long play's save with a record of the rules
    private static byte[] WithRules(byte[] bytes, RulePreset preset)
    {
        var file = SaveFile.Parse(bytes);
        file.Gap = RulesRecord.Write(preset);
        return file.Bytes();
    }

    private static (byte[] Bytes, FolderGameFiles Files)? Fixture()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", LongPlay));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: GameRulesWalkTests needs the game folder and fixtures/{LongPlay}");
            return null;
        }
        return (File.ReadAllBytes(path), new FolderGameFiles(folder));
    }
}

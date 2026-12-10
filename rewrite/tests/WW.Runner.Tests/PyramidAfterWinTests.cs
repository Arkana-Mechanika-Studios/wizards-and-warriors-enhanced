using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// H-11: the patched game disarms the Pyramid of Cet's teleporter (trigger 89, bound area 52) when level 12's segment is read after the
/// game is won (world state 12,73 or 12,80 is 1); SegRead_EventData_. The fixture lastparty-game00 is a save on level 12, the game not won.
/// </summary>
public sealed class PyramidAfterWinTests
{
    private const int Trigger = 89, Area = 52, WonA = 0xC49, WonB = 0xC50;

    private static SaveGame? Fixture(out string? game)
    {
        game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save100)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture saves");
            return null;
        }
        return SaveGameReader.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(save100)!, "lastparty-game00.sav")));
    }

    private static (byte Trigger, byte Area) Arming(SaveGame save, string game, int wonState, GameRules rules)
    {
        var states = save.WorldStates.ToArray();
        if (wonState >= 0)
        {
            states[wonState] = 1;
        }
        var events = LevelLoader.Load(save with { WorldStates = states, GameRules = rules }, new FolderGameFiles(game)).Game.Events!;
        return (events.Triggers[Trigger].Armed, events.BoundAreas[Area].Armed);
    }

    [Fact]
    public void TheTeleporterIsDisarmedOnLevel12AfterTheWinInBothModes()
    {
        if (Fixture(out var game) is not { } save)
        {
            return;
        }
        Assert.Equal(12, save.Spoke);
        var before = Arming(save, game!, -1, GameRules.Classic);
        Assert.True(before.Trigger != 0 && before.Area != 0, $"the fixture's teleporter is not armed: {before}");
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            Assert.Equal(((byte)0, (byte)0), Arming(save, game!, WonA, rules));
            Assert.Equal(((byte)0, (byte)0), Arming(save, game!, WonB, rules));
        }
        // the switch alone decides: off, the save's arming stays
        Assert.Equal(before, Arming(save, game!, WonA, GameRules.Classic.With(RuleSwitches.PyramidTeleporterAfterWin, false)));
    }
}

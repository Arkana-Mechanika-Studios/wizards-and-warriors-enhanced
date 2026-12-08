using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Menus;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The options' fight speed reaches the walk's clock (GameOptions_Update_ sets g_CFGPhaseClock and the running clock), and the fight clock's key
/// (the original's t, Cmd_TogglePhaseClock_) switches turn-based and the options' real time. A walk given no options keeps the walk's own real time (DIVERGENCE).
/// </summary>
public sealed class FightClockTests
{
    private const int TurnBasedClock = 1000, WalkClock = 100, SpeedFive = 5, SpeedFiveClock = 550;

    [Fact]
    public void TheFightSpeedSetsTheClockAndTheKeySwitchesItTurnBasedAndBack()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var time = game.World.Time;
        Assert.Equal((false, WalkClock, WalkClock), (time.TurnBased, time.PhaseClock, time.OptionsClock));

        new GameSettings { Gameplay = new GameplaySettings { FightSpeed = SpeedFive } }.ApplyTo(game);
        time = game.World.Time;
        Assert.Equal((false, SpeedFiveClock, SpeedFiveClock), (time.TurnBased, time.PhaseClock, time.OptionsClock));
        Assert.Equal((float)SpeedFiveClock * SpeedFiveClock, time.PhaseMultiplier);
        Assert.Equal(time.PhaseMultiplier, game.World.Fight.Rules.PhaseMultiplier);

        // out of a fight a frame passes the multiplier times 1e-4 times its milliseconds (MonsterUpdate_): 302,500 x 1e-4 x 33 ms = 998
        uint n = 0;
        game.Frame(WalkScript.For(n++, [], null, idle: true));
        Assert.Equal(998, time.RampUpSubtract);

        // the key: turn-based (the clock 1,000, the multiplier 1,000,000), and back to the options' speed
        game.Frame(WalkScript.For(n, [], null, idle: true, fightClockAt: [n]));
        n++;
        Assert.Equal((true, TurnBasedClock, 1_000_000f), (time.TurnBased, time.PhaseClock, time.PhaseMultiplier));
        Assert.Equal(time.PhaseMultiplier, game.World.Fight.Rules.PhaseMultiplier);
        game.Frame(WalkScript.For(n, [], null, idle: true, fightClockAt: [n]));
        Assert.Equal((false, SpeedFiveClock, (float)SpeedFiveClock * SpeedFiveClock), (time.TurnBased, time.PhaseClock, time.PhaseMultiplier));
    }

    [Fact]
    public void TheFightClockIsOnTAndTheDisarmingKeyOnX()
    {
        var keys = new KeySettings();
        Assert.Equal(["T"], keys.KeysOf("FightClock"));
        Assert.Equal(["X"], keys.KeysOf("Disarm"));
        // a map saved before the fight clock had the disarming key on T: the fight clock's default is taken, less the key another action has
        var old = new GameSettings { Keys = new KeySettings { Map = KeySettings.Defaults.Where(k => k.Key != "FightClock").ToDictionary(k => k.Key, k => k.Key == "Disarm" ? (IReadOnlyList<string>)["T"] : k.Value) } }
            .Validated(out var problems);
        Assert.Equal(["T"], old.Keys.KeysOf("Disarm"));
        Assert.Empty(old.Keys.KeysOf("FightClock"));
        Assert.Contains(problems, p => p.Contains("FightClock", StringComparison.Ordinal));
    }

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (game is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the fight clock's walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }

}

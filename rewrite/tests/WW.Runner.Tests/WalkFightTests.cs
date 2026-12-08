using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Fight;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The fight in the walk, from the fixture save (spoke 0): the fight's data loaded from the save and the game's files, a Giant Tree Spider (creature
/// 62) that bites a member set down next to it, and the party killing it after the fight key and clicks on it. It proves the C# fight runs in the walk with the walk's
/// stand-ins; it does not prove a match with the original's frames.
/// </summary>
public sealed class WalkFightTests
{
    private const int FrameMs = 33;
    private const int Spider = 62, SpiderHitPoints = 33, Bite = 120, Claw = 125;
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const short FullHitPoints = 9999;      // the fixture's party is a test party
    private const short DeadState = 3;
    private const ushort DyingAction = 7;
    private const uint CreatureTag = 0x20000000;

    private static string? SavePath(string? game)
    {
        var save = Environment.GetEnvironmentVariable("WW_SAVE_FILE");
        return !string.IsNullOrEmpty(save) ? save : string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
    }

    private static (SaveGame Save, WalkStart Start)? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = SavePath(game);
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        var parsed = SaveGameReader.Parse(File.ReadAllBytes(save));
        return (parsed, LevelLoader.Load(parsed, new FolderGameFiles(game)).WithoutSavedReadyModes());
    }

    // the party set down a little south of the spider, facing it
    private static WalkGame NextToTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f]));

    /// <summary>The save's fight data: each member's sheet and man record, the creatures' fight words, the item kinds, the type records' fight fields and the bodies' sequences.</summary>
    [Fact]
    public void TheFightsDataIsLoaded()
    {
        if (Load() is not var (save, start))
        {
            return;
        }
        foreach (var m in save.Members)
        {
            Assert.NotNull(m.Sheet);
            Assert.NotNull(m.Man?.Fight);
            Assert.Equal(m.Sheet!.HitPoints, m.Man!.HitPoints);              // the sheet and the man record agree on a saved member
            Assert.Equal(PartyMemberSlots, m.Sheet.Items.Count);
        }
        Assert.All(save.Segment!.Creatures, c => Assert.NotNull(c.FightWords));
        Assert.Equal(1000, start.Game.ItemKinds.Count);
        var game = new WalkGame(start);
        var spider = game.World.Creatures[Spider];
        Assert.Equal(SpiderHitPoints, spider.HitPoints);
        Assert.True(spider.Accuracy > 0 && spider.WeaponReach > 0, "the spider has no fight scores");
        Assert.True(spider.Type!.Level > 0, "the spider's type has no level");
        Assert.True(game.World.World.CreatureObjects[Spider].Sequences[Bite].Last > 0, "the spider's model has no bite");
        var member = game.World.Creatures[0];
        Assert.Equal(FullHitPoints, member.HitPoints);
        Assert.Equal(save.Members[0].Character.Abilities[0], member.Strength);
    }

    private const int PartyMemberSlots = Core.Characters.PartyMember.ItemCount;

    /// <summary>The spider, awake and next to member 0, bites and claws it: the blows land and its hit points go down.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ACreatureNextToThePartyAttacksIt()
    {
        if (Load() is not var (_, start))
        {
            return;
        }
        var game = NextToTheSpider(start);
        var sequences = new HashSet<short>();
        for (var n = 0; n < 900; n++)
        {
            game.Frame(new FrameInput((uint)n, FrameMs, 0, 0, 0, -1));
            sequences.Add(game.World.Creatures[Spider].AnimSeq);
        }
        Assert.Contains(game.World.Log.Reports, r => r.Line == FightLine.Attack && r.Mon == Spider);
        Assert.True(sequences.Contains(Bite) || sequences.Contains(Claw), "the spider never played its bite or claw");
        Assert.True(game.World.Creatures[0].HitPoints < FullHitPoints, "member 0 was not hurt");
    }

    /// <summary>The fight key and a click on the spider every second: the steered member's blows land and, in time, the spider dies and lies down.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ThePartyKillsACreature()
    {
        if (Load() is not var (_, start))
        {
            return;
        }
        var game = NextToTheSpider(start);
        var pick = Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == (CreatureTag | Spider));
        var died = -1;
        // 12,000 frames (was 7,000): the NPCs' stock is rolled at the start from the game's random (LoadNPC_'s LoadNPCInventory_), so the fight's draws
        // come later in the sequence; with them the spider dies at frame 9,095
        for (var n = 0; n < 12000 && died < 0; n++)
        {
            // the fight's mode ball at frame 10 (was the fight key)
            var buttons = n > 10 && n % 30 == 0 ? WalkButtons.Use : WalkButtons.None;
            game.Frame(n == 10 ? InterfaceClicks.Ball((uint)n, FrameMs, InterfaceClicks.Fight)
                : InterfaceClicks.Keeping(game, start.Game.Steered, new FrameInput((uint)n, FrameMs, (ushort)buttons, 0, 0, buttons == WalkButtons.Use ? pick : -1)));
            died = game.World.Creatures[Spider].DeathState == DeadState ? n : -1;
        }
        Assert.True(died > 0, "the spider did not die in 12,000 frames");
        Assert.True(game.World.Creatures[Spider].HitPoints <= 0);
        Assert.Equal(DyingAction, game.World.Creatures[Spider].Action);
        Assert.Contains(game.World.Log.Reports, r => r.Line == FightLine.Attack && r.Mon == start.Game.Steered && r.Target == Spider);
    }

    /// <summary>Without the fight key a click on the spider orders nothing: the party's blows need the fight ready mode.</summary>
    [Fact]
    public void AClickWithoutTheFightKeyOrdersNoBlow()
    {
        if (Load() is not var (_, start))
        {
            return;
        }
        var game = NextToTheSpider(start);
        var pick = Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == (CreatureTag | Spider));
        game.Frame(new FrameInput(0, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));
        Assert.All(game.World.Motion.ActionQueue, q => Assert.Equal(-1, q.Action));
        game.Frame(InterfaceClicks.Ball(1, FrameMs, InterfaceClicks.Fight));
        game.Frame(new FrameInput(2, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));
        var steered = start.Game.Steered;
        Assert.Equal(0x15, game.World.Motion.ActionQueue[steered].Action);
        Assert.Equal(Spider, game.World.Motion.ActionQueue[steered].Target);
    }
}

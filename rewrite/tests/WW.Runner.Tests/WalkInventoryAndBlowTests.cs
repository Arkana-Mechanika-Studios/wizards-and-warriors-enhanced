using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Items;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save:
/// - the party carries the save's items, and the events ask the inventory;
/// - a locked switch opens only with its key readied (a built lock: spoke 0 has no keyed switch and the party no key);
/// - the steered member is walked to the Giant Tree Spider and strikes it: out of reach the blow misses, in reach it lands. In the original, too, a fight click gives
///   no order to close in.
/// Positions, hit points and lines are read from the C# state; no game text is written here.
/// </summary>
// new: replaces nothing in the original; the walk's check of WalkInventory, the readied slot and the fight in reach
public sealed class WalkInventoryAndBlowTests
{
    private const int FrameMs = 33, Spider = 62, Gold = 50;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, OutOfReach = 2500f;
    private const uint CreatureTag = 0x20000000;

    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    // a frame of the test's input; with keep, the player keeps the steering on that member through a fight (InterfaceClicks.Keeping)
    private static void Frame(WalkGame game, ref uint n, WalkButtons buttons = WalkButtons.None, int pick = -1, int keep = -1) =>
        game.Frame(InterfaceClicks.Keeping(game, keep, new FrameInput(n++, FrameMs, (ushort)buttons, 0, 0, pick)));

    /// <summary>Each member's pack is the save's: the inventory finds the gold in slot 0 (PCHaveItem_), and the events' item test asks the same.</summary>
    [Fact]
    public void ThePartyCarriesTheSavesItems()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var inventory = game.World.Inventory;
        foreach (var slot in game.World.World.Party)
        {
            // the save's pack, filled into a copy of the start's record as the game fills its own (StartingFighter.Restore); the start's record stays empty
            var m = start.Game.Members.Single(m => m.Slot == slot);
            var record = WW.Core.Composition.StartCopy.Member(m.Record);
            m.Fight!.Restore(new WW.Core.Physics.Creature(), record);
            var saved = record.Items;
            Assert.Equal(saved.Select(i => i.Id), inventory.Members[slot]!.Items.Select(i => i.Id));
            Assert.Equal(Array.FindIndex(saved, i => i.Id == Gold), inventory.Find(slot, Gold));
            Assert.Equal(inventory.Find(slot, Gold), game.World.Events!.MemberHasItem(slot, Gold));
            Assert.Equal(-1, game.World.Events.MemberHasItem(slot, 999));
        }
    }

    /// <summary>
    /// A built lock on gate switch 5 (BSP 6's entity 1): without a readied item the member says "nothing in hand" and the switch stays off; with the gold readied it
    /// says "wrong item"; given the key, which the item key readies, it says "fits" and the switch turns on (SwitchItemOK_ through KeyRules, the slot NetMsg_HITSW_
    /// sends in the use-item ready mode).
    /// </summary>
    [Fact]
    public void ALockedSwitchOpensWithItsKeyReadied()
    {
        if (Load() is not { Game.Events: { } loaded } start)
        {
            return;
        }
        const int Switch = 5, Bsp = 6, Entity = 1;
        var steered = start.Game.Steered;
        var probe = new WalkGame(start);
        // the key is an item the member can use (the use list readies those only): the first usable kind not restricted to it, not gold, not carried
        var member = probe.World.Inventory.Members[steered]!;
        var Key = Enumerable.Range(1, start.Game.ItemKinds.Count - 1).First(k => start.Game.ItemKinds[k].UseKind > 0 && start.Game.ItemKinds[k].Category != WW.Core.Fight.ItemKind.Gold
            && probe.World.Inventory.Equipment.Restricted(member, k) < 1 && WW.Core.Items.Inventory.Find(member, k) < 0
            && WW.Core.Items.Inventory.FindWorn(member, k) < 0 && !member.Items.Any(i => i.Id == k));
        loaded.Switches[Switch].KeyItem = (short)Key;
        var game = new WalkGame(start);
        var doors = game.World.Events!.Doors[Bsp];
        var pick = ScenePick.BspModel(Bsp, doors.Entities[doors.Lookup[Entity]].Model);
        var w = game.World.Events.World;
        var talked = game.World.Inventory.Talked;
        uint n = 0;
        Frame(game, ref n);
        Frame(game, ref n, WalkButtons.Use, pick);
        Assert.Equal(0, w.Switches[Switch].On);
        Assert.Equal((steered, KeyTalk.NothingInHand), talked[^1]);
        // the use's mode ball readies the use list's first item (was the item key: the first carried item); not the key: the wrong item, or none
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Use));
        Assert.Equal(WalkClicks.UseItemReadyMode, game.World.ReadyModes[steered]);
        var first = game.World.ReadyData[steered];
        Frame(game, ref n, WalkButtons.Use, pick);
        Assert.Equal(0, w.Switches[Switch].On);
        Assert.Equal((steered, first < 0 ? KeyTalk.NothingInHand : KeyTalk.WrongItem), talked[^1]);
        // given the key, the use's mode ball again (the hit put the member back in the fight's mode), then the dialog window's lower scroll button steps the use
        // list until the key is readied
        var inventory = game.World.Inventory;
        var keySlot = inventory.Inventory.GiveNew(inventory.Members[steered]!, Key);
        Assert.True(keySlot >= 0);
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Use));
        while (game.World.ReadyData[steered] != keySlot)
        {
            game.Frame(InterfaceClicks.NextInList(n++, FrameMs));
            Assert.True(n < 200, "the use list never readied the key");
        }
        Assert.Equal(game.World.ReadyData[steered], inventory.Find(steered, Key));
        Frame(game, ref n, WalkButtons.Use, pick);
        Assert.Equal(1, w.Switches[Switch].On);
        Assert.Equal((steered, KeyTalk.Fits), talked[^1]);
        Assert.NotEqual(string.Empty, game.LastOverlay.Members.Single(m => m.Steered).ReadiedItem);
    }

    /// <summary>
    /// The fight in reach: set down 2,500 units from the spider, in the fight mode, a click begins a blow that does not reach (the spider's hit points stay); the
    /// steered member is then walked towards it with the forward key until its weapon reaches (WeaponChoice.Reaches over the C# positions), and the clicks land
    /// blows: the spider's hit points fall, and the lines name the member.
    /// </summary>
    [Fact]
    public void TheSteeredMemberWalksToTheSpiderAndStrikes()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + OutOfReach, TowardsTheSpider]));
        var steered = start.Game.Steered;
        var creatures = game.World.Creatures;
        // the game's own record (a game works on copies of the start's records)
        var member = game.World.Inventory.Members[steered]!;
        var pick = Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == (CreatureTag | Spider));
        var name = start.Game.Texts!.MemberNames[steered]!;
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        Assert.Equal(WalkClicks.FightReadyMode, game.World.ReadyModes[steered]);
        bool Reaches() => game.World.Deeds.Weapons.Reaches(steered, Spider, member.Items[member.Ready[0]].Id);
        var startPlace = creatures[steered].Position;
        // out of reach: the blow begins and misses
        Assert.False(Reaches());
        var hp = creatures[Spider].HitPoints;
        Frame(game, ref n, WalkButtons.Use, pick, keep: steered);
        for (var i = 0; i < 90; i++)
        {
            Frame(game, ref n, keep: steered);
        }
        Assert.Equal(hp, creatures[Spider].HitPoints);
        Assert.Contains(game.World.Messages!.Sent, l => l.Contains(name, StringComparison.Ordinal));
        // the player walks the member in: forward until the weapon reaches
        while (!Reaches())
        {
            Frame(game, ref n, WalkButtons.Forward, keep: steered);
            Assert.True(n < 400, "the member never came in reach");
        }
        var stood = creatures[steered].Position;
        Assert.True(Distance(stood, creatures[Spider].Position) < Distance(startPlace, creatures[Spider].Position));
        // in reach: the clicks land blows
        var sentBefore = game.World.Messages.Sent.Count;
        for (var i = 0; i < 600 && creatures[Spider].HitPoints == hp; i++)
        {
            Frame(game, ref n, i % 30 == 0 ? WalkButtons.Use : WalkButtons.None, pick, keep: steered);
        }
        Assert.True(creatures[Spider].HitPoints < hp, "no blow landed in reach");
        // the frame the blow landed, the weapon reached from where the member stood (it drifts a little after the key is let go: the body's inertia)
        Assert.True(Reaches());
        Assert.True(Distance(creatures[steered].Position, creatures[Spider].Position) < Distance(startPlace, creatures[Spider].Position));
        Assert.Contains(game.World.Messages.Sent.Skip(sentBefore), l => l.Contains(name, StringComparison.Ordinal));
    }

    private static double Distance(Core.Vec3 a, Core.Vec3 b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));
}

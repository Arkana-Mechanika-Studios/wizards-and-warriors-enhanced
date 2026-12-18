using WW.Core.Characters;
using WW.Core.Composition;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Core.World;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.LootTests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    private const int Chest = 2765;
    private const short DroppedKey = 66;

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void CampaignPersistentQuestTradeAndExplorationSurviveTwoRestarts(RulePreset preset) =>
        AcrossRestarts("trade", preset, TradeAndExplore);

    private static void TradeAndExplore(CampaignGroup group, Rig rig, NetGuest guest, int pass)
    {
        var game = rig.Game;
        var world = game.World;
        var host = game.Seats[0];
        var bo = game.Seats[1];
        Assert.Equal(0, bo.Front!.Steered);
        Assert.Equal(1, host.Front!.Steered);
        if (pass == 0)
        {
            OpenChestAndDoor(rig, guest);
            EarnArrowReward(world, bo.Front.Steered);
            CheckReward(game, bo);
            TradeReward(rig, guest, bo, host);
            CheckReward(game, host);
            RecordExpedition(game);
            var contents = world.Items.Extensions.Where(e => e.Box == Chest && e.Kind == 0).Select(e => e.Other).ToArray();
            Assert.NotEmpty(contents);
            File.WriteAllLines(TreasureFile(group), contents.Select(slot => $"{slot} {world.ItemObjects.Objects.Data[slot]}"));
            CheckOutside(group, world);
            EnterCrypt(rig.Host, rig.NextFrame);
            CheckExpedition(game);
            Assert.Equal(2, LevelCheckpoint(group, rig.Host, 1).Generation);
            return;
        }

        Assert.Equal(pass == 1 ? 1 : 0, game.Start.Spoke);
        CheckExpedition(game);
        CheckReward(game, pass == 1 ? host : bo);
        if (pass == 1)
        {
            // Trade the reward back in the crypt. Both the giver and map change
            // before the second save, so restoring the first checkpoint cannot pass.
            TradeReward(rig, guest, host, bo);
            CheckReward(game, bo);
            world.Events!.DeedState.Segment = TownSeatTests.CryptExit;
            rig.Turn(guest, Rig.Idle());
            rig.Turn(guest, Rig.Idle());
            Assert.Equal(3, LevelCheckpoint(group, rig.Host, 0).Generation);
        }
        // The first frame on the new level attaches its saved automap.
        rig.Turn(guest, Rig.Idle());
        CheckOutside(group, game.World);
        CheckReward(game, bo);
    }

    private static void EarnArrowReward(WalkWorld world, int member)
    {
        var npc = LoadSpeaker(world, Torin);
        world.Inventory.Members[member]!.QuestFlags[ArrowQuest] = 1;
        var arrow = MakeGift(world, member, DragonArrow);
        Assert.True(world.Items.OfferToNpc(npc, member, arrow));
        world.Npcs.Frame(0);
        Assert.Empty(world.Npcs.Faults);
    }

    private static PartyMember Traveller(WalkGame game, WalkSeat seat) =>
        game.World.Inventory.Members[seat.Front!.Steered]!;

    private static void TradeReward(Rig rig, NetGuest guest, WalkSeat giver, WalkSeat recipient)
    {
        var slot = Array.FindIndex(Traveller(rig.Game, giver).Items, item => item.Id == ArrowReward);
        var pack = Hold(rig, guest, giver, slot);
        var page = Rig.TurnAs(rig, guest, giver, Portrait(rig, pack, recipient));
        Rig.TurnAs(rig, guest, giver, Rig.FieldClick(page, SheetCommand.Exit, 1));
        // The portrait closes the sheet after its pressed animation.
        bool Open() => rig.Game.AtSeat(giver, () => rig.Game.Sheet is not null, false);
        for (var n = 0; n < 20 && Open(); n++)
            Rig.TurnAs(rig, guest, giver, Rig.Idle());
        Assert.False(Open());
    }

    private static void CheckReward(WalkGame game, WalkSeat owner)
    {
        foreach (var seat in game.Seats)
        {
            var member = Traveller(game, seat);
            Assert.Equal(seat.Leads ? 0u : 4u, member.NpcRegisters[Torin] & 4);
            Assert.DoesNotContain(member.Items, i => i.Id == DragonArrow);
            Assert.Equal(seat == owner ? 1 : 0, member.Items.Count(i => i.Id == ArrowReward));
        }
        var objects = game.World.ItemObjects.Objects;
        Assert.DoesNotContain(objects.Slots, o => o.Value.IsItem && objects.Data[o.Key] == ArrowReward);
        Assert.DoesNotContain(game.Folder.Extras.Pouches.ByKey.Values.SelectMany(items => items), p => p.Item.Id == ArrowReward);
    }

    private static void OpenChestAndDoor(Rig rig, NetGuest guest)
    {
        var world = rig.Game.World;
        var door = world.Events!.Doors[0].Origin;
        TownSeatTests.PlaceMember(rig.Game, 0, new(door.X - 48640, door.Y + 2048, door.Z - 47616));
        for (var n = 0; n < 10; n++) rig.Turn(guest, Rig.Idle());
        Assert.Equal(1, world.Events.World.States[4]);

        var tag = ObjectRef.Prop(Chest).Word;
        var trap = world.Items.TrapOn(tag, world.Events.World.Ids)!;
        trap.AbsentChance = 0;
        var front = rig.Game.Seats[1].Front!;
        world.AtFront(front, () => world.Requests.Inspect(front.Steered, tag));
        rig.Turn(guest, Rig.Idle());
        world.Requests.Disarm(front.Steered, tag, trap.Kind, 0);
        rig.Turn(guest, Rig.Idle());
        Assert.Equal(Trap.Open, trap.State);
    }

    private static void RecordExpedition(WalkGame game)
    {
        foreach (var seat in game.Seats)
        {
            var member = Traveller(game, seat);
            member.QuestFlags[35] = 1;
            member.Experience = 987 + seat.Number;
            BuildingTests.SetGold(member, 500 + seat.Number);
            member.SpellsKnown[1] = 1u << (seat.Number + 4);
            var contents = game.Folder.Extras.Pouches.Of(member.Items[9]);
            Assert.Single(contents).Item.Condition = (short)(70 + seat.Number);
        }
        var world = game.World;
        CreditWerewolf(world);
        var key = new InventoryItem { Id = DroppedKey, Charges = 1, Condition = 421 };
        Assert.True(world.Items.World.Drop(DroppedKey, world.Creatures[1].Position, 4, key) > 0);
        Assert.True(world.Automap!.Parts[0].AddMarker(8, 9, 1, "Gate chest") >= 0);
    }

    private static void CheckExpedition(WalkGame game)
    {
        foreach (var seat in game.Seats)
        {
            var member = Traveller(game, seat);
            Assert.Equal(2, member.QuestFlags[35]);
            Assert.Equal(987 + seat.Number, member.Experience);
            Assert.Equal(500 + seat.Number, member.Gold);
            Assert.Equal(1u << (seat.Number + 4), member.SpellsKnown[1]);
            var contents = game.Folder.Extras.Pouches.Of(member.Items[9]);
            Assert.Equal(70 + seat.Number, Assert.Single(contents).Item.Condition);
        }
    }

    private static string TreasureFile(CampaignGroup group) => group.Folder("treasure.test");

    private static void CheckOutside(CampaignGroup group, WalkWorld world)
    {
        Assert.Equal(1, world.Events!.World.States[4]);
        var doors = world.Events.Doors[0];
        Assert.NotEqual(default, doors.Models[doors.Entities[doors.Lookup[10]].Model].Origin);
        Assert.Contains(world.Automap!.Parts[0].MarkerSlots, m => m?.Text == "Gate chest");
        Assert.Single(world.ItemObjects.Objects.Slots.Values, o => o.IsItem &&
            o.KeptInstance is { Id: DroppedKey, Condition: 421 });
        var tag = ObjectRef.Prop(Chest).Word;
        var trap = world.Items.TrapOn(tag, world.Events.World.Ids)!;
        Assert.Equal(Trap.Open, trap.State);
        // The live chest links identify the rolled items. On reload they are
        // ordinary terrain objects. Verify their actual slots and item kinds.
        var objects = world.ItemObjects.Objects;
        string[] Items() => [.. objects.Slots.Where(o => o.Value.IsItem).Select(o => $"{o.Key} {objects.Data[o.Key]}")];
        var before = Items();
        var contents = File.ReadAllLines(TreasureFile(group));
        Assert.NotEmpty(contents);
        Assert.All(contents, item => Assert.Contains(item, before));
        world.Requests.Disarm(1, tag, trap.Kind, 0);
        Assert.Equal(before, Items());
    }
}

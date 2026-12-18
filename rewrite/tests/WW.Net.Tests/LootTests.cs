using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class LootTests : IDisposable
{
    private readonly MemoryNetwork _network = new();
    private readonly JoinedSession _session = new();

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ReconnectingKeepsTheHeldItemAndAnyIncomingGift(bool coins, bool receivesGift)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var pc = Member(rig, seat);
        var slot = Prepare(rig, pc, coins);
        var item = pc.Items[slot].Copy();
        Hold(rig, guest, seat, slot);
        InventoryItem? gift = null;
        if (receivesGift)
        {
            var host = rig.Game.Seats[0];
            var giver = Member(rig, host);
            var senderSlot = Prepare(rig, giver, false);
            giver.Items[senderSlot].Condition = 321;
            gift = giver.Items[senderSlot].Copy();
            var page = Hold(rig, guest, host, senderSlot);
            TurnAs(rig, guest, host, Portrait(rig, page, seat));
            AssertItem(pc, gift);
        }
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);

        using var back = new NetGuest(_network.Connect(), rig.Hello("Bo", "bo"));
        byte[]? roster = null;
        back.RosterReturned = bytes => roster = bytes;
        Assert.Same(seat, rig.Welcome(back));
        rig.Turn(back, Idle());
        var saved = new RosterFile(roster!).Read(pc.RosterSlot);
        AssertItem(saved, item);
        rig.ThroughGate(back);
        AssertItem(Member(rig, seat), item);
        if (gift is not null)
        {
            AssertItem(saved, gift);
            AssertItem(Member(rig, seat), gift);
            Assert.DoesNotContain(Member(rig, rig.Game.Seats[0]).Items, i => i.Id == gift.Id && i.Condition == gift.Condition);
        }
    }

    [Fact]
    public void ALevelChangeKeepsTheHeldItemInTheWorldAndTheCheckpoint()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var pc = Member(rig, seat);
        var slot = Prepare(rig, pc, false);
        var item = pc.Items[slot].Copy();
        Hold(rig, guest, seat, slot);
        var before = rig.Game.World;
        rig.Game.AskSegment(1, 1, 21, 1);
        rig.Turn(guest, Idle());
        rig.Turn(guest, Idle());
        Assert.NotSame(before, rig.Game.World);
        AssertItem(Member(rig, seat), item);
        AssertItem(seat.Town!.Roster.Read(pc.RosterSlot), item);
    }

    [Fact]
    public void CrossingGiftsPreserveBothItemsWhenTheHostStops()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var one = Member(rig, host);
        var two = Member(rig, seat);
        var slot = Prepare(rig, one, false);
        var other = Prepare(rig, two, false);
        one.Items[slot].Condition = 321;
        var fromHost = one.Items[slot].Copy();
        var fromGuest = two.Items[other].Copy();
        Hold(rig, guest, host, slot);
        var page = Hold(rig, guest, seat, other);

        rig.HostInput = Portrait(rig, host.LastFrame.Screen, seat);
        rig.Turn(guest, Portrait(rig, page, host));
        rig.HostInput = Idle();
        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        Assert.True(rig.Host.BeginShutdown());
        guest.Poll();
        Assert.True(guest.FinalRosterReceived);
        var leader = host.Town!.Roster.Read(one.RosterSlot);
        var visitor = new RosterFile(roster!).Read(two.RosterSlot);
        AssertItem(leader, fromGuest);
        AssertItem(visitor, fromHost);
        Assert.DoesNotContain(leader.Items, i => i.Id == fromHost.Id && i.Condition == fromHost.Condition);
        Assert.DoesNotContain(visitor.Items, i => i.Id == fromGuest.Id && i.Condition == fromGuest.Condition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LeaveSavesIncomingGoldAlongsideWhateverTheGuestStillHolds(bool finishGift)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var one = Member(rig, host);
        var two = Member(rig, seat);
        Prepare(rig, one, true);
        Prepare(rig, two, true);
        one.Items[0].Charges = 93;
        Hold(rig, guest, host, 0);
        Hold(rig, guest, seat, 0);
        TurnAs(rig, guest, host, Portrait(rig, host.LastFrame.Screen, seat));
        Assert.Equal(93, Inventory.GoldIn(two));
        Assert.Equal(0, Inventory.GoldIn(one));

        // The last real click can still be queued when Leave arrives on the same connection.
        if (finishGift)
        {
            guest.Send(Portrait(rig, guest.Latest!.Output().Screen, host));
        }
        var saved = Leave(rig, guest, two);
        Assert.Equal(finishGift ? 731 : 0, Inventory.GoldIn(one));
        Assert.Equal(finishGift ? 93 : 824, Inventory.GoldIn(saved));
        Assert.Equal(Inventory.GoldIn(saved), saved.Gold);
    }

    [Fact]
    public void ADelayedGiftCannotGoToAnotherGuestInTheSameRow()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var giver = Member(rig, host);
        var slot = Prepare(rig, giver, false);
        var item = giver.Items[slot].Copy();
        var page = Hold(rig, guest, host, slot);
        var click = Portrait(rig, page, seat);
        var oldSlot = seat.Front!.Steered;
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);

        using var next = new NetGuest(_network.Connect(), rig.Hello("Cy", "cy"));
        var replacement = rig.WelcomeInWorld(next);
        Assert.Equal(oldSlot, replacement.Front!.Steered);
        TurnAs(rig, next, host, click);
        Assert.DoesNotContain(Member(rig, replacement).Items, i => i.Id == item.Id && i.Condition == item.Condition);
        Assert.True(rig.Host.BeginShutdown());
        AssertItem(host.Town!.Roster.Read(giver.RosterSlot), item);
    }

    [Fact]
    public void ShutdownReturnsBothHeldItemsEvenWhenAGiftTookTheGuestsOldSlot()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var one = Member(rig, host);
        var two = Member(rig, seat);
        var slot = Prepare(rig, one, false);
        var other = Prepare(rig, two, false);
        one.Items[slot].Condition = 321;
        var sent = one.Items[slot].Copy();
        var kept = two.Items[other].Copy();
        Hold(rig, guest, host, slot);
        Hold(rig, guest, seat, other);
        TurnAs(rig, guest, host, Portrait(rig, host.LastFrame.Screen, seat));
        Assert.Equal(sent.Condition, two.Items[other].Condition);
        var gold = Prepare(rig, one, true);
        TurnAs(rig, guest, host, FieldClick(host.LastFrame.Screen, SheetCommand.PackCell, gold));
        Assert.Equal(0, Inventory.GoldIn(one));

        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        Assert.True(rig.Host.BeginShutdown());
        guest.Poll();
        var saved = new RosterFile(roster!).Read(two.RosterSlot);
        AssertItem(saved, kept);
        AssertItem(saved, sent);
        Assert.Equal(731, Inventory.GoldIn(host.Town!.Roster.Read(one.RosterSlot)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingTheSplitWindowKeepsGoldReceivedWhileItWasOpen(bool cancel)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var one = Member(rig, host);
        var two = Member(rig, seat);
        Prepare(rig, one, true);
        Prepare(rig, two, true);
        one.Items[0].Charges = 93;
        Hold(rig, guest, host, 0);
        var page = OpenPack(rig, guest, seat);
        var gold = FieldClick(page, SheetCommand.PackCell, 0);
        TurnAs(rig, guest, seat, gold with { Pointer = PointerButtons.RightPressed | PointerButtons.RightHeld });
        var box = TurnAs(rig, guest, seat, Idle());
        TurnAs(rig, guest, seat, FieldClick(box, SheetCommand.BookElement, (int)ItemOperation.Divide));
        for (var n = 0; n < 15; n++)
        {
            TurnAs(rig, guest, seat, Idle());
        }
        Assert.Equal(2, two.Items.Count(i => i.Id == Inventory.GoldKind));
        TurnAs(rig, guest, host, Portrait(rig, host.LastFrame.Screen, seat));
        Assert.Equal(824, Inventory.GoldIn(two));
        var split = guest.Latest!.Output().Screen;
        TurnAs(rig, guest, seat, FieldClick(split, SheetCommand.DivideControl, cancel ? 4 : 3));
        var saved = Leave(rig, guest, two);
        Assert.Equal(824, Inventory.GoldIn(saved));
        Assert.Equal(824, saved.Gold);
        Assert.Equal(cancel ? 1 : 2, saved.Items.Count(i => i.Id == Inventory.GoldKind));
    }

    [Fact]
    public void NeitherDraggingNorGatheringCanOverfillAStackAfterATrade()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var giver = Member(rig, host);
        var receiver = Member(rig, seat);
        Prepare(rig, giver, true);
        Prepare(rig, receiver, true);
        receiver.Items[0].Charges = Inventory.StackLimit - 1;
        var gift = Hold(rig, guest, host, 0);
        TurnAs(rig, guest, host, Portrait(rig, gift, seat));
        var extra = Array.FindIndex(receiver.Items, 1, i => i.Id == Inventory.GoldKind);
        Assert.True(extra > 0);
        Assert.Equal(730, receiver.Items[extra].Charges);
        rig.Game.World.Inventory.Inventory.GroupStacks(receiver, 0);
        Assert.Equal(Inventory.StackLimit, receiver.Items[0].Charges);
        var page = Hold(rig, guest, seat, extra);
        TurnAs(rig, guest, seat, FieldClick(page, SheetCommand.PackCell, 0));
        var saved = Leave(rig, guest, receiver);
        Assert.Equal(Inventory.StackLimit, saved.Items[0].Charges);
        Assert.Equal(730, saved.Items[extra].Charges);
        Assert.Equal(Inventory.StackLimit + 730, Inventory.GoldIn(saved));
    }

    [Fact]
    public void AFullPackLeavesBothGiftsAndTheHeldItemOnThePreviousLevelOnce()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var giver = Member(rig, host);
        var receiver = Member(rig, seat);
        var giftSlot = Prepare(rig, giver, false);
        var secondSlot = Prepare(rig, giver, false);
        giver.Items[secondSlot].Condition = 456;
        var heldSlot = Prepare(rig, receiver, false);
        var kind = giver.Items[giftSlot].Id;
        receiver.Items[heldSlot].Condition = 321;
        Hold(rig, guest, seat, heldSlot);
        // The cells vacated by picking up the item have since filled up.
        FillPack(receiver);
        var page = Hold(rig, guest, host, giftSlot);
        page = TurnAs(rig, guest, host, Portrait(rig, page, seat));
        page = TurnAs(rig, guest, host, FieldClick(page, SheetCommand.PackCell, secondSlot));
        TurnAs(rig, guest, host, Portrait(rig, page, seat));
        var before = rig.Game.World;
        Assert.Equal(2, before.ItemObjects.Made.Count(o => o.Kind == kind && before.ItemObjects.Exists(o.Slot)));
        rig.Game.ShowsLoading = true;
        rig.Game.AskSegment(1, 1, 21, 1);
        rig.Turn(guest, Idle());
        Assert.Same(before, rig.Game.World);
        rig.Turn(guest, Idle());
        Assert.NotSame(before, rig.Game.World);

        var old = SegmentReader.Parse(rig.Game.Folder.Segment(0)!);
        bool WasDropped(InventoryItem item) => item.Id == kind && item.Condition is 123 or 321 or 456;
        var dropped = old.Objects.Select(o => o.Instance).OfType<InventoryItem>().Where(WasDropped);
        Assert.Equal([123, 321, 456], dropped.Select(i => (int)i.Condition).Order());
        Assert.DoesNotContain(Member(rig, host).Items, WasDropped);
        Assert.DoesNotContain(Member(rig, seat).Items, WasDropped);
        var saved = Leave(rig, guest, Member(rig, seat));
        Assert.DoesNotContain(saved.Items, WasDropped);
    }

    [Fact]
    public void AFullPackLeavesOneCopyOfTheGiftOnTheGround()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var receiver = Member(rig, host);
        var giver = Member(rig, seat);
        var slot = Prepare(rig, giver, false);
        var item = giver.Items[slot].Copy();
        FillPack(receiver);
        var page = Hold(rig, guest, seat, slot);
        TurnAs(rig, guest, seat, Portrait(rig, page, host));
        var saved = Leave(rig, guest, giver);
        Assert.DoesNotContain(saved.Items, i => i.Id == item.Id && i.Condition == item.Condition);
        Assert.DoesNotContain(receiver.Items, i => i.Id == item.Id && i.Condition == item.Condition);
        var objects = rig.Game.World.ItemObjects;
        var drop = Assert.Single(objects.Made, o => o.Kind == item.Id && objects.Exists(o.Slot));
        Assert.Equal(item.Condition, objects.Objects[drop.Slot]!.KeptInstance!.Condition);
    }

    [Fact]
    public void WalkingOverOnePileOfGoldPaysExactlyOnce()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var leader = rig.Game.Seats[0];
        var one = Member(rig, leader);
        var two = Member(rig, seat);
        var before = (Inventory.GoldIn(one), Inventory.GoldIn(two));
        var gold = new InventoryItem { Id = Inventory.GoldKind, Charges = 456 };
        var at = world.Creatures[seat.Front!.Steered].Position;
        var slot = world.Items.World.Drop(gold.Id, at, 4, gold);
        Assert.True(slot > 0);
        rig.Turn(guest, Idle());
        Assert.False(world.ItemObjects.Exists(slot));
        var received = (Inventory.GoldIn(one) - before.Item1, Inventory.GoldIn(two) - before.Item2);
        Assert.True(received is (456, 0) or (0, 456), received.ToString());
        Assert.Single(world.Items.Lines, l => l.What == nameof(Receipt.PickedUp) && l.Kind == gold.Id);
    }

    [Theory]
    [InlineData(8)] // Heal potion
    [InlineData(QuestItem)]
    [InlineData(8, true)]
    public void TwoClicksCanTakeOnlyTheItemShownEvenAfterItsSlotIsReused(short kind, bool strategic = false)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var one = Member(rig, rig.Game.Seats[0]);
        var two = Member(rig, seat);
        var at = world.Creatures[seat.Front!.Steered].Position;
        var item = new InventoryItem { Id = kind, Charges = 1, Condition = 123 };
        var slot = world.Items.World.Drop(item.Id, at, 4, item);
        var scene = rig.Turn(guest, Idle()).Scene;
        var pick = rig.Game.Scene.MadeItemPick(slot);
        Assert.Equal(ObjectRef.Item(slot).Value, rig.Game.Scene.TagOf(pick));
        Assert.Contains(scene.ObjectSpan.ToArray(), o => o.Id.Value == pick && o.Visible);
        if (strategic)
        {
            Assert.Equal(ScreenKind.None, seat.LastFrame.Screen.Kind);
            var offer = scene.ObjectSpan.ToArray().Single(o => o.Id.Value == pick).Interaction;
            Assert.Equal(SceneAction.Take, offer.Action);
            Assert.True(offer.Ready);
        }
        var click = strategic
            ? Idle() with { PickedObjectId = pick, Commands = WalkCommands.Interact, PickSource = PickSource.Tactical }
            : Idle(320, 200, PointerButtons.LeftPressed | PointerButtons.LeftHeld) with { PickedObjectId = pick };
        rig.HostInput = click;
        rig.Turn(guest, click);
        rig.HostInput = Idle();
        for (var n = 0; n < 180 && world.ItemObjects.Exists(slot); n++)
        {
            rig.Turn(guest, Idle());
            guest.TakeArrived();
        }
        Assert.False(world.ItemObjects.Exists(slot));
        // A later drop can immediately reuse that terrain slot. Neither a delayed click nor a walk already in progress owns it.
        Assert.Equal(slot, world.Items.World.Drop(item.Id, at, 4, item.Copy()));
        rig.Turn(guest, click);
        for (var n = 0; n < 60; n++)
        {
            rig.Turn(guest, Idle());
            guest.TakeArrived();
        }
        Assert.True(world.ItemObjects.Exists(slot));
        Assert.NotEqual(pick, rig.Game.Scene.MadeItemPick(slot));
        Assert.Equal(0u, rig.Game.Scene.TagOf(pick));
        Assert.Single(one.Items.Concat(two.Items), i => i.Id == item.Id && i.Condition == item.Condition);
        Assert.Single(world.Items.Lines, l => l.What == nameof(Receipt.PickedUp) && l.Kind == item.Id);

        var next = rig.Game.Scene.MadeItemPick(slot);
        Assert.Contains(guest.Latest!.Output().Scene.ObjectSpan.ToArray(), o => o.Id.Value == next && o.Visible);
        rig.Turn(guest, click with { PickedObjectId = next });
        for (var n = 0; n < 180 && world.ItemObjects.Exists(slot); n++)
        {
            rig.Turn(guest, Idle());
            guest.TakeArrived();
        }
        Assert.False(world.ItemObjects.Exists(slot));
        Assert.Equal(2, world.Items.Lines.Count(l => l.What == nameof(Receipt.PickedUp) && l.Kind == item.Id));
    }

    private (Rig, NetGuest, WalkSeat)? Join(Core.RuleSets.GameRules? rules = null) =>
        _session.Join(Rig.Make(_network.Listen, rules: rules), _network.Connect);

    private static PartyMember Member(Rig rig, WalkSeat seat) => rig.Game.World.Inventory.Members[seat.Front!.Steered]!;

    internal static FrameInput Portrait(Rig rig, ScreenFrame page, WalkSeat to) =>
        FieldClick(page, SheetCommand.Member, rig.Game.World.World.Party.IndexOf(to.Front!.Steered));

    private static PartyMember Leave(Rig rig, NetGuest guest, PartyMember pc)
    {
        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        guest.RequestLeave();
        for (var n = 0; n < 3 && !guest.FinalRosterReceived; n++)
        {
            rig.HostTurn();
            guest.Poll();
        }
        Assert.True(guest.FinalRosterReceived);
        return new RosterFile(roster!).Read(pc.RosterSlot);
    }

    private static void FillPack(PartyMember member)
    {
        foreach (var cell in member.Items.Take(Equipment.PackSlots))
        {
            cell.Id = Inventory.GoldKind;
            cell.Charges = 1;
        }
    }

    private static int Prepare(Rig rig, PartyMember pc, bool coins)
    {
        if (coins)
        {
            pc.Items[0].Id = Inventory.GoldKind;
            pc.Items[0].Charges = 731;
            return 0;
        }
        var inventory = rig.Game.World.Inventory;
        var kind = Enumerable.Range(1, inventory.Kinds.Count - 1).First(i =>
            inventory.Kinds[i].Category == ItemKind.Weapon && inventory.Kinds[i].Model > 0 && (inventory.Kinds[i].Flags & ItemKind.Stacks) == 0);
        var slot = inventory.Inventory.FreeSlot(pc, kind);
        Assert.True(slot >= 0);
        inventory.Maker.Make(pc.Items[slot], kind, MakeMode.Whole);
        pc.Items[slot].Condition = 123;
        return slot;
    }

    private static void AssertItem(PartyMember pc, InventoryItem item)
    {
        var found = Assert.Single(pc.Items, i => i.Id == item.Id && i.Condition == item.Condition);
        Assert.Equal(item.Charges, found.Charges);
        Assert.Equal(Inventory.GoldIn(pc), pc.Gold);
    }

    internal static ScreenFrame Hold(Rig rig, NetGuest guest, WalkSeat seat, int slot)
    {
        var inventory = OpenPack(rig, guest, seat);
        var page = TurnAs(rig, guest, seat, FieldClick(inventory, SheetCommand.PackCell, slot));
        var book = rig.Game.AtSeat(seat, () => rig.Game.Sheet?.Sheet.Current as InventoryBook, null);
        Assert.Equal(slot, book!.HeldSlot);
        return page;
    }

    public void Dispose() => _session.Dispose();
}

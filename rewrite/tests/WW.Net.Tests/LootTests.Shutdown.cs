using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Items;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Walk;
using WW.TestSupport;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class LootTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuitWaitsWhenAGiftFilledTheLastSpaceUnderThePointer(bool hostHolds)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var holder = hostHolds ? host : seat;
        var giver = hostHolds ? seat : host;
        var receiver = Member(rig, holder);
        var sender = Member(rig, giver);
        var slot = Prepare(rig, receiver, false);
        receiver.Items[slot].Condition = 321;
        var held = receiver.Items[slot].Copy();
        var inventory = rig.Game.World.Inventory.Inventory;
        // Fill each unused cell with a separate gold stack. Only picking up the item makes room.
        while (inventory.FreeSlot(receiver, Inventory.GoldKind) is var cell && cell >= 0)
        {
            receiver.Items[cell].Id = Inventory.GoldKind;
            receiver.Items[cell].Charges = 1;
        }
        var sent = Prepare(rig, sender, false);
        var gift = sender.Items[sent].Copy();
        Hold(rig, guest, holder, slot);
        var page = Hold(rig, guest, giver, sent);
        TurnAs(rig, guest, giver, Portrait(rig, page, holder));
        AssertItem(receiver, gift);
        Assert.False(rig.Host.BeginShutdown());
        Assert.False(rig.Host.ReturnsPending);
        guest.Poll();
        Assert.False(guest.HostEnding);
        Assert.False(rig.Game.CanReturnHeldItems());
        var coins = Inventory.GoldIn(receiver);
        inventory.GroupStacks(receiver, 0);
        var (owner, visitor) = EndSession(rig, guest);
        var saved = hostHolds ? owner : visitor;
        AssertItem(saved, gift);
        AssertItem(saved, held);
        Assert.Equal(coins, Inventory.GoldIn(saved));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShutdownSettlesAnAcceptedGiftBeforeWritingTheGiversRoster(bool hostGives)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var giver = hostGives ? rig.Game.Seats[0] : seat;
        var member = giver.Front!.Steered;
        var slot = LoadSpeaker(world, 2);
        var mind = world.Creatures[slot].Mind!;
        // WAIT 1000, GIVEITEM 691, END. Quit before the next NPC turn.
        mind.Handlers[4] = (short)mind.Script.Code.Length;
        mind.Script = mind.Script with { Code = [.. mind.Script.Code, 33, 232, 3, 12, 179, 2, 1] };
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, 75)));
        Assert.Contains(mind.Waits, w => w.Member == member && w.MsLeft == 1000);
        Assert.True(rig.Game.HasUnfinishedGifts);
        var (host, visitor) = EndSession(rig, guest);
        Assert.DoesNotContain((hostGives ? host : visitor).Items, item => item.Id == 75);
        Assert.Single((hostGives ? host : visitor).Items, item => item.Id == ArrowReward);
        Assert.DoesNotContain((hostGives ? visitor : host).Items, item => item.Id == ArrowReward);
        Assert.Empty(mind.Waits);
        Assert.False(rig.Game.HasUnfinishedGifts);
        Assert.Empty(world.Npcs.Faults);
    }

    [Fact]
    public void AHostQuestionFollowsTheSessionAcrossMapsButEndsBeforeSinglePlay()
    {
        if (Join() is not (var rig, var guest, _))
        {
            return;
        }
        var flow = new ProgramFlow(rig.Files, new MemorySaveFolder(new Dictionary<int, byte[]>(), default), () => 7, null);
        flow.Play(rig.Game);
        var world = rig.Game.World;
        var member = rig.Game.Seats[0].Front!.Steered;
        var slot = LoadSpeaker(world, 50);
        world.Creatures[slot].Mind!.Flags[1] = 0;
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, 201)));
        Assert.True(rig.Game.HasUnfinishedGifts);
        rig.Game.ShowsLoading = true;
        rig.Game.AskSegment(1, 1, 21, 1);
        rig.Turn(guest, Idle());
        rig.Turn(guest, Idle());
        Assert.NotSame(world, rig.Game.World);
        Assert.True(rig.Game.HasUnfinishedGifts);
        Assert.True(rig.Host.BeginShutdown());
        flow.WalkEnded();
        flow.StartFromSave(File.ReadAllBytes(TestSettings.SaveFile(TestSettings.GameFolder())!));
        Assert.False(flow.Walk!.World.InSession);
        Assert.False(flow.Walk.HasUnfinishedGifts);
    }

    [Fact]
    public void ShutdownDoesNotAnswerAQuestQuestionOrDuplicateAnAcceptedGift()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var slot = LoadSpeaker(world, 50);
        var npc = world.Creatures[slot];
        npc.Mind!.Flags[1] = 0;
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, 201)));
        world.AtFront(seat.Front, () => Assert.Equal(3, world.Npcs.Messages.Queue.Last().Answers));
        var stock = npc.NpcStock.ToArray();
        var texts = MenuTexts.English;
        var menu = ListMenu.InSession(texts, "Players");
        Assert.False(menu.ConfirmSessionEnd(rig.Game.HasUnfinishedGifts, texts));
        Assert.Equal(texts["mp.notice.giftPending"], menu.Notice);
        Assert.True(menu.ConfirmSessionEnd(rig.Game.HasUnfinishedGifts, texts));
        var (host, visitor) = EndSession(rig, guest);
        Assert.DoesNotContain(host.Items.Concat(visitor.Items), item => item.Id is 201 or 202);
        Assert.Equal(stock, npc.NpcStock);
        Assert.Empty(world.Npcs.Faults);
    }

    private static (PartyMember Host, PartyMember Guest) EndSession(Rig rig, NetGuest guest)
    {
        var host = rig.Game.Seats[0];
        var hostSlot = Member(rig, host).RosterSlot;
        var guestSlot = Member(rig, rig.Game.Seats[guest.Seat!.Value]).RosterSlot;
        var files = new List<byte[]>();
        guest.RosterReturned = files.Add;
        Assert.True(rig.Host.BeginShutdown());
        guest.Poll();
        rig.Host.Poll();
        Assert.True(guest.FinalRosterReceived);
        Assert.False(rig.Host.ReturnsPending);
        return (host.Town!.Roster.Read(hostSlot), new RosterFile(Assert.Single(files)).Read(guestSlot));
    }
}

using WW.Content.Saves;
using WW.Core.Screens;
using WW.Runner.Menus;
using WW.Runner.Tests;
using WW.Runner.Walk;

namespace WW.Net.Tests;

// Leave must deliver the guest's character even when the previous checkpoint was at the gate.
public sealed class LeaveTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShopVisitSavesCompletedPurchasesEvenWithTheShopOpen(bool buy)
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var town = rig.Welcome(guest)!.Town!;
        rig.ChooseAtInn(guest);
        var shopper = town.Party.Members.Single();
        BuildingTests.SetGold(shopper, 2000);
        TownReturn.SaveLocalParty(town.Roster, town.Party);
        town.OpenBuilding(GameStage.PawnShop);
        var shop = Assert.IsType<GuildShop>(town.Building!.Rules);
        var list = rig.Press(guest, rig.Quiet(guest), "Ball", 0);
        const int entry = 4;
        var kind = shop.Stock.Ids[entry];
        var before = shopper.Items.Count(i => i.Id == kind);
        if (buy)
        {
            rig.Press(guest, list, "Item", entry);
        }
        Assert.Equal(buy, shopper.Gold < 2000);
        Assert.NotNull(town.Building);
        byte[]? saved = null;
        guest.RosterReturned = bytes => saved = bytes;
        guest.RequestLeave();
        rig.HostTurn();
        guest.Poll();
        Assert.True(guest.FinalRosterReceived);
        var returned = new RosterFile(saved!).Read(shopper.RosterSlot);
        Assert.Equal(shopper.Gold, returned.Gold);
        Assert.Equal(buy ? before + 1 : before, returned.Items.Count(i => i.Id == kind));
    }

    [Fact]
    public void TheGuestGetsItsWorldProgressBeforeDisconnecting()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var hello = rig.Hello("Bo", "bo");
        using var guest = new NetGuest(network.Connect(), hello);
        var seat = rig.Welcome(guest)!;
        var town = seat.Town!;
        rig.ChooseAtInn(guest);
        rig.ThroughGate(guest);

        var (slot, expected) = rig.GainExperience(seat, 777);
        var received = new List<byte[]>();
        guest.RosterReturned = received.Add;
        guest.Send(Rig.Idle());
        guest.RequestLeave();
        guest.RequestLeave();
        rig.HostTurn();
        Assert.False(seat.Away);
        rig.HostTurn();
        Assert.True(seat.Away);
        Assert.True(seat.InTown);
        Assert.Single(rig.Game.World.World.Party);
        Assert.False(guest.FinalRosterReceived);
        guest.Poll();
        Assert.True(guest.FinalRosterReceived);
        var final = Assert.Single(received);
        Assert.Equal(expected, new RosterFile(final).Read(slot).Experience);
        Assert.Equal(town.RosterBytes(), final);
        Assert.Contains(MultiplayerWords.English.Of("mp.world.left", "Bo"), rig.Game.World.Messages!.Sent);

        using var back = new NetGuest(network.Connect(), hello);
        Assert.Same(seat, rig.Welcome(back));
        rig.Turn(back, Rig.Idle());
        Assert.False(seat.Away);
        Assert.Equal(SeatPlace.Town, rig.Host.Listed[1].Place);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyACompleteFinalRosterAcceptedByTheWriterCanConfirmLeave(bool canWrite)
    {
        var network = new MemoryNetwork();
        using var host = network.Listen();
        INetPeer? peer = null;
        host.Connected += p => peer = p;
        var hello = new Hello(Messages.Protocol, new SessionRules("test", "Fixed", []), "Bo", "bo", null, new Dictionary<string, byte[]>());
        using var guest = new NetGuest(network.Connect(), hello);
        var checkpoint = new RosterFile(null).Bytes();
        var final = new byte[RosterRules.PlaceOf(1)];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(final, RosterRules.PlaceOf(0));
        var received = new List<byte[]>();
        guest.RosterReturned = received.Add;
        host.Poll();
        peer!.Send(Messages.Welcome(1, 2), Delivery.Ordered);
        peer.Send(Messages.Roster(final, final: true), Delivery.Ordered);
        guest.Poll();
        Assert.Empty(received);
        guest.RequestLeave();
        peer.Send(Messages.Roster(checkpoint), Delivery.Ordered);
        peer.Send(Messages.Roster(final, final: true)[..^1], Delivery.Ordered);
        peer.Send(Messages.Roster(final[..^1], final: true), Delivery.Ordered);
        peer.Send(Messages.Roster(final[..RosterRules.HeaderBytes], final: true), Delivery.Ordered);
        guest.Poll();
        Assert.Equal(checkpoint, Assert.Single(received));
        Assert.False(guest.FinalRosterReceived);

        if (!canWrite)
        {
            guest.RosterReturned = _ => throw new IOException("No space left");
        }
        peer.Send(Messages.Roster(final, final: true), Delivery.Ordered);
        peer.Send(Messages.Roster(checkpoint), Delivery.Ordered);
        peer.Close();
        guest.Poll();
        Assert.Equal(canWrite, guest.FinalRosterReceived);
        Assert.Equal(canWrite ? 2 : 1, received.Count);
        Assert.Equal(canWrite ? final : checkpoint, received[^1]);
    }
}

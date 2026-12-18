namespace WW.Net.Tests;

// new: a session reserves a seat for reconnecting. Its character slot is free whenever the player leaves the world.
public sealed class SeatCapacityTests
{
    [Fact]
    public void SixPlayersKeepTheirOwnSeatsThroughRepeatedReturnsAndABan()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var guests = new List<NetGuest>();
        try
        {
            for (var i = 1; i < NetHost.MostPlayers; i++)
            {
                var guest = new NetGuest(network.Connect(), rig.Hello($"Guest{i}", $"guest{i}"));
                guests.Add(guest);
                Assert.Equal(i, rig.WelcomeInWorld(guest).Number);
            }
            rig.CheckParty(6);
            Refused(rig, network, "seventh", Refusal.Full);

            var seat = rig.Game.Seats[1];
            var slot = seat.Front!.Steered;
            for (var i = 0; i < 3; i++)
            {
                guests[0].Dispose();
                rig.Host.Poll();
                Assert.True(seat.Away);
                Assert.Equal(slot, rig.Game.World.FreeSlot);
                Refused(rig, network, "seventh", Refusal.Full);

                var back = new NetGuest(network.Connect(), rig.Hello("Guest1", "guest1"));
                guests[0] = back;
                Assert.Same(seat, rig.Welcome(back));
                rig.Turn(back, Rig.Idle());
                rig.ThroughGate(back);
                Assert.Equal(slot, seat.Front!.Steered);
                rig.CheckParty(6);
            }

            rig.Host.Kick(seat.Number, "", ban: true);
            rig.HostTurn();
            guests[0].Poll();
            Assert.True(rig.Host.Listed[seat.Number].Banned);
            Assert.Equal(slot, rig.Game.World.FreeSlot);
            Refused(rig, network, "guest1", Refusal.Banned);
            Refused(rig, network, "seventh", Refusal.Full);
            Assert.Equal(5, rig.Game.World.World.Party.Count);
            Assert.Equal(6, rig.Game.Seats.Count);
        }
        finally
        {
            guests.ForEach(guest => guest.Dispose());
        }
    }

    private static void Refused(Rig rig, MemoryNetwork network, string token, Refusal expected)
    {
        using var guest = new NetGuest(network.Connect(), rig.Hello("Visitor", token));
        Assert.Null(rig.Welcome(guest));
        Assert.Equal(expected, guest.Refused!.Value.Why);
    }
}

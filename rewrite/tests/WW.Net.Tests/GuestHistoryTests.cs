namespace WW.Net.Tests;

public sealed class GuestHistoryTests
{
    public enum Departure { Disconnect, Leave, Ban }

    [Theory]
    [InlineData(Departure.Disconnect)]
    [InlineData(Departure.Leave)]
    [InlineData(Departure.Ban)]
    public void ADepartedSeatReleasesItsPicturesImmediately(Departure reason)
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
        rig.Turn(guest, Rig.Idle());
        rig.Turn(guest, Rig.Idle());
        Assert.Equal(2, Assert.Single(rig.Host.Guests).RetainedFrames);
        Assert.NotNull(rig.Host.SentTo(seat));
        if (reason == Departure.Ban)
        {
            rig.Host.Kick(seat.Number, "", ban: true);
            rig.HostTurn();
        }
        else if (reason == Departure.Leave)
        {
            guest.RosterReturned = _ => { };
            guest.RequestLeave();
            rig.HostTurn();
            guest.Poll();
            Assert.True(guest.FinalRosterReceived);
        }
        else
        {
            guest.Dispose();
            rig.Host.Poll();
        }
        Assert.True(seat.Away);
        Assert.Equal(0, Assert.Single(rig.Host.Guests).RetainedFrames);
        Assert.Null(rig.Host.SentTo(seat));
        using var back = new NetGuest(network.Connect(), hello);
        if (reason == Departure.Ban)
        {
            Assert.Null(rig.Welcome(back));
            Assert.Equal(Refusal.Banned, back.Refused!.Value.Why);
            return;
        }
        Assert.Same(seat, rig.Welcome(back));
        rig.Turn(back, Rig.Idle());
        Assert.Equal(1, Assert.Single(rig.Host.Guests).RetainedFrames);
        Assert.True(rig.Host.SentTo(seat)!.SameAs(back.Latest!));
        Assert.Equal(0, back.Counts.Unreadable);
    }
}

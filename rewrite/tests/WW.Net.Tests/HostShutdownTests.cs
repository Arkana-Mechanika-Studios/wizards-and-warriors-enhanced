using WW.Content.Saves;
using WW.Runner.Flow;
using WW.Runner.Screens;

namespace WW.Net.Tests;

public sealed class HostShutdownTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuestCannotConfirmTheCheckpointWithoutAWriterOrWithDamagedPouches(bool damagedPouches)
    {
        var network = new MemoryNetwork();
        using var host = network.Listen();
        var hello = new Hello(Messages.Protocol, new SessionRules("test", "Fixed", []), "Bo", "bo", null, new Dictionary<string, byte[]>());
        using var guest = new NetGuest(network.Connect(), hello);
        if (damagedPouches)
        {
            var roster = new SessionRoster("ROSTER.DAT", _ => null, (_, _) => Assert.Fail("Damaged contents reached disk"));
            guest.FilesReturned = roster.ReceiveFiles;
            guest.RosterReturned = roster.Write;
        }
        host.Connected += peer =>
        {
            peer.Send(Messages.Welcome(1, 2), Delivery.Ordered);
            peer.Send(Messages.HostEnding(), Delivery.Ordered);
            if (damagedPouches)
            {
                var files = new Dictionary<string, byte[]> { [TownGame.PouchFile] = [1, 2] };
                peer.Send(Messages.TownFiles(files), Delivery.Ordered);
            }
            peer.Send(Messages.Roster(new RosterFile(null).Bytes()), Delivery.Ordered);
        };
        var replies = new List<MessageKind>();
        host.Received += (_, message) => replies.Add((MessageKind)message[0]);
        host.Poll();
        guest.Poll();
        host.Poll();
        Assert.True(guest.HostEnding);
        Assert.False(guest.FinalRosterReceived);
        Assert.DoesNotContain(MessageKind.RosterSaved, replies);
    }

    [Fact]
    public void TheLastFrameReachesEachPlayersOwnRosterOverUdp()
    {
        UdpEndpoint? host = null;
        using var rig = Rig.Make(() => host = UdpEndpoint.Listen(0));
        if (rig is null)
        {
            return;
        }
        NetGuest Join(string name) => new(UdpEndpoint.Connect("127.0.0.1", host!.Port), rig.Hello(name, name));
        using var walker = Join("Bo");
        var seat = rig.WelcomeInWorld(walker);
        using var shopper = Join("Dee");
        var town = rig.Welcome(shopper)!.Town!;
        rig.Turn(shopper, Rig.Idle());

        var leader = rig.Game.Seats[0];
        var hostProgress = rig.GainExperience(leader, 120);
        var guestProgress = rig.GainExperience(seat, 360);
        var walkerFiles = new List<byte[]>();
        var shopperFiles = new List<byte[]>();
        walker.RosterReturned = walkerFiles.Add;
        shopper.RosterReturned = shopperFiles.Add;
        var frame = rig.Host.Sequence;
        Assert.True(rig.Host.BeginShutdown());
        Assert.True(rig.Host.ReturnsPending);
        Assert.Null(rig.Host.SentTo(seat));
        Assert.Equal(hostProgress.Experience, leader.Town!.Roster.Read(hostProgress.Slot).Experience);
        Rig.Until(() =>
        {
            walker.Poll();
            rig.Host.Poll();
            return walker.Lost;
        });
        Assert.True(walker.FinalRosterReceived);
        Assert.Equal(guestProgress.Experience, new RosterFile(Assert.Single(walkerFiles)).Read(guestProgress.Slot).Experience);
        Assert.True(rig.Host.ReturnsPending);
        Rig.Until(() =>
        {
            shopper.Poll();
            rig.Host.Poll();
            return shopper.Lost;
        });
        Assert.True(shopper.FinalRosterReceived);
        Assert.Equal(town.RosterBytes(), Assert.Single(shopperFiles));
        Assert.False(rig.Host.ReturnsPending);
        Assert.Equal(frame, rig.Host.Sequence);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheHostsWriteFailureDoesNotCostTheGuestItsProgress(bool duringPlay)
    {
        var network = new MemoryNetwork();
        var readOnly = false;
        var failures = 0;
        using var rig = Rig.Make(network.Listen, _ =>
        {
            if (readOnly)
            {
                failures++;
                throw new UnauthorizedAccessException();
            }
        });
        if (rig is null)
        {
            return;
        }
        using var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var seat = rig.WelcomeInWorld(guest);
        var (slot, expected) = rig.GainExperience(seat, 240);
        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        readOnly = true;
        if (duringPlay)
        {
            rig.Game.Home!.Roster.WriteHeader();
            Assert.NotNull(rig.Game.Home.CheckpointError);
            readOnly = false;
        }
        Assert.False(rig.Host.BeginShutdown());
        Assert.Equal(1, failures);
        guest.Poll();
        rig.Host.Poll();
        Assert.False(rig.Host.ReturnsPending);
        Assert.True(guest.FinalRosterReceived);
        Assert.Equal(expected, new RosterFile(roster).Read(slot).Experience);
    }

    [Fact]
    public void ShutdownWaitsForALeaveAlreadyInFlightAndRejectsLateJoins()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var leaving = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        Assert.NotNull(rig.Welcome(leaving));
        leaving.RosterReturned = _ => { };
        leaving.RequestLeave();
        rig.HostTurn();
        Assert.True(rig.Host.BeginShutdown());
        Assert.True(rig.Host.ReturnsPending);
        using var late = new NetGuest(network.Connect(), rig.Hello("Dee", "dee"));
        late.Poll();
        rig.Host.Poll();
        late.Poll();
        leaving.Poll();
        Assert.False(rig.Host.ReturnsPending);
        Assert.True(leaving.FinalRosterReceived);
        Assert.Null(late.Seat);
        Assert.True(late.Lost);
        Assert.Equal(2, rig.Game.Seats.Count);
    }
}

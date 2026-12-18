using System.Diagnostics;
using WW.Content.Saves;
using WW.HostApi;

namespace WW.Net.Tests;

public sealed class LagTests
{
    [Fact]
    public void ABriefGapKeepsMovementButALongerStallReleasesIt()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var seat = rig.WelcomeInWorld(guest);
        var running = Rig.Idle() with { PressedButtons = (ushort)(WalkButtons.Forward | WalkButtons.Run) };
        rig.Turn(guest, running);
        rig.HostTurn();
        Assert.True(seat.Front!.Run);
        for (var n = 0; n < 10; n++)
        {
            rig.HostTurn();
        }
        Assert.False(seat.Front.Run);
        Assert.False(seat.Away);
        var paused = rig.Host.Guests.Single().Frames;
        for (var n = 0; n < 20; n++)
        {
            rig.HostTurn();
        }
        Assert.Equal(paused, rig.Host.Guests.Single().Frames);
        guest.Poll();
        var played = 0;
        void Hear(in SoundFrame sounds, in MusicRequest music) => played++;
        guest.PlayArrived(Hear);
        Assert.Equal(paused, played);
        rig.Turn(guest, running);
        guest.PlayArrived(Hear);
        Assert.Equal(paused + 1, played);
        Assert.Empty(guest.TakeArrived());
        Assert.True(seat.Front.Run);
    }

    [Fact]
    public void AStopFromASkippedPicturePrecedesTheNextUseOfTheVoice()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        rig.WelcomeInWorld(guest);
        const int voice = 34567;
        var heard = new List<SoundAction>();
        void Hear(in SoundFrame sounds, in MusicRequest music)
        {
            foreach (var request in sounds.RequestSpan)
            {
                if (request.Voice == voice)
                {
                    heard.Add(request.Action);
                }
            }
        }
        rig.Game.Sounds.Start(voice, 45, 0, 0, looping: true);
        rig.Turn(guest, Rig.Idle());
        guest.PlayArrived(Hear);
        Assert.Equal([SoundAction.Play], heard);
        for (var n = 0; n < 20; n++)
        {
            rig.HostTurn();
        }
        var paused = rig.Host.Guests.Single().Frames;
        rig.Game.Sounds.Stop(voice);
        rig.HostTurn();
        Assert.Equal(paused, rig.Host.Guests.Single().Frames);
        guest.Poll();
        guest.PlayArrived(Hear);
        rig.Game.Sounds.Start(voice, 46, 0, 0, looping: true);
        rig.Turn(guest, Rig.Idle());
        rig.Turn(guest, Rig.Idle());
        guest.PlayArrived(Hear);
        Assert.Equal([SoundAction.Play, SoundAction.Stop, SoundAction.Play], heard);
    }

    [Fact]
    public void AStalledGuestCannotFillTheSendQueueOrDelayAnotherPlayer()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var slow = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var seat = rig.Welcome(slow)!;
        rig.Turn(slow, Rig.Idle());
        rig.Turn(slow, Rig.Idle());
        var before = rig.Host.Guests.Single();
        using var active = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        rig.Welcome(active);
        for (var n = 0; n < 100; n++)
        {
            // Still sending input, but the guest has not drawn a newer picture.
            slow.Send(Rig.Idle());
            rig.Turn(active, Rig.Idle());
        }
        var after = rig.Host.Guests.Single(g => g.Name == "Bo");
        Assert.Equal(before.KeyFrames, after.KeyFrames);
        Assert.Equal(63, after.Frames - before.Frames);
        Assert.Equal(rig.Host.Sequence, active.Latest!.Number);
        slow.Poll();
        rig.Turn(slow, Rig.Idle());
        Assert.Equal(0, slow.Counts.Unreadable);
        Assert.True(rig.Host.SentTo(seat)!.SameAs(slow.Latest!));
    }

    [Fact]
    public void TheFirstFrameWaitsForAnAcknowledgementWithoutBlockingTheFinalRoster()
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
        for (var n = 0; n < 20; n++)
        {
            rig.HostTurn();
        }
        Assert.Equal(1, rig.Host.Guests.Single().Frames);
        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        guest.RequestLeave();
        rig.HostTurn();
        guest.Poll();
        Assert.True(guest.FinalRosterReceived);
        Assert.Equal(seat.Town!.RosterBytes(), roster);

        using var back = new NetGuest(network.Connect(), hello);
        Assert.Same(seat, rig.Welcome(back));
        rig.Turn(back, Rig.Idle());
        Assert.Equal(rig.Host.Sequence, back.Latest!.Number);
    }

    [Fact]
    public void ADelayedOrderedMessageSurvivesATemporaryUdpOutage()
    {
        using var host = UdpEndpoint.Listen(0);
        using var link = new DelayedLoopback(host.Port) { DelayMs = 30 };
        var guest = link.Guest;
        INetPeer? peer = null;
        var received = new List<byte[]>();
        guest.Connected += p => peer = p;
        host.Received += (_, message) => received.Add(message);
        void Poll()
        {
            link.Pump();
            guest.Poll();
            host.Poll();
            Thread.Sleep(1);
        }
        Rig.Until(() =>
        {
            Poll();
            return peer is not null;
        });
        link.Blocked = true;
        peer!.Send(Messages.Leave(), Delivery.Ordered);
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 200)
        {
            Poll();
        }
        Assert.Empty(received);
        Assert.True(link.Dropped > 0);
        link.Blocked = false;
        clock.Restart();
        Rig.Until(() =>
        {
            Poll();
            return received.Count > 0;
        });
        Assert.True(clock.ElapsedMilliseconds >= link.DelayMs - 1);
        Assert.Equal(Messages.Leave(), Assert.Single(received));
    }

    [Fact]
    public void ReconnectAndLeaveKeepTheRosterWithLossInBothDirections()
    {
        UdpEndpoint? host = null;
        using var rig = Rig.Make(() => host = UdpEndpoint.Listen(0));
        if (rig is null)
        {
            return;
        }
        var hello = rig.Hello("Bo", "bo");
        using var first = new NetGuest(UdpEndpoint.Connect("127.0.0.1", host!.Port), hello);
        var seat = rig.WelcomeInWorld(first);
        var (slot, expected) = rig.GainExperience(seat, 450);
        first.Dispose();
        Rig.Until(() =>
        {
            rig.Host.Poll();
            return seat.Away;
        });

        using var link = new DelayedLoopback(host.Port) { DelayMs = 25, DropEvery = 9 };
        var files = new List<byte[]>();
        using var back = new NetGuest(link.Guest, hello) { RosterReturned = files.Add };
        void WaitFor(Func<bool> done) => Rig.Until(() =>
        {
            link.Pump();
            rig.Host.Poll();
            back.Poll();
            Thread.Sleep(1);
            return done();
        });
        WaitFor(() => back.Seat is not null);
        Assert.Same(seat, rig.Game.Seats[back.Seat!.Value]);
        Assert.False(seat.Away);
        rig.HostTurn();
        WaitFor(() => back.Latest is not null && files.Count > 0);
        Assert.Equal(expected, new RosterFile(Assert.Single(files)).Read(slot).Experience);
        back.Send(Rig.Idle());
        WaitFor(() => rig.Host.InputWaits(seat));
        rig.HostTurn();
        WaitFor(() => back.Latest!.Number == rig.Host.Sequence);
        Assert.True(rig.Host.SentTo(seat)!.SameAs(back.Latest!));
        Assert.Equal(0, back.Counts.Unreadable);

        var before = link.Dropped;
        back.RequestLeave();
        WaitFor(() =>
        {
            if (!seat.Away)
            {
                rig.HostTurn();
            }
            return back.FinalRosterReceived;
        });
        Assert.True(link.Dropped > before);
        Assert.Equal(2, files.Count);
        Assert.Equal(files[0], files[1]);
    }
}

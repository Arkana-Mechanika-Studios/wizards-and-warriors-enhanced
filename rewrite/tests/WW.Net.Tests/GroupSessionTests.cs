using WW.Content.Saves;
using WW.HostApi;
using Xunit.Abstractions;

namespace WW.Net.Tests;

public sealed class GroupSessionTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void LatePlayersAndRepeatedDisconnectsKeepEachPlayersProgress(int players)
    {
        UdpEndpoint? host = null;
        using var rig = Rig.Make(() => host = UdpEndpoint.Listen(0));
        if (rig is null)
        {
            return;
        }
        using var group = new UdpGroup(rig, host!.Port);
        for (var n = 1; n < players; n++)
        {
            group.Play(3);
            var before = rig.Host.Sequence;
            var joined = group.Join(rig.Hello($"Guest{n}", $"guest-{n}"));
            Assert.Equal(n, joined.Seat.Number);
            group.CatchUp();
            Assert.All(group.Players, p => Assert.True(p.Guest.Latest!.Number > before));
        }
        rig.CheckParty(players);
        ExerciseLinks(group);
        var hostProgress = rig.GainExperience(rig.Game.Seats[0], 95);
        var first = group.Players[0];
        InterruptAndRecover(group, first);
        var back = DisconnectAndReturn(group, first, timeout: true);
        rig.CheckParty(players);
        back = DisconnectAndReturn(group, back, timeout: false);
        rig.CheckParty(players);

        // A restart can beat the old socket's disconnect notification.
        var progress = rig.GainExperience(back.Seat, 230);
        group.Remove(back);
        Assert.False(back.Seat.Away);
        Return(group, back, progress);
        rig.CheckParty(players);
        EndSession(group);
        var hostRoster = rig.Game.Seats[0].Town!.Roster;
        Assert.Equal(hostProgress.Experience, hostRoster.Read(hostProgress.Slot).Experience);
    }

    private void ExerciseLinks(UdpGroup group)
    {
        var waiting = group.Players.ToHashSet();
        foreach (var player in group.Players)
        {
            player.Link.ToGuest.ResetMeasurements();
            player.Link.ToHost.ResetMeasurements();
            player.Input = Rig.Idle() with { PressedButtons = (ushort)WalkButtons.Run };
        }
        for (var n = 0; n < 64; n++)
        {
            group.Play(1);
            waiting.RemoveWhere(p => p.Seat.Front!.Run);
        }
        Assert.Empty(waiting);
        group.CatchUp();
        foreach (var player in group.Players)
        {
            player.Input = Rig.Idle();
            var link = player.Link;
            foreach (var direction in new[] { link.ToGuest, link.ToHost })
            {
                Assert.Equal(10, direction.ShortestDelay);
                Assert.Equal(30, direction.LongestDelay);
                Assert.True(direction.Dropped > 0, player.Hello.Name);
            }
            output.WriteLine($"{player.Hello.Name} dropped {link.ToHost.Dropped} to host, {link.ToGuest.Dropped} to guest");
        }
    }

    private void InterruptAndRecover(UdpGroup group, UdpGroup.Player slow)
    {
        var rig = group.Rig;
        GuestLine Sent() => rig.Host.Guests.Single(g => g.Seat == slow.Seat.Number);
        var sent = Sent();
        var before = rig.Host.Sequence;
        var dropped = slow.Link.Dropped;
        var onset = Environment.TickCount64;
        slow.Link.Blocked = true;
        // Let any controls already in flight arrive and expire.
        group.Play(20);
        var paused = Sent();
        group.Play(60);
        var stalled = Sent();
        output.WriteLine($"Outage {Environment.TickCount64 - onset} ms, {stalled.Frames - sent.Frames} frames, {stalled.FrameBytes - sent.FrameBytes} bytes");
        Assert.True(slow.Link.Dropped > dropped);
        Assert.Equal(paused.Frames, stalled.Frames);
        Assert.Equal(before, slow.Guest.Latest!.Number);
        Assert.False(slow.Seat.Away);
        AssertOthersAdvanced(group, slow, before);
        slow.Link.Blocked = false;
        slow.Link.PeakBatchBytes = 0;
        var start = Environment.TickCount64;
        group.CatchUp();
        output.WriteLine($"Caught up after {Environment.TickCount64 - start} ms, largest relay batch {slow.Link.PeakBatchBytes} bytes");
    }

    private static UdpGroup.Player DisconnectAndReturn(UdpGroup group, UdpGroup.Player player, bool timeout)
    {
        var rig = group.Rig;
        var progress = rig.GainExperience(player.Seat, timeout ? 110 : 170);
        var before = rig.Host.Sequence;
        if (timeout)
        {
            // Let the real transport detect silence while the rest of the party keeps playing.
            player.Link.Blocked = true;
            group.PlayUntil(() => player.Seat.Away, timeout: TimeSpan.FromSeconds(15));
            AssertOthersAdvanced(group, player, before);
        }
        else
        {
            player.Impair(false);
            player.Link.DisconnectGuest();
            group.WaitFor(() => player.Seat.Away, player.Guest);
        }
        group.Remove(player);
        group.Play(4);
        group.CatchUp();
        AssertOthersAdvanced(group, player, before);
        Assert.Equal(group.Players.Count + 1, rig.Game.World.World.Party.Count);
        return Return(group, player, progress);
    }

    private static void AssertOthersAdvanced(UdpGroup group, UdpGroup.Player missing, uint before)
    {
        foreach (var player in group.Players.Where(p => p != missing))
        {
            Assert.False(player.Guest.Lost);
            Assert.True(player.Guest.Latest!.Number > before, player.Hello.Name);
        }
    }

    private static UdpGroup.Player Return(UdpGroup group, UdpGroup.Player previous, (int Slot, int Experience) progress)
    {
        // Reuse the original greeting. Its stale roster must never overwrite the host's checkpoint.
        var player = group.Join(previous.Hello, previous.Seat);
        group.CatchUp();
        Assert.Equal(progress.Experience, new RosterFile(player.Roster!).Read(progress.Slot).Experience);
        var member = group.Rig.Game.World.Inventory.Members[player.Seat.Front!.Steered]!;
        Assert.Equal(progress.Experience, member.Experience);
        return player;
    }

    private void EndSession(UdpGroup group)
    {
        var rig = group.Rig;
        var progress = group.Players.ToDictionary(p => p, p => rig.GainExperience(p.Seat, p.Seat.Number * 350));
        var frame = rig.Host.Sequence;
        foreach (var player in group.Players)
        {
            player.Link.ToGuest.ResetMeasurements();
        }
        Assert.True(rig.Host.BeginShutdown());
        Assert.True(rig.Host.ReturnsPending);
        group.WaitFor(() => !rig.Host.ReturnsPending);
        Assert.Equal(frame, rig.Host.Sequence);
        foreach (var player in group.Players)
        {
            var dropped = player.Link.ToGuest.Dropped;
            output.WriteLine($"{player.Hello.Name} dropped {dropped} from the host during shutdown");
            Assert.True(dropped > 0, player.Hello.Name);
            Assert.True(player.Guest.HostEnding);
            Assert.True(player.Guest.FinalRosterReceived);
            Assert.Equal(player.Seat.Town!.RosterBytes(), player.Roster);
            var (slot, expected) = progress[player];
            Assert.Equal(expected, new RosterFile(player.Roster!).Read(slot).Experience);
        }
    }
}

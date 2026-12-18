using System.Buffers.Binary;
using System.Security.Cryptography;
using WW.Core.Events;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Tests;
using WW.Runner.Walk;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    private static void Stay(NetHost session, Driver guest, uint frame)
    {
        guest.Guest!.RequestInn();
        Assert.True(guest.Guest.InnPending);
        session.Tick(SeatsTests.Idle(frame));
        Assert.False(guest.PlayTurn(33));
        Assert.Equal(FlowStage.Over, guest.Stage);
        Assert.Contains(MultiplayerWords.English["mp.campaign.stayed"], guest.Flow.Ended!);
    }

    private static Driver ReturnToCampaign(CampaignGroup group, NetHost session, string pc, uint frame)
    {
        var back = group.Open(pc, import: false);
        back.Join(pc, "secret-room", session.Poll);
        for (var n = 0; n < 6; n++) { session.Poll(); back.Turn(); }
        session.Tick(SeatsTests.Idle(frame));
        Settle(back);
        Assert.Equal(FlowStage.Playing, back.Stage);
        return back;
    }

    [Fact]
    public void CampaignInnAllowsHostToPlaySaveRestartAndReadmitTheSameGuest()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        var proof = Environment.GetEnvironmentVariable("WW_CAMPAIGN_INN_PROOF");
        using var group = new CampaignGroup(fixture, proof);
        if (!Directory.Exists(group.Folder("host")))
        {
            using var host = group.Host();
            using var bo = group.Ready(host, "Bo");
            var session = group.Start(host, bo);
            var game = session.Game!;
            Assert.False(game.Seats[0].TryStayAtInn());
            var town = game.Seats[1].Town!;
            Assert.True(town.HubWithMembers(1));
            var member = Assert.Single(town.Party.Members);
            member.Experience = 812;
            member.Gold = 249;
            town.Party.Guild.Unique = 71;
            town.OpenInn();
            Stay(session, bo, 2);
            Assert.Equal(SeatPlace.Inn, session.Listed[1].Place);
            var saved = Assert.Single(group.Store.List(group.Log.Add));
            Assert.True(saved.Automatic && saved.AtInn(1));
            Assert.Equal(2, saved.Generation);
            Assert.True(host.Flow.Leave());
            // With a proof directory the next process must open the checkpoint cold.
            if (proof is not null) return;
        }

        using (var alone = group.Host(1))
        {
            var session = group.Start(alone);
            var game = session.Game!;
            var seat = game.Seats[1];
            Assert.True(seat.StayingAtInn && seat.Away);
            Assert.Equal("Bo", session.Listed[1].Name);
            Assert.Equal(SeatPlace.Inn, session.Listed[1].Place);
            Assert.True(session.Tick(SeatsTests.Idle(2)).Party.MemberSpan.IsEmpty);
            CheckPouches(game);
            game.Seats[0].Town!.Party.Guild.Unique = 55;
            var saved = group.Save(session);
            Assert.True(saved.AtInn(1));
            Assert.True(alone.Flow.Leave());
        }
        using var resumed = group.Host(1);
        var restarted = group.Start(resumed);
        var restored = restarted.Game!;
        Assert.Equal(55u, restored.Seats[0].Town!.Party.Guild.Unique);
        using var back = ReturnToCampaign(group, restarted, "Bo", 2);
        Assert.Equal(1, back.Guest!.Seat);
        Assert.Equal(2, restored.Seats.Count);
        var original = restored.Seats[1];
        Assert.False(original.Away || original.StayingAtInn);
        Assert.Equal(71u, original.Town!.Party.Guild.Unique);
        var returned = Assert.Single(original.Town.Party.Members);
        Assert.Equal(812, returned.Experience);
        Assert.Equal(249, returned.Gold);
        CheckPouches(restored);
        Assert.False(Assert.Single(group.Store.List(group.Log.Add)).AtInn(1));
    }

    [Fact]
    public void CampaignInnDoesNotLetAnOptionalGuestReplaceAMissingRequiredPlayer()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        using (var cy = group.Ready(host, "Cy"))
        {
            var session = group.Start(host, bo, cy);
            session.Game!.Seats[2].Town!.Party.Guild.Unique = 91;
            Stay(session, bo, 2);
            Assert.True(group.Save(session).AtInn(1));
        }
        using (var resumed = group.Host(1))
        using (var bo = group.Ready(resumed, "Bo", import: false))
        {
            resumed.Click(MenuCommand.StartGame);
            Assert.Equal(FlowStage.Room, resumed.Stage);
            Assert.NotNull(resumed.Room!.Notice);
        }
        using (var resumed = group.Host(1))
        using (var cy = group.Ready(resumed, "Cy", import: false))
        {
            var session = group.Start(resumed, cy);
            Assert.Equal(2, cy.Guest!.Seat);
            Assert.Equal(91u, session.Game!.Seats[2].Town!.Party.Guild.Unique);
            Assert.True(group.Save(session).AtInn(1));
            Assert.Equal(["Gwen", "Bo", "Cy"], session.Listed.Select(p => p.Name));
        }
        using var together = group.Host(1);
        using var second = group.Ready(together, "Cy", import: false);
        using var first = group.Ready(together, "Bo", import: false);
        var full = group.Start(together, second, first);
        Assert.Equal(1, first.Guest!.Seat);
        Assert.Equal(2, second.Guest!.Seat);
        Assert.Equal(0, Assert.Single(group.Store.List(group.Log.Add)).InnMask);
        MemoryNetwork.Cut(group.Network.Ends[^1]);
        full.Tick(SeatsTests.Idle(2));
        Assert.False(full.SaveCampaign().Saved);
    }

    // Use the real gate controls. The returned frame is the first available for the test's next input.
    private static uint EnterThroughGate(NetHost session, uint firstFrame, Driver? guest = null)
    {
        var seat = session.Game!.Seats[guest?.Guest!.Seat ?? 0];
        var town = seat.Town!;
        Assert.True(town.HubWithMembers(1));
        town.SpeechOff = true;
        var frame = firstFrame;
        ScreenFrame Turn(short x, short y, PointerButtons buttons)
        {
            var input = SeatsTests.Idle(frame++, x, y, buttons);
            if (guest is null) return session.Tick(input).Screen;
            guest.Guest!.Send(input);
            session.Tick(SeatsTests.Idle(input.FrameNumber));
            guest.Guest.Poll();
            return seat.LastFrame.Screen;
        }
        var (x, y) = TownGateCrossingTests.PointAt(town, TownSpotKind.Gate, 0, Turn);
        Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        Turn(x, y, PointerButtons.None);
        Assert.False(seat.InTown);
        return frame;
    }

    [Fact]
    public void CampaignInnRestoresOnlyTheOwnerWhileTheHostExplores()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            var town = session.Game!.Seats[1].Town!;
            Assert.True(town.HubWithMembers(1));
            Assert.Single(town.Party.Members).Experience = 77;
            Stay(session, bo, 2);
        }

        using var alone = group.Host(1);
        var running = group.Start(alone);
        var frame = EnterThroughGate(running, 2);
        var game = running.Game!;
        var seat = game.Seats[1];
        Assert.True(seat.StayingAtInn);
        Assert.Single(game.World.World.Party);
        Directory.CreateDirectory(group.Folder("Other"));
        File.WriteAllBytes(Path.Combine(group.Folder("Other"), "player.key"), new byte[32]);
        using (var stranger = group.Open("Other", import: false))
        {
            stranger.Join("Bo", "secret-room", running.Poll);
            ExpectCampaignRefusal(running, stranger.Guest!);
            Assert.True(seat.StayingAtInn);
        }
        using var back = ReturnToCampaign(group, running, "Bo", frame++);
        Assert.Equal(1, back.Guest!.Seat);
        Assert.True(seat.InTown && !seat.Away);
        Assert.Equal(77, Assert.Single(seat.Town!.Party.Members).Experience);
        Assert.Single(game.World.World.Party);
        Assert.False(running.SaveCampaign().Saved);
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        running.Tick(SeatsTests.Idle(frame++));
        running.Tick(SeatsTests.Idle(frame));
        Assert.False(Assert.Single(group.Store.List(group.Log.Add)).AtInn(1));
    }

    [Fact]
    public void CampaignInnWhileOthersExploreWaitsUntilTheyReturnToTown()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var game = session.Game!;
        var frame = EnterThroughGate(session, 2);
        Stay(session, guest, frame++);
        Assert.False(session.SaveCampaign().Saved);
        Assert.Equal(1, session.Offer!.Generation);
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        session.Tick(SeatsTests.Idle(frame++));
        session.Tick(SeatsTests.Idle(frame++));
        Assert.True(game.WorldSetAside);
        Assert.Equal(2, session.Offer.Generation);
        Assert.True(Assert.Single(group.Store.List(group.Log.Add)).AtInn(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CampaignInnWaitsForEarlierActionsAndCannotTurnAKickIntoConsent(bool kick)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var seat = session.Game!.Seats[1];
        guest.Guest!.Send(SeatsTests.Idle(2, 0, 0, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        guest.Guest.RequestInn();
        session.Poll();
        Assert.True(session.InputWaits(seat));
        Assert.False(session.SaveCampaign().Saved);
        session.Tick(SeatsTests.Idle(2));
        Assert.True(guest.PlayTurn(33));
        Assert.True(guest.Guest.InnPending);
        if (kick) session.Kick(1, "bye", ban: false);
        else seat.Town!.Ask("Wait", true, _ => { });
        session.Tick(SeatsTests.Idle(3));
        Assert.Equal(!kick, guest.PlayTurn(33));
        Assert.False(seat.StayingAtInn);
        Assert.Equal(kick, seat.Away);
        Assert.False(session.SaveCampaign().Saved);
        if (!kick) Assert.False(guest.Guest.InnPending);
    }

    [Fact]
    public void CampaignInnFailureKeepsThePreviousGroupAndManualRetrySavesTheStay()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var fail = false;
        group.OpenTemporary = path => fail && Path.GetFileName(path) == "writing.tmp"
            ? new FaultyFile(path) : File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        fail = true;
        Stay(session, guest, 2);
        Assert.Equal(MultiplayerWords.English["mp.campaign.autoFailed"], session.AutomaticSaveNotice);
        Assert.False(Assert.Single(group.Store.List(group.Log.Add)).AtInn(1));
        Assert.False(session.SaveCampaign().Saved);
        fail = false;
        Assert.True(group.Save(session).AtInn(1));
        using var back = ReturnToCampaign(group, session, "Bo", 3);
        Assert.Equal(1, back.Guest!.Seat);
        Assert.False(session.Game!.Seats[1].StayingAtInn);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void CampaignInnRejectsFlagsForTheHostOrAnUnknownSeat(byte invalid)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var original = Assert.Single(group.Store.List(group.Log.Add));
        var path = Path.Combine(group.Folder("host"), original.Id.ToString("N"), "world.d7w");
        var bytes = File.ReadAllBytes(path);
        var offset = "Deep7-world"u8.Length;
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)));
        var digest = offset + sizeof(int);
        bytes[^1] = invalid;
        SHA256.HashData(bytes.AsSpan(digest + SHA256.HashSizeInBytes), bytes.AsSpan(digest, SHA256.HashSizeInBytes));
        File.WriteAllBytes(path, bytes);
        Assert.Empty(group.Store.List(group.Log.Add));
        Assert.False(session.SaveCampaign().Saved);
    }
}

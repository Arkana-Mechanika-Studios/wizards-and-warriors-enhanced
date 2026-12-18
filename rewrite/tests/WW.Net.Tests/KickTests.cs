using WW.Content.Saves;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Menus;
using WW.Runner.Tests;
using WW.Runner.Walk;

namespace WW.Net.Tests;

/// <summary>
/// The host's player list and kick (round R6 of the project's design notes), over the fixture's world on the memory network: the list names every
/// player, its character, where it is and its ping; a kick sends the player its roster back as a leave does, then the host's reason, and closes its
/// connection, the players in the world told; the kicked player may come back to its seat unless the host banned it, which refuses it until the session
/// ends. A late joiner is placed beside the host's member in the running world, the host undisturbed. Needs the game copy, the fixtures and the creation
/// tour's roster.
/// </summary>
// new: no original counterpart; tests of NetHost.Players
public sealed class KickTests
{
    [Trait("Speed", "Slow")]
    [Fact]
    public void AKickedPlayerGetsItsRosterAndTheReasonAndMayComeBackUnlessBanned()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        byte[]? roster = null;
        var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo")) { RosterReturned = bytes => roster = bytes };
        var seat = rig.Welcome(guest)!;
        rig.ChooseAtInn(guest);
        rig.Turn(guest, Rig.Idle());

        // the list: the host's player in the world, Bo in its town with the member it chose, its ping
        var listed = rig.Host.Listed;
        Assert.Equal(2, listed.Count);
        Assert.Equal((0, SeatPlace.World, true), (listed[0].Seat, listed[0].Place, listed[0].IsHost));
        Assert.Equal((seat.Number, "Bo", SeatPlace.Town), (listed[1].Seat, listed[1].Name, listed[1].Place));
        Assert.Equal(seat.Town!.Party.Records[seat.Town.Party.Order[0]]!.NameText, listed[1].Character);

        // in the world beside the host, then kicked with a reason: its member out (its record in its town's roster, sent back), told why, the world told
        rig.ThroughGate(guest);
        Assert.Equal(SeatPlace.World, rig.Host.Listed[1].Place);
        Assert.Equal(2, rig.Game.World.World.Party.Count);
        var (slot, expected) = rig.GainExperience(seat, 100);
        rig.Host.Kick(seat.Number, "away from keyboard", ban: false);
        rig.HostTurn();
        Rig.Until(() =>
        {
            guest.Poll();
            return guest.Kicked is not null;
        });
        Assert.Equal(("away from keyboard", false), guest.Kicked);
        Assert.NotNull(roster);
        Assert.Equal(seat.Town.RosterBytes(), roster);
        Assert.Equal(expected, new RosterFile(roster).Read(slot).Experience);
        Assert.True(seat.Away);
        Assert.Single(rig.Game.World.World.Party);
        Assert.Contains(MultiplayerWords.English.Of("mp.world.kicked", "Bo"), rig.Game.World.Messages!.Sent);
        Assert.Equal(SeatPlace.Away, rig.Host.Listed[1].Place);
        guest.Dispose();

        // Bo may come back: its seat, in its town
        var back = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        Assert.Same(seat, rig.Welcome(back));
        Assert.False(seat.Away);
        rig.Turn(back, Rig.Idle());
        Assert.Equal(SeatPlace.Town, rig.Host.Listed[1].Place);

        // kicked again with a ban: refused when it comes back, its reason the ban
        rig.Host.Kick(seat.Number, "", ban: true);
        rig.HostTurn();
        Rig.Until(() =>
        {
            back.Poll();
            return back.Kicked is not null;
        });
        Assert.Equal(("", true), back.Kicked);
        Assert.True(rig.Host.Listed[1].Banned);
        back.Dispose();
        using var banned = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        Assert.Null(rig.Welcome(banned));
        Assert.Equal(Refusal.Banned, banned.Refused!.Value.Why);

        // the host's own seat and a seat that is not there are not kicked
        rig.Host.Kick(0, "", ban: true);
        rig.Host.Kick(9, "", ban: true);
        rig.HostTurn();
        Assert.Equal(2, rig.Host.Listed.Count);
    }

    /// <summary>
    /// A player joining the running game late: it waits in its own town while the host's member walks on, undisturbed; through its gate its member comes in
    /// beside the host's where it stands now, and its frame shows the host's member there.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ALateJoinerIsPlacedBesideTheHostInTheRunningWorld()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var host = rig.Game.World.World.Party[0];
        rig.HostInput = SeatsTests.Idle(0) with { PressedButtons = (ushort)WalkButtons.Forward };
        for (var n = 0; n < 40; n++)
        {
            rig.HostTurn();
        }
        var walked = Place(rig, host);
        var guest = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var seat = rig.Welcome(guest)!;
        Assert.True(seat.Town!.HubWithMembers(1));
        seat.Town.SpeechOff = true;
        rig.Turn(guest, Rig.Idle());
        Assert.True(seat.InTown);
        Assert.NotEqual(walked, Place(rig, host));                  // the host walked on while the player was welcomed: undisturbed
        rig.HostInput = SeatsTests.Idle(0);
        rig.ThroughGate(guest);
        var member = seat.Members!.Single();
        var (at, by) = (Place(rig, member), Place(rig, host));
        Assert.True(MathF.Sqrt(((at.X - by.X) * (at.X - by.X)) + ((at.Z - by.Z) * (at.Z - by.Z))) < 4096f, $"the player came in at {at}, the host stands at {by}");
        var frame = rig.Turn(guest, Rig.Idle());
        Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(frame));
        Assert.Equal(2, rig.Game.World.World.Party.Count);
        Assert.Equal(SeatPlace.World, rig.Host.Listed[1].Place);
    }

    /// <summary>
    /// Through the menus: the kicked player's session ends with the kick's lines (kicked or banned, and the host's reason), which its program shows on its way
    /// back to its own town; banned, its wizard is refused with the ban's reason when it tries again. The session's recording (version 5) keeps the kick's
    /// line and plays again to the same hashes.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheKickedPlayerIsToldWhyAndTheRecordingPlaysAgain(bool canWrite)
    {
        if (MenusFlowTests.Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        var network = (MemorySessionNetwork)host.Network;
        using var gwen = host.Flow();
        gwen.HostGame("Gwen", "");
        var boSide = new MenusFlowTests.Side(host.Files, network, host.Save, "Bo");
        using var bo = boSide.Flow();
        bo.Join("Bo", "", () => gwen.Turn());
        Settle(gwen, bo);
        bo.Click(MenuCommand.Ready);
        Settle(gwen, bo);
        gwen.Click(MenuCommand.StartGame);
        var session = gwen.Host!;
        uint frame = 1;
        for (var n = 0; n < 3; n++)
        {
            session.Tick(SeatsTests.Idle(frame++));
            Settle(bo);
            bo.Guest!.Send(SeatsTests.Idle(frame));
            bo.PlayTurn(33);
        }
        var seat = bo.Guest!.Seat!.Value;
        bo.Guest.RosterReturned = canWrite ? _ => { } : _ => throw new IOException("Disk full");
        session.Kick(seat, "  away from keyboard ", ban: false);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.False(bo.PlayTurn(33));
        Assert.Equal(FlowStage.Over, bo.Stage);
        Assert.Equal(!canWrite, bo.Flow.FinalRosterMissing);
        var lines = new List<string> { MultiplayerWords.English["mp.notice.kicked"], MultiplayerWords.English.Of("mp.notice.reason", "away from keyboard") };
        if (!canWrite)
        {
            lines.Add(MultiplayerWords.English["mp.notice.unconfirmed"]);
        }
        Assert.Equal(lines, bo.Ended);

        // back, then kicked with a ban and no reason: the ban's line alone; its next try refused with the ban's reason
        using var back = boSide.Flow();
        back.Join("Bo", "", () => gwen.Turn());
        for (var n = 0; n < 4; n++)
        {
            session.Tick(SeatsTests.Idle(frame++));
            Settle(back);
            if (back.Stage == FlowStage.Playing)
            {
                back.Guest!.Send(SeatsTests.Idle(frame));
                back.PlayTurn(33);
            }
        }
        Assert.Equal(FlowStage.Playing, back.Stage);
        session.Kick(seat, "", ban: true);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.False(back.PlayTurn(33));
        Assert.Equal([MultiplayerWords.English["mp.notice.banned"]], back.Ended);
        using var again = boSide.Flow();
        again.Join("Bo", "", () => session.Tick(SeatsTests.Idle(frame++)));
        for (var n = 0; n < 4 && again.Stage != FlowStage.Wizard; n++)
        {
            session.Tick(SeatsTests.Idle(frame++));
            Settle(again);
        }
        Assert.Equal(FlowStage.Wizard, again.Stage);
        Assert.Contains(again.Wizard.Layout.Elements, e => e.Text == MultiplayerWords.English["mp.refused.banned"]);

        // the recording: the kicks' lines kept, every seat's frames the same again
        var replay = SessionTape.Replay(session.Tape!.Bytes(), start => SessionStart.Read(start).Make(host.Files), host.Files);
        Assert.Null(replay.FirstDifference);
        Assert.Equal(2, replay.Seats);
    }

    // the menus' turns until nothing more arrives
    private static void Settle(params MenusFlowTests.Driver[] players)
    {
        for (var n = 0; n < 6; n++)
        {
            foreach (var player in players)
            {
                player.Turn();
            }
        }
    }

    private static Core.Vec3 Place(Rig rig, int member) => rig.Game.World.Creatures[member].Position;
}

using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// new: exercise the same gates in different orders so the host is not always party member zero.
public sealed partial class TownSeatTests
{
    private WalkGame? GuestOutsideFirst()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return null;
        }
        game.StartSessionInTown(1, 0);
        Assert.True(game.Home!.HubWithMembers(1));
        ThroughGate(game, game.AddSeat(town));
        return game;
    }

    [Fact]
    public void TheHostSteersItsOwnMemberAfterTheGuestGoesFirst()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var host = game.Seats[0];
        var guest = game.Seats[1];
        ThroughGate(game, host);
        var start = At(game, host.Steered);
        var waiting = At(game, guest.Steered);
        for (var i = 0; i < 25; i++)
        {
            Step(game, Held(WalkButtons.Forward), Idle(0));
        }
        Assert.Same(host.Front, game.World.FrontInPlace);
        Assert.NotEqual(start, At(game, host.Steered));
        Assert.Equal(waiting.X, At(game, guest.Steered).X);
        Assert.Equal(waiting.Z, At(game, guest.Steered).Z);
        var views = Step(game, Idle(0), Idle(0));
        Assert.NotEqual(views[0].Scene.Camera.Position, views[1].Scene.Camera.Position);
    }

    [Fact]
    public void OncePerPlayerEventsKeepTheirOwnersWhenTheGuestEntersFirst()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var host = game.Seats[0];
        var guest = game.Seats[1];
        var events = game.World.Events!.World;
        var remaining = Core.Events.EventChecks.DisableForPlayer(events, guest.Steered, 2, 3);
        Assert.Equal(1, remaining);
        ThroughGate(game, host);
        Step(game, Idle(0), Idle(0));
        Assert.Equal(guest.Steered, events.PlayerSteered[Array.IndexOf(events.PlayerIds, guest.Player)]);
        Assert.Equal(host.Steered, events.PlayerSteered[Array.IndexOf(events.PlayerIds, host.Player)]);
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        var next = game.World.Events!.World;
        Assert.NotSame(events, next);
        Assert.Equal(0, Core.Events.EventChecks.ActiveForPlayer(next, guest.Steered, remaining, 2));
        Assert.Equal(1, Core.Events.EventChecks.ActiveForPlayer(next, host.Steered, remaining, 2));
    }

    [Fact]
    public void SixPlayersKeepTheirCamerasAcrossALevelChangeWithTheHostLast()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        while (game.Seats.Count < 6)
        {
            var town = GuestTown()!;
            ThroughGate(game, game.AddSeat(town));
        }
        ThroughGate(game, game.Seats[0]);
        var idle = game.Seats.Select(_ => Idle(0)).ToArray();
        var before = game.World;
        game.AskSegment(1, 1, 21, 1);
        Step(game, idle);
        Step(game, idle);
        Assert.NotSame(before, game.World);
        Assert.Same(game.Seats[0].Front, game.World.FrontInPlace);
        Assert.Equal(6, game.World.World.Party.Count);
        for (var i = 0; i < 100; i++)
            Step(game, idle);
        Assert.Equal(6, game.World.World.Party.Select(m => At(game, m)).Distinct().Count());
        foreach (var seat in game.Seats)
        {
            var member = Assert.Single(seat.Members!);
            Assert.Equal(1, game.World.InteriorOf(member));
            Assert.Equal(Core.Creatures.DeathStates.Alive, game.World.Creatures[member].DeathState);
            Assert.Equal(seat.Player, game.World.Creatures[member].Player);
            Assert.Equal(member, seat.Front!.CameraMan);
            Assert.Equal(member, seat.Front.Steered);
        }
    }

    [Fact]
    public void AnotherGuestCanUseTheVacatedSlotAndTheFirstCanReturn()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } a || GuestTown() is not { } b)
        {
            return;
        }
        var first = game.AddSeat(a);
        ThroughGate(game, first);
        var slot = first.Steered;
        var controls = game.World.Controls;
        controls.SetReadyMode(slot, ModeBalls.SpellMode, 7, 1);
        controls.SetReadyMode(slot, ModeBalls.TalkMode, 0, 1);
        Assert.Equal(ModeBalls.SpellMode, controls.KeptModes[slot]);
        game.Drop(first, "A");
        var second = game.AddSeat(b);
        ThroughGate(game, second);
        Assert.Equal(slot, second.Steered);
        controls.GiveBackKeptMode(slot);
        Assert.Equal(ModeBalls.FightMode, controls.Modes[slot]);
        Assert.Equal(0, controls.Data[slot]);
        game.Rejoin(first);
        Assert.True(a.HubWithMembers(1));
        ThroughGate(game, first);
        Assert.NotEqual(first.Steered, second.Steered);
        Assert.All(game.Seats, s => Assert.Equal(s.Player, game.World.Creatures[s.Front!.Steered].Player));
    }

    [Fact]
    public void TheGuestCanChangeLevelsWhileTheHostStaysInTown()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var guest = game.Seats[1];
        game.ShowsLoading = true;
        game.AskSegment(1, 1, 21, 1);
        var loading = Step(game, Idle(0), Idle(0));
        Assert.Equal(ScreenKind.TownHub, loading[0].Screen.Kind);
        Assert.Equal(ScreenKind.Request, loading[1].Screen.Kind);
        Step(game, Idle(0), Idle(0));
        var arrived = Step(game, Idle(0), Idle(0));
        Assert.Equal(ScreenKind.TownHub, arrived[0].Screen.Kind);
        Assert.Equal(1, arrived[1].Scene.Spoke);
        Assert.Same(guest.Front, game.World.FrontInPlace);
        Assert.Equal(guest.Player, game.World.Creatures[guest.Steered].Player);
    }

    [Fact]
    public void HoldingTabChangesOnlyThePlayersOwnAxisOnce()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var guest = game.AddSeat(town);
        ThroughGate(game, guest);
        var axis = game.World.Mouse.UpDownAxis;
        var held = Idle(0) with { Commands = WalkCommands.YAxisHeld };
        for (var i = 0; i < 4; i++)
        {
            Step(game, held, Idle(0));
            Assert.NotEqual(axis, game.World.Mouse.UpDownAxis);
            game.World.AtFront(guest.Front!, () => Assert.Equal(axis, game.World.Mouse.UpDownAxis));
        }
        Step(game, Idle(0), Idle(0));
        Assert.Equal(axis, game.World.Mouse.UpDownAxis);
    }
}

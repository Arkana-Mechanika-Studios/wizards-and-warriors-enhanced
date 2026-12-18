using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// v18i: the players' members apart (the user's play test: leaving town, the two characters stood inside each other, one player's view filled with the
// other's face). A member entering a running world is set where the bodies in play leave room (the original's room test reads their drawn heights); the
// members block each other as any two creatures do (the original's object collision has no exception for members); and a body the camera stands in is
// not drawn in that player's view.
public sealed partial class TownSeatTests
{
    // two members' bodies overlap: their centres nearer across than their two radii
    private static bool Overlap(WalkGame game, int a, int b)
    {
        var (ba, bb) = (game.World.World.CreatureObjects[a], game.World.World.CreatureObjects[b]);
        return Flat(At(game, a), At(game, b)) < ba.ModelRadius + bb.ModelRadius;
    }

    /// <summary>A player entering by the gate the host has just come in by is set apart from the host's member, never on it (it was set on it).</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayerThroughTheGateTheHostCameInByStandsApart()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        var guest = game.World.World.Party[1];
        Assert.False(Overlap(game, guest, host), $"the guest came in at {At(game, guest)}, inside the host's member at {At(game, host)}");
        Assert.True(Flat(At(game, guest), At(game, host)) < 4096f, "the guest came in far from the host's member");
    }

    /// <summary>
    /// Both players in their towns, the world set aside: they go through their gates in the same frame (the host's builds the world, the guest's joins it):
    /// their members stand apart.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TwoPlayersThroughTheirGatesInOneFrameStandApart()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        Step(game, Idle(0), Idle(0));
        Assert.True(game.Seats[0].InTown);
        Assert.True(game.Home!.HubWithMembers(1));
        Step(game, Idle(0), Idle(0));

        // each player's pointer on its gate, then one frame in which both click
        var (hx, hy) = TownGateCrossingTests.PointAt(game.Home, Core.Screens.TownSpotKind.Gate, 0, (x, y, b) => Step(game, Idle(0, x, y, b), Idle(0))[0].Screen);
        var (gx, gy) = TownGateCrossingTests.PointAt(town, Core.Screens.TownSpotKind.Gate, 0, (x, y, b) => Step(game, Idle(0, hx, hy), Idle(0, x, y, b))[1].Screen);
        Step(game, Idle(0, hx, hy, Click), Idle(0, gx, gy, Click));
        Assert.False(game.Seats[0].InTown);
        Assert.False(seat.InTown);
        Assert.Equal(2, game.World.World.Party.Count);
        var (first, second) = (game.World.World.Party[0], game.World.World.Party[1]);
        Assert.False(Overlap(game, first, second), $"the two came in at {At(game, first)} and {At(game, second)}, inside each other");
    }

    /// <summary>
    /// A player's member walking straight at another player's member stops at it, as at any creature (the original's object collision has no exception for
    /// members): it does not walk into it or through it.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayersMemberWalkingIntoAnothersStopsAtIt()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        var guest = game.World.World.Party[1];

        // the guest's member and view turned to face the host's member (1,024 a turn: x by the sine, z by the cosine), then forward for three seconds
        var (from, to) = (At(game, guest), At(game, host));
        var heading = (float)(Math.Atan2(to.X - from.X, to.Z - from.Z) / (2 * Math.PI) * 1024.0);
        heading = heading < 0 ? heading + 1024f : heading;
        var c = game.World.Creatures[guest];
        c.Angles = c.Angles with { Y = heading };
        game.World.Motion.CameraRotation[guest] = game.World.Motion.CameraRotation[guest] with { Y = heading };
        var start = Flat(from, to);
        var nearest = start;
        for (var i = 0; i < 90; i++)
        {
            Step(game, Idle(0), Held(WalkButtons.Forward));
            nearest = Math.Min(nearest, Flat(At(game, guest), At(game, host)));
        }
        Assert.True(nearest < start - 100f, $"the guest did not walk toward the host's member ({start} to {nearest})");
        Assert.False(Overlap(game, guest, host), $"the guest walked into the host's member: {At(game, guest)} and {At(game, host)}");
    }

    /// <summary>
    /// The camera's safety net: another player's member standing in a player's member (the two inside each other, as the play test found them) is not drawn
    /// in that player's view, so it cannot fill the view with its face; nor a creature the camera stands in; both drawn again once they stand away. (The
    /// scene is built at once: a step of the world would push the two apart by their collision.)
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ABodyInTheCamerasMemberIsNotDrawnInThatView()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        var guest = game.World.World.Party[1];
        Step(game, Idle(0), Idle(0));
        bool Drawn(int slot)
        {
            var objects = Array.Empty<SceneObject>();
            game.World.AtFront(seat.Front!, () => objects = seat.Scene!.Build(0).ObjectSpan.ToArray());
            return objects.Any(o => o.Id.Value == slot && o.Kind == SceneObjectKind.Creature && o.Visible);
        }
        Assert.True(Drawn(host), "the guest's view does not draw the host's member standing apart");

        // the host's member set where the guest's member stands, then where the guest's camera is
        var away = At(game, host);
        game.World.Creatures[host].Position = At(game, guest);
        Assert.False(Drawn(host), "the guest's view draws the host's member standing in the guest's");
        game.World.Creatures[host].Position = seat.Front!.Camera.Position with { Y = At(game, guest).Y };
        Assert.False(Drawn(host), "the guest's view draws the host's member its camera stands in");
        game.World.Creatures[host].Position = away;
        Assert.True(Drawn(host));
    }
}

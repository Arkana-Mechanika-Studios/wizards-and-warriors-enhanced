using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// v19c: the user's play test of 2026-12-15: the other player's member drawn in one pose, the guest's member five times in the host's
// column under its wipe-out notice, and the host's death while the guest lived (the original's wipe is each player's own: CheckPartyWipe_ reads only the
// machine's own members, multiplayer-design.md section 19).
public sealed partial class TownSeatTests
{
    // the frames the host's member's death takes to its notice (the grave time, 5000 ms, and the fall), with room to spare
    private const int ToTheNotice = 400;

    /// <summary>
    /// The guest's member walking in the world: the host's frames draw it at the frame its animation stands at (the original's PCPACK sent each player's
    /// member's frame to the other machines), not at the model's first frame alone.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AnotherPlayersMemberIsAnimated()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        Step(game, Idle(0), Idle(0));
        ThroughGate(game, seat);
        var guest = game.World.World.Party.First(m => m != game.World.World.Party[0]);
        var frames = new HashSet<int>();
        for (var i = 0; i < 40; i++)
        {
            var outputs = Step(game, Idle(0), Held(WalkButtons.Forward));
            frames.UnionWith(outputs[0].Scene.ObjectSpan.ToArray().Where(o => o.Id.Value == guest && o.Kind == SceneObjectKind.Creature).Select(o => o.Frame));
        }
        Assert.True(frames.Count > 1, $"the guest's walking member drawn at frames {string.Join(", ", frames)} in the host's view");
        var drawn = Step(game, Idle(0), Held(WalkButtons.Forward))[0].Scene.ObjectSpan.ToArray().First(o => o.Id.Value == guest && o.Kind == SceneObjectKind.Creature);
        Assert.Equal(game.World.World.CreatureObjects[guest].Frame, drawn.Frame);           // the frame its animation stands at
    }

    /// <summary>
    /// The host's member dies while the guest waits in its town: under the host's wipe-out notice its column shows each member once (its own, then the guest's),
    /// frame after frame, as before the death.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void UnderTheNoticeEachMemberShowsOnce()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        game.AddSeat(town);
        Step(game, Idle(0), Idle(0));
        var before = game.Seats[0].LastOverlay.Members.Select(m => m.Name).ToArray();
        Assert.Equal(2, before.Length);
        game.World.Fight.Damage.Hurt(game.World.World.Party[0], 30000, -1, -1, -1);
        for (var i = 0; i < ToTheNotice && game.Question is null; i++)
        {
            Step(game, Idle(0), Idle(0));
        }
        Assert.NotNull(game.Question);
        for (var i = 0; i < 20; i++)
        {
            var outputs = Step(game, Idle(0), Idle(0));
            Assert.Equal(ScreenKind.Request, outputs[0].Screen.Kind);
            Assert.Equal(before, game.Seats[0].LastOverlay.Members.Select(m => m.Name));
        }
    }

    /// <summary>
    /// The host's member dies while the guest's lives (the original's rule: each player's machine checks its own members, CheckPartyWipe_): the host alone
    /// gets the wipe-out notice (5114) over its running world (the frame's scene is the world's, drawn under the notice), the guest none and plays on; the
    /// notice's OK takes the host's player to its town's graves (D2, D49: it does not wait under 5021) while the guest walks on in the world.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheHostsDeathIsItsOwnWipe()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        Step(game, Idle(0), Idle(0));
        ThroughGate(game, seat);
        var (host, guest) = (game.World.World.Party[0], game.World.World.Party.First(m => m != game.World.World.Party[0]));
        game.World.Fight.Damage.Hurt(host, 30000, -1, -1, -1);
        FrameOutput[] outputs = [];
        for (var i = 0; i < ToTheNotice && game.Question is null; i++)
        {
            outputs = Step(game, Idle(0), Idle(0));
            Assert.NotEqual(ScreenKind.Request, outputs[1].Screen.Kind);
        }
        Assert.NotNull(game.Question);
        Assert.Null(seat.Question);
        var start = At(game, guest);
        for (var i = 0; i < 30; i++)
        {
            outputs = Step(game, Idle(0), Held(WalkButtons.Forward));
            Assert.Equal(ScreenKind.Request, outputs[0].Screen.Kind);
            Assert.True(outputs[0].Scene.ObjectCount > 0, "the host's notice carries no world to draw under it");
            Assert.Equal(ScreenKind.None, outputs[1].Screen.Kind);
        }
        Assert.NotEqual(start, At(game, guest));                                   // the guest plays on under the host's notice
        var button = game.Question!.Layout.Elements.First(e => e.Kind == WW.Core.Screens.ScreenElementKind.Button).Area;
        Step(game, SeatsTests.Press(0, button), Idle(0));
        for (var i = 0; i < 60; i++)
        {
            outputs = Step(game, Idle(0), Held(WalkButtons.Forward));
        }
        Assert.Null(game.Question);
        Assert.Equal(ScreenKind.Graveyard, outputs[0].Screen.Kind);
        Assert.Equal(ScreenKind.None, outputs[1].Screen.Kind);
        Assert.False(seat.InTown);
        Assert.Equal(0, game.World.Creatures[guest].DeathState);
    }
}

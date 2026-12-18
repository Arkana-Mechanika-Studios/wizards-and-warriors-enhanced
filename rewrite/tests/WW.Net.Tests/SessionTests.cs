using WW.Content.Saves;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Walk;

namespace WW.Net.Tests;

/// <summary>
/// A session over the in-memory network: the handshake refuses another build, other rules, a
/// rule mod the host plays and the player lacks (R5: its content hashed) and a seventh player; a player's frames are what the host draws for its seat, in its town and in the world (entered by its gate over the
/// network); a lost connection drops the player as its quit does (D15), and the same player coming back finds its seat in its town with its roster sent back.
/// Needs the game copy, the fixtures and the creation tour's roster.
/// </summary>
// new: no original counterpart; tests of NetHost and NetGuest
public sealed class SessionTests
{
    [Fact]
    public void ATornRosterCannotDisplaceAConnectedPlayer()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var hello = rig.Hello("Bo", "bo");
        using var player = new NetGuest(network.Connect(), hello);
        var seat = rig.Welcome(player)!;
        using var torn = new NetGuest(network.Connect(), hello with { Roster = hello.Roster![..^1] });
        Assert.Null(rig.Welcome(torn));
        Assert.Equal(Refusal.Roster, torn.Refused!.Value.Why);
        var damaged = new Dictionary<string, byte[]> { [Runner.Screens.TownGame.PouchFile] = [1, 2] };
        using var badPouch = new NetGuest(network.Connect(), hello with { TownFiles = damaged });
        Assert.Null(rig.Welcome(badPouch));
        Assert.Equal(Refusal.Roster, badPouch.Refused!.Value.Why);
        player.Poll();
        Assert.False(player.Lost);
        Assert.False(seat.Away);

        using var first = new NetGuest(network.Connect(), rig.Hello("Dee", "dee") with { Roster = null });
        Assert.NotNull(rig.Welcome(first));
    }

    [Fact]
    public void TheHandshakeRefusesAnotherBuildRulesOrRuleMods()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var rules = rig.Rules;
        (SessionRules Rules, Refusal Why)[] cases =
        [
            (rules with { Build = "0.0.1+other" }, Refusal.Build),
            (rules with { Rules = rules.Rules == "Classic" ? "Fixed" : "Classic" }, Refusal.Rules),
        ];

        // the rule mods (R5): the player needs every one the host's world plays, with the same content; one more of its own is no matter
        var withMod = rules with { RuleMods = ["ludmeister 1.1 0123abcd"] };
        Assert.Equal(Refusal.RuleMods, withMod.Refuses(rules));
        Assert.Equal(Refusal.RuleMods, withMod.Refuses(rules with { RuleMods = ["ludmeister 1.1 ffffffff"] }));
        Assert.Equal(Refusal.None, rules.Refuses(withMod));
        foreach (var (other, why) in cases)
        {
            using var refused = new NetGuest(network.Connect(), rig.Hello("Mallory", Guid.NewGuid().ToString("N"), other));
            Assert.Null(rig.Welcome(refused));
            Assert.Equal(why, refused.Refused!.Value.Why);
            Rig.Until(() =>
            {
                rig.Host.Poll();
                refused.Poll();
                return refused.Lost;
            });
        }
        Assert.Single(rig.Game.Seats);
        using var taken = new NetGuest(network.Connect(), rig.Hello("Gwen", "gwen"));
        Assert.NotNull(rig.Welcome(taken));
        Assert.Equal(2, rig.Game.Seats.Count);

        // a session holds six players, the host's with them
        var more = Enumerable.Range(0, 4).Select(i => new NetGuest(network.Connect(), rig.Hello($"P{i}", $"p{i}"))).ToList();
        more.ForEach(g => Assert.NotNull(rig.Welcome(g)));
        using var seventh = new NetGuest(network.Connect(), rig.Hello("Seventh", "seventh"));
        Assert.Null(rig.Welcome(seventh));
        Assert.Equal(Refusal.Full, seventh.Refused!.Value.Why);
        more.ForEach(g => g.Dispose());
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayersFramesAreWhatTheHostDrawsForItsSeat()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var endpoint = network.Connect();
        var guest = new NetGuest(endpoint, rig.Hello("Gwen", "gwen"));
        var seat = rig.Welcome(guest)!;
        Assert.True(seat.InTown);
        Assert.Equal(2, seat.Player);
        rig.ChooseAtInn(guest);

        // in its town: the hub, drawn from the frames received
        var frame = rig.Turn(guest, Rig.Idle());
        Assert.Equal(ScreenKind.TownHub, frame.Screen.Kind);
        Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(frame));

        // through its gate (every turn of the view and the click over the network), then walking in the world beside the host's member
        rig.ThroughGate(guest);
        Assert.Equal(2, rig.Game.World.World.Party.Count);
        var member = seat.Front!.Steered;
        var from = rig.Game.World.Creatures[member].Position;
        for (var i = 0; i < 40; i++)
        {
            frame = rig.Turn(guest, Rig.Idle() with { PressedButtons = (ushort)WalkButtons.Forward });
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(frame));
            Assert.True(rig.Host.SentTo(seat)!.SameAs(guest.Latest!));
        }
        Assert.Equal(ScreenKind.None, frame.Screen.Kind);
        Assert.True(frame.Scene.ObjectCount > 0);
        Assert.NotEqual(from, rig.Game.World.Creatures[member].Position);
        Assert.Equal(seat.LastOverlay.Members.Count, guest.Latest!.Overlay.Members.Count);
        Assert.Equal(rig.Game.ModelNames, guest.Latest.ModelNames);
        var line = rig.Host.Guests.Single();
        Assert.True(line.KeyFrames >= 1 && line.KeyFrames < line.Frames, $"{line.KeyFrames} key frames of {line.Frames}");

        // the connection lost: the player leaves the world as its quit does, the others told
        var (slot, expected) = rig.GainExperience(seat, 555);
        MemoryNetwork.Cut(endpoint);
        rig.Host.Tick(rig.HostInput);
        Assert.True(seat.Away);
        Assert.True(seat.InTown);
        Assert.Single(rig.Game.World.World.Party);
        Assert.Contains(rig.Game.World.Messages!.Sent, l => l.Contains("Gwen", StringComparison.Ordinal));
        guest.Dispose();

        // the same player back: its seat, in its town, its roster sent back as the host's town for it holds it (its member home again)
        byte[]? roster = null;
        using var back = new NetGuest(network.Connect(), rig.Hello("Gwen", "gwen")) { RosterReturned = bytes => roster = bytes };
        Assert.Same(seat, rig.Welcome(back));
        Assert.False(seat.Away);
        frame = rig.Turn(back, Rig.Idle());
        Assert.Equal(ScreenKind.TownHub, frame.Screen.Kind);
        Assert.NotNull(roster);
        Assert.Equal(seat.Town!.RosterBytes(), roster);
        Assert.Equal(expected, new RosterFile(roster).Read(slot).Experience);
        Assert.Equal(2, rig.Game.Seats.Count);
    }
}

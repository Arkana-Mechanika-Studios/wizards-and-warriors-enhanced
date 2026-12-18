using System.Globalization;
using System.Text;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;
using Xunit.Abstractions;

namespace WW.Net.Tests;

/// <summary>
/// A session over real sockets on this machine (UDP on 127.0.0.1, LiteNetLib): the LAN's question finds the host; a player shops in its own town (the pawn
/// shop's side dagger bought by clicks sent over the network) while the host walks, then enters the world by its gate and walks beside the host. Each frame
/// it draws is the host's for its seat; the bytes a second it is sent are measured against R0's figures and
/// written beside the test assembly (net-bandwidth.txt). Leave returns the latest character over the socket.
/// </summary>
// new: no original counterpart; the socket test of round R4
public sealed class SocketTests(ITestOutputHelper output)
{
    private const int WalkFrames = 300, TownFrames = 150;

    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayerShopsAndWalksBesideTheHostOverSockets()
    {
        NetHost? session = null;
        UdpEndpoint? hostEnd = null;
        using var rig = Rig.Make(() => hostEnd = UdpEndpoint.Listen(0, () => LanDiscovery.Answer("Host's Game", SessionRules.ThisBuild, session?.Players("Host") ?? ["Host"], "Host")));
        if (rig is null)
        {
            return;
        }
        session = rig.Host;
        var port = hostEnd!.Port;

        // the LAN's list (a broadcast on the session's port; the host's own answer)
        var found = Rig.Find(() => LanDiscovery.Find(port, 300), () => session.Poll());
        Assert.Contains(found, s => s.Name == "Host's Game" && s.Build == SessionRules.ThisBuild && s.Address.Port == port);

        var playerEnd = UdpEndpoint.Connect("127.0.0.1", port);
        byte[]? roster = null;
        var guest = new NetGuest(playerEnd, rig.Hello("Gwen", "gwen")) { RosterReturned = bytes => roster = bytes };
        var seat = rig.Welcome(guest)!;
        rig.ChooseAtInn(guest);
        var town = seat.Town!;
        var member = town.Party.Records[town.Party.Steered]!;
        BuildingTests.SetGold(member, 2000);
        rig.Turn(guest, Rig.Idle());

        // the town: the pawn shop's side dagger bought with clicks over the network while the host walks (R0's town hub moment: the pointer moving)
        rig.HostInput = Rig.Idle() with { PressedButtons = (ushort)WalkButtons.Forward };
        var townStart = Mark(rig);
        town.OpenBuilding(GameStage.PawnShop);
        var screen = rig.Quiet(guest);
        Assert.Equal(ScreenKind.Building, screen.Kind);
        var shop = (GuildShop)town.Building!.Rules;
        const int Entry = 4;
        const short SideDagger = 18;
        screen = rig.Press(guest, screen, "Ball", 0);
        Assert.Equal(SideDagger, shop.Stock.Ids[Entry]);
        var count = shop.Stock.Counts[Entry];
        screen = rig.Press(guest, screen, "Item", Entry);
        Assert.Equal(count - 1, shop.Stock.Counts[Entry]);
        Assert.NotEqual(-1, WW.Core.Items.Inventory.Find(member, SideDagger));
        for (var n = Mark(rig).Frames - townStart.Frames; n < TownFrames; n++)
        {
            rig.Turn(guest, Rig.Idle((short)(100 + (n * 3 % 500)), (short)(150 + (n % 300))));
        }
        var inTown = Measure("town (a shop, the pointer moving)", townStart, Mark(rig));

        // out of the shop (its roster written: sent back to the player, the dagger in it), through the gate; then the world: walking beside the host
        roster = null;
        town.Building!.Leave();
        Assert.Equal(ScreenKind.TownHub, rig.Turn(guest, Rig.Idle()).Screen.Kind);
        Rig.Until(() =>
        {
            guest.Poll();
            return roster is not null;
        });
        Assert.Equal(town.RosterBytes(), roster);
        rig.ThroughGate(guest);
        var walkStart = Mark(rig);
        for (var n = 0; n < WalkFrames; n++)
        {
            var held = n < 100 ? WalkButtons.Forward : n < 160 ? WalkButtons.TurnLeft : WalkButtons.Forward | WalkButtons.Run;
            var frame = rig.Turn(guest, Rig.Idle() with { PressedButtons = (ushort)held });
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(frame));
        }
        var walking = Measure("world, walking (forward, a turn, a run)", walkStart, Mark(rig));

        var table = Table([inTown, walking], hostEnd.BytesSent, rig.Host.Guests.Single());
        output.WriteLine(table);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "net-bandwidth.txt"), table);
        Assert.True(walking.PerSecond < 300 * 1024, $"walking costs {walking.PerSecond / 1024:F0} KB/s");

        // The large final roster must cross the actual socket before either end stops polling.
        var (slot, expected) = rig.GainExperience(seat, 321);
        roster = null;
        guest.RequestLeave();
        Rig.Until(() =>
        {
            rig.Host.Tick(rig.HostInput);
            guest.Poll();
            return guest.FinalRosterReceived;
        });
        Assert.Equal(town.RosterBytes(), roster);
        Assert.Equal(expected, new RosterFile(roster).Read(slot).Experience);
        Assert.True(seat.Away);
        guest.Dispose();
        Assert.True(seat.InTown);
        Assert.Single(rig.Game.World.World.Party);
        Assert.Equal(1, town.Party.Count);
    }

    /// <summary>
    /// v18h: each refusal reaches the player over real sockets with its reason, the host's rules beside it: the host closes the connection only after the
    /// refusal is on its way (v18g: the close went first over UDP, and the player saw only "Network Error / Unable To Join").
    /// </summary>
    [Fact]
    public void ARefusalReachesThePlayerWithItsReasonOverSockets()
    {
        UdpEndpoint? hostEnd = null;
        using var rig = Rig.Make(() => hostEnd = UdpEndpoint.Listen(0));
        if (rig is null)
        {
            return;
        }
        var port = hostEnd!.Port;
        var rules = rig.Rules;
        (Hello Hello, Refusal Why)[] cases =
        [
            (rig.Hello("Mallory", "m1", rules with { Rules = rules.Rules == "Classic" ? "Fixed" : "Classic" }), Refusal.Rules),
            (rig.Hello("Mallory", "m2", rules with { Build = "0.0.1+other" }), Refusal.Build),
            (rig.Hello("Mallory", "m3") with { Protocol = Messages.Protocol - 1 }, Refusal.Protocol),
        ];
        foreach (var (hello, why) in cases)
        {
            using var refused = new NetGuest(UdpEndpoint.Connect("127.0.0.1", port), hello);
            Rig.Until(() =>
            {
                rig.Host.Poll();
                refused.Poll();
                return refused.Refused is not null || refused.Lost;
            });
            Assert.True(refused.Refused is not null, $"{why}: the connection closed with no refusal");
            Assert.Equal(why, refused.Refused!.Value.Why);
            Assert.Equal(rules.Rules, refused.HostRules!.Rules);
        }
    }

    // a mark of what the player was sent so far
    private static (int Frames, long Bytes, int Keys) Mark(Rig rig) => rig.Host.Guests.Single() is var g ? (g.Frames, g.FrameBytes, g.KeyFrames) : default;

    private sealed record Phase(string Name, int Frames, double MeanBytes, double PerSecond, int KeyFrames);

    private static Phase Measure(string name, (int Frames, long Bytes, int Keys) start, (int Frames, long Bytes, int Keys) end)
    {
        var frames = end.Frames - start.Frames;
        var mean = (end.Bytes - start.Bytes) / (double)Math.Max(1, frames);
        return new Phase(name, frames, mean, mean * 1000 / WalkScript.FrameMs, end.Keys - start.Keys);
    }

    private static string Table(IReadOnlyList<Phase> phases, long wireBytes, GuestLine guest)
    {
        var c = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.AppendLine(string.Create(c, $"| moment | frames | mean frame message | per second at {1000.0 / WalkScript.FrameMs:F1} frames/s | key frames |"));
        text.AppendLine("|---|---|---|---|---|");
        foreach (var p in phases)
        {
            text.AppendLine(string.Create(c, $"| {p.Name} | {p.Frames} | {p.MeanBytes:F0} B | {p.PerSecond / 1024:F1} KB/s | {p.KeyFrames} |"));
        }
        text.AppendLine();
        text.AppendLine(string.Create(c, $"all frames: {guest.Frames}, {guest.FrameBytes} B; other messages {guest.OtherBytes} B; the host's socket sent {wireBytes} B (with LiteNetLib's headers and resends)"));
        return text.ToString();
    }
}

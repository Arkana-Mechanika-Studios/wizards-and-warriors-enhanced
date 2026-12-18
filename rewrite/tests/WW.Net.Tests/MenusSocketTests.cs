using System.Globalization;
using System.Net;
using System.Text;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Menus;
using WW.Runner.Replay;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit.Abstractions;

namespace WW.Net.Tests;

/// <summary>
/// Round R5 over real sockets on this machine (UDP on 127.0.0.1): a session started through the menus (the host's wizard and room; the player's wizard
/// finding the host at its address, Ready; Start), the player then through its town's gate into the world and its member's sheet opened by a right click
/// on its portrait, sent over the network; the sheet's bytes a second measured. The fight (the eleventh recording, the Giant Tree Spider) is measured through
/// the session's own codec and messages as the host sends a frame to a player that acknowledged the one before. Both written beside the test assembly
/// (net-bandwidth-r5-sheet.txt, net-bandwidth-r5-fight.txt) against R0's figures.
/// </summary>
// new: no original counterpart; the socket test of round R5
public sealed class MenusSocketTests(ITestOutputHelper output)
{
    private const PointerButtons Right = PointerButtons.RightPressed | PointerButtons.RightHeld;
    private const int SheetFrames = 300;
    private const string FightSession = "session11-death-20261127", FightFixture = "armed-game01";

    /// <summary>
    /// v18h: a player with other rules than the host's game, joining through the menus over sockets, is told why: "Network Error / NAME Unable To Join" and
    /// the line that names the host's rules and its own (v18g: only the first two lines came, the host's close having gone before its refusal).
    /// </summary>
    [Fact]
    public void ARulesRefusalThroughTheMenusOverSocketsSaysWhy()
    {
        int port;
        using (var probe = new System.Net.Sockets.UdpClient(0))
        {
            port = ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
        }
        var network = new UdpSessionNetwork();
        if (MenusFlowTests.Side.Make(network, "Gwen") is not { } made)
        {
            return;
        }
        using var gwen = new MenusFlowTests.Side(made.Files, network, made.Save, "Gwen") { Port = port, TimeOutMs = NetHost.DefaultTimeOutMs }.Flow();
        gwen.HostGame("Gwen", "");
        var hostRules = gwen.Host!.Room.Rules;
        var other = hostRules == "Classic" ? "Fixed" : "Classic";
        using var bo = new MenusFlowTests.Side(made.Files, network, made.Save, "Bo") { Port = port, TimeOutMs = NetHost.DefaultTimeOutMs, Rules = other }.Flow();
        bo.Join("Bo", "", () => gwen.Turn(), address: "127.0.0.1");
        Rig.Until(() =>
        {
            gwen.Turn();
            bo.Turn();
            return bo.Wizard.Notice is not null;
        });
        var words = MultiplayerWords.English;
        Assert.Equal([.. words.Lines(5046, "Bo"), words.Of("mp.refused.rules", hostRules, other)], bo.Wizard.Notice);
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void ASessionStartedThroughTheMenusOverSocketsAndTheSheetMeasured()
    {
        int port;
        using (var probe = new System.Net.Sockets.UdpClient(0))
        {
            port = ((IPEndPoint)probe.Client.LocalEndPoint!).Port;     // a free port for the session
        }
        var network = new UdpSessionNetwork();
        if (MenusFlowTests.Side.Make(network, "Gwen") is not { } made)
        {
            return;
        }
        var host = new MenusFlowTests.Side(made.Files, network, made.Save, "Gwen") { Port = port, TimeOutMs = NetHost.DefaultTimeOutMs };
        using var gwen = host.Flow();
        gwen.HostGame("Gwen", "");
        Assert.Equal(FlowStage.Room, gwen.Stage);
        using var bo = new MenusFlowTests.Side(made.Files, network, made.Save, "Bo") { Port = port, TimeOutMs = NetHost.DefaultTimeOutMs }.Flow();
        bo.Join("Bo", "", () => gwen.Turn(), address: "127.0.0.1");
        Rig.Until(() =>
        {
            gwen.Turn();
            bo.Turn();
            return bo.Stage == FlowStage.Room && gwen.Room!.State.Players.Count == 2;
        });
        bo.Click(MenuCommand.Ready);
        Rig.Until(() =>
        {
            gwen.Turn();
            bo.Turn();
            return gwen.Room!.State.AllReady;
        });
        gwen.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Hosting, gwen.Stage);
        var session = gwen.Host!;
        var game = session.Game!;
        uint frame = 1;
        session.Tick(SeatsTests.Idle(frame++));
        Rig.Until(() =>
        {
            session.Poll();
            bo.Turn(ms: 1);                                         // the wait's time as the wall's (a test turns faster than 33 ms)
            return bo.Stage == FlowStage.Playing;
        });
        var guest = bo.Guest!;
        var seat = game.Seats[guest.Seat!.Value];
        Assert.True(seat.InTown);
        seat.Town!.SpeechOff = true;

        // a turn of the player over the sockets: its input, the host's frame once it arrived, the frame drawn
        FrameOutput Turn(FrameInput input)
        {
            guest.Send(input with { FrameNumber = frame });
            Rig.Until(() =>
            {
                session.Poll();
                return session.InputWaits(seat);
            });
            session.Tick(SeatsTests.Idle(frame++));
            Rig.Until(() =>
            {
                guest.Poll();
                return guest.Latest?.Number == game.Seats[0].LastFrame.FrameNumber;
            });
            var drawn = guest.Latest!.Output();
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(drawn));
            return drawn;
        }

        // its member from the inn (as Rig's, the creation tour's first), then through its town's gate into the world (the host stays in its town)
        Assert.Equal(0, seat.Town.Party.Count);                     // every player starts with its party at the inn (D4)
        Assert.True(seat.Town.HubWithMembers(1));
        var (x, y) = TownGateCrossingTests.PointAt(seat.Town, TownSpotKind.Gate, 0, (x, y, b) => Turn(Rig.Idle(x, y, b)).Screen);
        Turn(Rig.Idle(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        for (var n = 0; n < 100 && seat.InTown; n++)
        {
            Turn(Rig.Idle(x, y));                                   // the world built again from its written level (the loading message's frames)
        }
        Assert.False(seat.InTown, $"the gate left the player in its town {seat.Town.Town}; asked: {string.Join("; ", seat.Town.Asked)}");
        for (var n = 0; n < 30; n++)
        {
            Turn(Rig.Idle());
        }

        // its member's sheet: a right click on its portrait, then the pointer moving over it
        var place = SeatsTests.Place(game.World.World.Party, seat.Front!.Steered);
        var portrait = ClassicInterface.Portrait(place);
        Turn(Rig.Idle((short)(portrait.Left + 1), (short)(portrait.Top + 1), Right));
        Assert.Equal(ScreenKind.MemberSheet, Turn(Rig.Idle()).Screen.Kind);
        var start = Mark(session);
        for (var n = 0; n < SheetFrames; n++)
        {
            Assert.Equal(ScreenKind.MemberSheet, Turn(Rig.Idle((short)(50 + (n * 2 % 500)), (short)(100 + (n % 300)))).Screen.Kind);
        }
        var sheet = Measure("a member's sheet (the world behind, the pointer moving)", start, Mark(session));
        Write("sheet", sheet);
        Assert.True(sheet.PerSecond < 64 * 1024, $"the sheet costs {sheet.PerSecond / 1024:F1} KB/s");     // a LAN's share (R5 measured 39 KB/s)
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheFightThroughTheSessionsCodec()
    {
        if (SessionReplayTests.Load(FightSession, FightFixture) is not { } loaded || SessionReplayTests.ScreenTurns(FightSession) is not { } turns)
        {
            TestSettings.NotRun("NOT RUN: the fight's measure needs the eleventh recording and its fixture");
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = SessionReplayTests.Mouse(FightSession) };
        NetFrame? last = null;
        (IReadOnlyList<string> Models, IReadOnlyList<string> Bsps, byte[] Bytes)? level = null;
        var (frames, bytes, keys) = (0, 0L, 0);
        replay.LinePlayed = (_, _) =>
        {
            var game = replay.Game;
            if (level is not { } l || !ReferenceEquals(l.Models, game.ModelNames) || !ReferenceEquals(l.Bsps, game.BspNames))
            {
                level = l = (game.ModelNames, game.BspNames, NetFrame.Level(game.ModelNames, game.BspNames, replay.LastOutput.Scene.Water));
            }
            var sent = NetFrame.Of(replay.LastOutput, game.LastOverlay, game.ValuesOf(game.Seats[0]), l.Bytes);
            var message = Messages.Frame((uint)frames, last is null ? uint.MaxValue : (uint)frames - 1, FrameCodec.Encode(sent, last));
            (frames, bytes, keys, last) = (frames + 1, bytes + message.Length, keys + (last is null ? 1 : 0), sent);
        };
        replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        var fight = Measure("a fight (recording 11, the Giant Tree Spider)", (0, 0, 0), (frames, bytes, keys));
        Write("fight", fight);
        Assert.True(frames > 1000, $"{frames} frames");
        Assert.True(fight.PerSecond < 64 * 1024, $"the fight costs {fight.PerSecond / 1024:F1} KB/s");     // a LAN's share (R5 measured 36 KB/s)
    }


    private static (int Frames, long Bytes, int Keys) Mark(NetHost session) => session.Guests.Single() is var g ? (g.Frames, g.FrameBytes, g.KeyFrames) : default;

    private sealed record Phase(string Name, int Frames, double MeanBytes, double PerSecond, int KeyFrames);

    private static Phase Measure(string name, (int Frames, long Bytes, int Keys) start, (int Frames, long Bytes, int Keys) end)
    {
        var frames = end.Frames - start.Frames;
        var mean = (end.Bytes - start.Bytes) / (double)Math.Max(1, frames);
        return new Phase(name, frames, mean, mean * 1000 / WalkScript.FrameMs, end.Keys - start.Keys);
    }

    // a moment's line, printed and written beside the test assembly (each test its own file)
    private void Write(string file, Phase p)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"| {p.Name} | {p.Frames} | {p.MeanBytes:F0} B | {p.PerSecond / 1024:F1} KB/s at {1000.0 / WalkScript.FrameMs:F1} frames/s | {p.KeyFrames} key frames |");
        output.WriteLine(line);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, $"net-bandwidth-r5-{file}.txt"), line + Environment.NewLine, Encoding.UTF8);
    }
}

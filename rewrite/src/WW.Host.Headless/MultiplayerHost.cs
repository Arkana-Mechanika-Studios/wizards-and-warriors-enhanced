using System.Diagnostics;
using System.Globalization;
using WW.Host.Common;
using WW.HostApi;
using WW.Net;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Headless;

/// <summary>
/// The headless host's session (round R4; no menu entry until R5): <c>--mp-host</c> runs a session over a save on a UDP
/// port, its own player walking the scripted walk (or standing, <c>--idle</c>); <c>--mp-join ADDRESS</c> joins one as a player that walks forward
/// (<c>--idle</c>: stands) and prints what it received; <c>--mp-find</c> lists the LAN's sessions; <c>--mp-replay</c> plays a session's recording again (R5). Only these options load the network (single play never does).
/// </summary>
// new: no original counterpart; the command line's host and player of a session, for tests and trials
internal static class MultiplayerHost
{
    private const uint DefaultFrames = 600;

    /// <summary>
    /// <c>--mp-host</c>: <c>--save FILE --game DIR [--port P] [--frames N] [--idle] [--name NAME]</c>: the session's host, paced at the walk's frame time; prints each
    /// player's frames and bytes a second at the end.
    /// </summary>
    public static void Host(Func<string, string?> option)
    {
        var savePath = option("--save") ?? throw new ArgumentException("--save FILE is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var files = new WalkHost.GameFolderFiles(gamePath);
        var bytes = File.ReadAllBytes(savePath);
        var game = new WalkGame(LevelLoader.LoadSave(bytes, files) with { SaveBytes = bytes }) { Home = TownGame.Open(files, null, _ => { }, 1) };
        var name = option("--name") ?? "Host";
        var frames = uint.TryParse(option("--frames"), out var n) ? n : DefaultFrames;
        var idle = Environment.GetCommandLineArgs().Contains("--idle");
        NetHost? session = null;
        using var endpoint = UdpEndpoint.Listen(int.TryParse(option("--port"), out var port) ? port : UdpEndpoint.DefaultPort,
            () => LanDiscovery.Answer($"{name}'s Game", SessionRules.ThisBuild, session?.Players(name) ?? [name], name));
        session = new NetHost(game, files, endpoint, new SessionRules(SessionRules.ThisBuild, game.RulesLine, []));
        Console.WriteLine($"session host: {game.RulesLine}, port {endpoint.Port}, {frames} frames");
        var clock = Stopwatch.StartNew();
        for (uint frame = 0; frame < frames; frame++)
        {
            session.Tick(idle ? new FrameInput(frame, WalkScript.FrameMs, 0, 0, 0, -1) : WalkScript.For(frame));
            Pace(clock, frame + 1);
        }
        var seconds = frames * WalkScript.FrameMs / 1000.0;
        foreach (var guest in session.Guests)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"player {guest.Name} (seat {guest.Seat}): {guest.Frames} frames, {guest.KeyFrames} key frames, {guest.FrameBytes / 1024.0 / seconds:F1} KB/s of frames, {guest.OtherBytes} bytes else"));
        }
    }

    /// <summary>
    /// <c>--mp-join ADDRESS</c>: <c>--game DIR [--port P] [--roster FILE] [--name NAME] [--rules LINE] [--frames N] [--idle]</c>: a player joining a session, its town
    /// over the roster (a copy: the host sends it back and it is written there); prints its seat and the frames it received.
    /// </summary>
    public static void Join(Func<string, string?> option)
    {
        var address = option("--mp-join") ?? throw new ArgumentException("--mp-join ADDRESS is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var files = new WalkHost.GameFolderFiles(gamePath);
        if (NetPlay.Greeting(option, files) is not (var hello, var roster))
        {
            Environment.ExitCode = 2;
            return;
        }
        using var guest = new NetGuest(UdpEndpoint.Connect(address, int.TryParse(option("--port"), out var port) ? port : UdpEndpoint.DefaultPort), hello)
        {
            RosterReturned = roster is null ? null : roster.Write,
            FilesReturned = roster is null ? null : roster.ReceiveFiles,
        };
        var frames = uint.TryParse(option("--frames"), out var n) ? n : DefaultFrames;
        var idle = Environment.GetCommandLineArgs().Contains("--idle");
        var clock = Stopwatch.StartNew();
        for (uint frame = 0; frame < frames && guest.Refused is null && !guest.Lost; frame++)
        {
            guest.Poll();
            // The headless client uses only Latest. Release the frames a window would play for sound.
            guest.TakeArrived();
            guest.Send(new FrameInput(frame, WalkScript.FrameMs, idle ? (ushort)0 : (ushort)WalkButtons.Forward, 0, 0, -1));
            Pace(clock, frame + 1);
        }
        if (guest.Refused is { } refused)
        {
            Console.WriteLine($"refused ({refused.Why}): {refused.Line}");
            Environment.ExitCode = 2;
            return;
        }
        Console.WriteLine($"session player: seat {guest.Seat}, player {guest.Player}, {guest.Counts.Received} frames received, {guest.Counts.Unreadable} unreadable"
            + (guest.Latest is { } last ? $", the last {last.Number} ({last.Output().Screen.Kind})" : ""));
    }

    /// <summary><c>--mp-find [--port P]</c>: the LAN's sessions, one a line.</summary>
    public static void Find(Func<string, string?> option)
    {
        foreach (var session in LanDiscovery.Find(int.TryParse(option("--port"), out var port) ? port : UdpEndpoint.DefaultPort))
        {
            Console.WriteLine($"{session.Address}: {session.Name}, build {session.Build}, players {string.Join(", ", session.Players)}, controller {session.Controller}"
                + (session.Locked ? ", password" : ""));
        }
    }

    /// <summary>
    /// <c>--mp-replay FILE --game DIR</c>: a session's recording (a host's <c>sessions/*.wwmp</c>) played again on this machine, every seat's frames; prints the
    /// frames, the seats and the first frame and seat whose hash differed (exit code 1), or that every one held.
    /// </summary>
    public static void Replay(Func<string, string?> option)
    {
        var path = option("--mp-replay") ?? throw new ArgumentException("--mp-replay FILE is required");
        var files = new WalkHost.GameFolderFiles(option("--game") ?? throw new ArgumentException("--game DIR is required"));
        var v19b = Environment.GetCommandLineArgs().Contains("--mp-v19b");
        TapeReplay result;
        try
        {
            result = SessionTape.Replay(File.ReadAllBytes(path), start => SessionStart.Read(start).Make(files), files, v19b);
        }
        catch (InvalidDataException e)
        {
            Console.Error.WriteLine($"session replay failed: {e.Message}");
            Environment.ExitCode = 1;
            return;
        }
        Console.WriteLine($"session replay: {result.Frames} frames, {result.Seats} seats, {result.Lines} hashes compared; "
            + (result.FirstDifference is { } at ? $"the first difference at frame {at.Frame}, seat {at.Seat}" : "every one held"));
        if (result.Mismatch is { } mismatch)
        {
            Console.WriteLine($"WWMP {mismatch.Version}, {(v19b ? "v19b" : "default")} scenes, {result.Differences} differing seat hashes");
            Console.WriteLine($"first difference recorded {mismatch.Expected:X16}, replayed {mismatch.Actual:X16}");
            Console.WriteLine($"local state {mismatch.State:X16}, view with state zeroed {mismatch.View:X16}, world seed {mismatch.WorldSeed:X8}");
            if (mismatch.PartySha256 is { } party)
            {
                Console.WriteLine($"local party records SHA-256 {party}");
            }
        }
        Environment.ExitCode = result.FirstDifference is null ? 0 : 1;
    }

    // waits until the frame's time has come (a frame of the walk's length each)
    private static void Pace(Stopwatch clock, uint frames)
    {
        var due = frames * WalkScript.FrameMs - clock.ElapsedMilliseconds;
        if (due > 0)
        {
            Thread.Sleep((int)due);
        }
    }
}

using System.Globalization;
using WW.HostApi;
using WW.Runner.Replay;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The music's choice against the original's over the user's session: the session's music trace (<c>baseline-music.tsv</c>, the project's study files's music
/// lines on the oracle's run of baseline-state-v2, the music's rules on and no stream: every track ends at once) against the music the product's replay makes,
/// frame by frame (the state trace's frame numbers) over the frames the replay holds the original. Compared: each track asked for, by frame, and the music's
/// state after each frame (the last track chosen and the silence still to wait: the rules' whole state, since no track plays), against the globals the
/// original's next pump read. The replay starts from the music's state the original's front end left at its first frame (a recorded seam, as the replay's start is).
/// </summary>
public sealed class SessionMusicTests
{
    private const string MusicFile = "baseline-music.tsv";
    private const int Held = 3410;

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSessionsMusicIsTheOriginals()
    {
        if (SessionReplayTests.Load() is not { } loaded || SessionReplayTests.ScreenTurns() is not { } turns || SessionReplayTests.Mouse() is not { } mouse
            || WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: no session, screen turns or mouse motion");
            return;
        }
        var path = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "session-20261104-162948", MusicFile));
        if (!File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: no {MusicFile} in the session's folder");
            return;
        }
        var trace = Read(path);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = mouse };
        // the pump that ends a line's frame is written under the line before (CheckW95Msg_ pumps before the state trace writes the frame's line): the first
        // frame's pump is the last under line 0, and the state after frame N is what the first pump under line N read
        var first = trace.Pumps.Last(p => p.Frame < 1);
        replay.ResumeMusic(first.Track, first.Silence);
        replay.Run(Held, stopWhenAllDiffer: false);

        var differences = new List<string>();
        // the front end's plays (the main menu's daytime1 every five seconds before the load) come before the first frame's pump: counted apart
        var theirPlays = trace.Plays.Where(p => p.Seq > first.Seq && p.Frame <= Held).Select(p => (p.Frame, p.Track)).ToList();
        var frontEnd = trace.Plays.Count(p => p.Seq < first.Seq);
        var myPlays = replay.MusicLog.Where(m => m.Frame <= Held).Select(m => (m.Frame, Track: m.Request.Action == MusicAction.Play ? m.Request.Track : -1)).ToList();
        if (!theirPlays.SequenceEqual(myPlays))
        {
            differences.Add($"tracks: original {string.Join(" ", theirPlays)} / product {string.Join(" ", myPlays)}");
        }
        var states = 0;
        foreach (var (frame, track, silence) in replay.MusicStates.Where(s => s.Frame <= Held))
        {
            if (trace.Pumps.FirstOrDefault(p => p.Frame >= frame) is not { Seq: > 0 } next)
            {
                continue;
            }
            states++;
            if ((next.Track, next.Silence) != (track, silence))
            {
                differences.Add($"frame {frame}: original track {next.Track} silence {next.Silence} / product track {track} silence {silence}");
            }
        }
        Console.WriteLine($"session music: {theirPlays.Count} tracks of the original's and {states} frames' states compared over {Held} frames, {differences.Count} differences; tracks {string.Join(" ", theirPlays)}; apart: the front end's {frontEnd}, after the held frames {trace.Plays.Count(p => p.Frame > Held)}");
        Console.WriteLine(string.Join(Environment.NewLine, differences.Take(40)));
        Assert.True(theirPlays.Count > 0 && states > Held / 2, "too little of the original's music compared");
        Assert.Empty(differences);
    }

    private sealed record Pump(int Seq, int Frame, int Track, int Silence);

    // the trace's pumps (C lines: the globals before CheckMP3Music_) and its tracks asked for (M lines, by frame; a stop as -1); a track the pump chose
    // (CheckMP3Music_'s M line) belongs to the frame after its line, as the pump does
    private static (List<Pump> Pumps, List<(int Seq, int Frame, int Track)> Plays) Read(string path)
    {
        var pumps = new List<Pump>();
        var plays = new List<(int, int, int)>();
        string[]? header = null;
        foreach (var line in File.ReadLines(path))
        {
            var cells = line.Split('\t');
            if (line.StartsWith('#'))
            {
                header = [.. cells.Select(c => c.TrimStart('#'))];
                continue;
            }
            int At(string name) => int.Parse(cells[Array.IndexOf(header!, name)], CultureInfo.InvariantCulture);
            switch (cells[Array.IndexOf(header!, "kind")])
            {
                case "C":
                    pumps.Add(new Pump(At("seq"), At("frame"), At("mtrack"), At("silence")));
                    break;
                case "M":
                    plays.Add((At("seq"), At("frame") + (cells[Array.IndexOf(header!, "caller")] == "CheckMP3Music_" ? 1 : 0), At("track")));
                    break;
                case "T":
                    plays.Add((At("seq"), At("frame"), -1));
                    break;
            }
        }
        return (pumps, plays);
    }
}

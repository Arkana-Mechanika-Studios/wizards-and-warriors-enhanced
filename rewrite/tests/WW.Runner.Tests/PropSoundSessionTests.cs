using System.Globalization;
using WW.Core.Sound;
using WW.Runner.Replay;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The props' looping sounds against the original's: the thirtieth session (the project's study files, from the fixture sconce-game01 beside the
/// sconce 2869 of level 0's crypt chamber, its sound 591 looping within 2,048; the party walks away and back) was recorded with the sound trace (<c>baseline-sound.tsv</c>,
/// the project's study files), the sound off as the oracle runs. Its replay's sound cues are compared with the trace frame by frame (the state trace's frame
/// numbers): every start (its sound and whether it loops) and every stop, in their order in the frame. Counted apart: the ambient sounds (their draws are
/// the oracle's second generator's), the speech (the replay runs with the sound off) and the menus' (the replay starts at the first world frame). The
/// pitch, the pan and the volume are the host's (the mixer's, from the voice's place each frame), not compared here.
/// </summary>
public sealed class PropSoundSessionTests
{
    private const string Session = "session30-sconce-20261202", Fixture = "sconce-game01", SoundFile = "baseline-sound.tsv";
    private const int PropSound = 591;

    /// <summary>The sconce's loop starts, stops and starts again where and as the original's does, and every other sound of the session too.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSconcesLoopStartsAndStopsAsTheOriginals()
    {
        if (SessionReplayTests.Load(Session, Fixture) is not { } loaded || SessionReplayTests.ScreenTurns(Session) is not { } turns
            || WalkGameTests.GameFolder() is not { } game)
        {
            return;
        }
        var path = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", Session, SoundFile));
        if (!File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: no {SoundFile} in the session's folder");
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = SessionReplayTests.Mouse(Session) };
        // the trace hooks the calls of the sound starts and stops; with the oracle's sound off the original's start answers -1 and a prop's stop is then not
        // made, and the replay's world answers the same (WalkEntitySoundSeams): the cues are taken with the sound on. The session has no speech, so its
        // talk timing (the other use of the sound-off setting) is not met
        replay.Game.World.SoundOff = false;
        replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        // a stop names its voice: its sound is the one the voice started (Audio__WaveStopDup_ is given the sound's handle and the voice)
        var voices = new Dictionary<int, int>();
        var product = new Dictionary<int, List<string>>();
        foreach (var (frame, cue) in replay.SoundLog.Where(s => s.Cue.Action is CueAction.Play or CueAction.Stop && s.Cue.Voice < WorldSounds.AmbientVoices && s.Cue.SpeechFile is null))
        {
            if (cue.Action == CueAction.Play && cue.Voice > 0)
            {
                voices[cue.Voice] = cue.Sound;
            }
            var sound = cue.Action == CueAction.Play ? cue.Sound : voices.GetValueOrDefault(cue.Voice, cue.Sound);
            (product.TryGetValue(frame, out var list) ? list : product[frame] = []).Add(Line(cue.Action == CueAction.Play, sound, cue.Looping));
        }
        var (original, apart) = Read(path, replay.Played);
        var differences = new List<string>();
        var compared = 0;
        foreach (var frame in original.Keys.Union(product.Keys).Where(f => f <= replay.Played).Order())
        {
            var theirs = original.GetValueOrDefault(frame, []);
            var mine = product.GetValueOrDefault(frame, []).ToArray();
            compared += theirs.Length;
            if (!theirs.SequenceEqual(mine))
            {
                differences.Add($"frame {frame}: original {string.Join(", ", theirs)} / product {string.Join(", ", mine)}");
            }
        }
        var loops = original.Values.SelectMany(v => v).ToList();
        Console.WriteLine($"session 30: {compared} starts and stops of the original's in {replay.Played} frames compared, {differences.Count} frames differ; apart: "
            + string.Join(", ", apart.Select(a => $"{a.Key} {a.Value}")));
        Console.WriteLine(string.Join(Environment.NewLine, differences.Take(40)));
        Assert.True(loops.Count(l => l == Line(true, PropSound, true)) >= 2, "the sconce's loop does not start twice in the original's trace");
        Assert.Contains(Line(false, PropSound, false), loops);
        Assert.Empty(differences);
    }

    private static string Line(bool play, int sound, bool loop) => play ? $"start {sound}{(loop ? " loop" : "")}" : $"stop {sound}";

    // the trace's starts (P, X) and stops (S) by frame up to the replay's last, but the ambient sounds', the speech's and the menus' (counted apart)
    private static (Dictionary<int, string[]> Frames, Dictionary<string, int> Apart) Read(string path, int last)
    {
        var frames = new Dictionary<int, List<string>>();
        var apart = new Dictionary<string, int>();
        string[]? header = null;
        foreach (var line in File.ReadLines(path))
        {
            var cells = line.Split('\t');
            if (line.StartsWith('#'))
            {
                header = [.. cells.Select(c => c.TrimStart('#'))];
                continue;
            }
            if (line.Length == 0)
            {
                continue;
            }
            string At(string name) => cells[Array.IndexOf(header!, name)];
            var frame = int.Parse(At("frame"), CultureInfo.InvariantCulture);
            var group = At("caller") switch
            {
                "PlayAmbients_" or "PlayAmbientsBSP_" => "ambient",
                "CheckSFXQueue_" => "speech",
                _ when frame == 0 => "the menus and the load",
                _ when frame > last => "after the replay's frames",
                _ => null,
            };
            if (group is not null)
            {
                apart[group] = apart.GetValueOrDefault(group) + 1;
                continue;
            }
            var sound = int.Parse(At("sound"), CultureInfo.InvariantCulture);
            var entry = At("kind") switch
            {
                "P" or "X" => Line(true, sound, At("loop") != "0"),
                "S" => Line(false, sound, false),
                _ => null,
            };
            if (entry is not null)
            {
                (frames.TryGetValue(frame, out var list) ? list : frames[frame] = []).Add(entry);
            }
        }
        return (frames.ToDictionary(f => f.Key, f => f.Value.ToArray()), apart);
    }
}

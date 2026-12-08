using System.Globalization;
using WW.Core.Sound;
using WW.Runner.Replay;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The world's sounds against the original's over the user's session: the session's sound trace (<c>baseline-sound.tsv</c>, the project's study files, the oracle's
/// run of baseline-state-v2) against the sound cues the product's replay makes, frame by frame (the state trace's frame numbers), over the frames the replay holds
/// the original (the prefix past the town). Compared: every sound started by the world's rules and the world's screens, by number and order in its frame. Counted
/// apart: the ambient sounds (their draws are the oracle's second generator's, shared with the other forked draws, so their picks and times differ by design),
/// the speech (the replay runs with the sound off, as the oracle did) and the town's, the menus' and the save screen's (the town's turns are compared by the
/// town's tours; the replay reloads through a seam).
/// </summary>
public sealed class SessionSoundTests
{
    private const string SoundFile = "baseline-sound.tsv";
    private const int Held = 3410;

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSessionsSoundsAreTheOriginals()
    {
        if (SessionReplayTests.Load() is not { } loaded || SessionReplayTests.ScreenTurns() is not { } turns || SessionReplayTests.Mouse() is not { } mouse
            || WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: no session, screen turns or mouse motion");
            return;
        }
        var path = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "session-20261104-162948", SoundFile));
        if (!File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: no {SoundFile} in the session's folder");
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = mouse };
        replay.Run(Held, stopWhenAllDiffer: false);
        var product = replay.SoundLog.Where(s => s.Frame <= Held && s.Cue.Action == CueAction.Play && s.Cue.Voice < WorldSounds.AmbientVoices && s.Cue.SpeechFile is null)
            .GroupBy(s => s.Frame).ToDictionary(g => g.Key, g => g.Select(s => s.Cue.Sound).ToArray());
        var (original, apart) = Read(path);
        // the replay's RECORDED SEAM "steered member": in the turn-based fight the original passes the steering (SetPCAOP_ and its sound) in the order's frame, the
        // replay sets the line's steered member at the next frame's start: such a select sound is taken back one frame, and counted
        var steering = 0;
        foreach (var frame in product.Keys.Order().ToList())
        {
            if (product[frame].Contains(InterfaceSounds.SelectMember) && original.GetValueOrDefault(frame - 1, []).Contains(InterfaceSounds.SelectMember)
                && !product.GetValueOrDefault(frame - 1, []).Contains(InterfaceSounds.SelectMember))
            {
                var at = Array.IndexOf(product[frame], InterfaceSounds.SelectMember);
                product[frame - 1] = [.. product.GetValueOrDefault(frame - 1, []), InterfaceSounds.SelectMember];
                product[frame] = [.. product[frame].Take(at), .. product[frame].Skip(at + 1)];
                steering++;
            }
        }
        var differences = new List<string>();
        var compared = 0;
        foreach (var frame in original.Keys.Union(product.Keys).Order())
        {
            var theirs = original.GetValueOrDefault(frame, []);
            var mine = product.GetValueOrDefault(frame, []);
            compared += theirs.Length;
            if (!theirs.SequenceEqual(mine))
            {
                differences.Add($"frame {frame}: original {string.Join(",", theirs)} / product {string.Join(",", mine)}");
            }
        }
        var ambient = replay.SoundLog.Count(s => s.Frame <= Held && s.Cue.Action == CueAction.Play && s.Cue.Voice >= WorldSounds.AmbientVoices);
        Console.WriteLine($"session: {compared} sounds of the original's in {Held} frames compared, {differences.Count} frames differ ({steering} select sounds taken back a frame for the replay's steering seam); apart: {string.Join(", ", apart.Select(a => $"{a.Key} {a.Value}"))}; the product's ambient sounds {ambient}");
        Console.WriteLine(string.Join(Environment.NewLine, differences.Take(60)));
        if (Environment.GetEnvironmentVariable("WW_SOUND_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllLines(Path.Combine(dump, "session-sounds.txt"), differences);
        }
        Assert.True(compared > 0, "no sound of the original's compared");
        Assert.Empty(differences);
    }

    // the started sounds of the trace by frame, but the ambient sounds', the speech's and the town's (counted apart)
    private static (Dictionary<int, int[]> Frames, Dictionary<string, int> Apart) Read(string path)
    {
        var frames = new Dictionary<int, List<int>>();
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
            string At(string name) => cells[Array.IndexOf(header!, name)];
            var frame = int.Parse(At("frame"), CultureInfo.InvariantCulture);
            var caller = At("caller");
            var group = caller switch
            {
                "PlayAmbients_" or "PlayAmbientsBSP_" => "ambient",
                "CheckSFXQueue_" => "speech",
                _ when frame > Held => "after the held frames",
                "Deep6Town_" or "Deep6Main_" or "PressOp_" or "SR_HandleButton_" or "SR_GetDescription_" or "YNReqSpoke_" or "MsgReqSpokeInputStrVerify_" or "ConFig_DoMouseFieldInput_" => "town, menus and save screen",
                _ => null,
            };
            if (group is not null)
            {
                apart[group] = apart.GetValueOrDefault(group) + 1;
                continue;
            }
            if (At("kind") is "P" or "X")
            {
                (frames.TryGetValue(frame, out var list) ? list : frames[frame] = []).Add(int.Parse(At("sound"), CultureInfo.InvariantCulture));
            }
        }
        return (frames.ToDictionary(f => f.Key, f => f.Value.ToArray()), apart);
    }
}

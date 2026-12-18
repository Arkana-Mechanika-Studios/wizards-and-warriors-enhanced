using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Movies;

namespace WW.Host.Common.Languages;

/// <summary>
/// A timing template for a narrated movie's subtitles: the times of its spoken phrases, found in the player's own movie's sound
/// track, as a SubRip file whose cues have no text. A translator writes each cue's words in their language (the Deep7 Workshop's Subtitles dialog, or any
/// subtitle editor) and moves a time where it is off; the English narration is never written (the program ships none of the game's words). A cue left
/// empty shows nothing: the pack check warns of it. The phrases: the track in windows of 50 ms, a window loud when it is within 22 dB of the track's
/// loud level (its 90th percentile), loud runs apart by less than 200 ms joined; runs of 250 ms or less dropped; phrases apart by up to 700 ms joined into
/// one cue up to 6 s; a phrase longer than 7 s split in equal parts; each cue held 200 ms after its sound, at least 1 s, and never into the next.
/// </summary>
// new: v18a; not in the original (the original has no subtitles)
public static class SubtitleTemplate
{
    /// <summary>The narrated movies: the intro and the two endings with a voice (the third ending is silent).</summary>
    public static IReadOnlyList<string> Narrated { get; } = ["intro", "ending1", "ending2"];

    /// <summary>A window of the loudness, milliseconds.</summary>
    public const int WindowMs = 50;

    private const double BelowLoud = 22;
    private const int JoinedGapMs = 200;
    private const int ShortestMs = 250;
    private const int CueGapMs = 700;
    private const int LongestCueMs = 6000;
    private const int SplitOverMs = 7000;
    private const int HeldMs = 200;
    private const int ShortestCueMs = 1000;

    /// <summary>
    /// The SubRip template of <paramref name="movie"/> (<c>intro</c>, <c>ending1</c>, <c>ending2</c>) from the game in <paramref name="game"/>: its cues'
    /// times, no text; null with <paramref name="problem"/> when the movie is no narrated one, not in the game folder or cannot be read.
    /// </summary>
    public static string? Write(IGameFiles game, string movie, out string? problem)
    {
        var cues = Cues(game, movie, out problem);
        return cues is null ? null : Subtitles.Write(cues.Select(c => (c.StartMs, c.EndMs, (IReadOnlyList<string>)[])));
    }

    /// <summary>
    /// The command <c>--subtitle-template MOVIE FILE</c>: writes <paramref name="movie"/>'s template to <paramref name="file"/> (said on
    /// <paramref name="output"/>); the exit code (<see cref="Packs.PackCheck.Clean"/> written, <see cref="Packs.PackCheck.Refused"/> not).
    /// </summary>
    public static int Run(string movie, string? file, IGameFiles game, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (file is null || file.StartsWith("--", StringComparison.Ordinal))
        {
            output.WriteLine("--subtitle-template MOVIE FILE: give the file to write (a pack's subtitles/MOVIE.srt).");
            return Packs.PackCheck.Refused;
        }
        if (Write(game, movie, out var problem) is not { } text)
        {
            output.WriteLine($"No template: {problem}.");
            return Packs.PackCheck.Refused;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, text, new System.Text.UTF8Encoding(false));
        output.WriteLine($"Wrote {file}: {text.Split("-->").Length - 1} cues with their times and no text; write each cue's words in your language.");
        return Packs.PackCheck.Clean;
    }

    /// <summary>The cues' times of <paramref name="movie"/> (<see cref="Write"/>), or null with <paramref name="problem"/>.</summary>
    public static IReadOnlyList<(int StartMs, int EndMs)>? Cues(IGameFiles game, string movie, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(game);
        problem = null;
        if (!Narrated.Contains(movie) || MoviePlayer.Of(movie) is not { } source)
        {
            problem = $"{movie} is not a narrated movie (they are {string.Join(", ", Narrated)})";
            return null;
        }
        return MovieLoudness.Read(game, source.File, source.Track, WindowMs, out problem) is { } loudness ? Cues(loudness) : null;
    }

    /// <summary>The cues' times from a track's loudness (<see cref="MovieLoudness"/>), as the class says.</summary>
    public static IReadOnlyList<(int StartMs, int EndMs)> Cues(IReadOnlyList<double> loudness)
    {
        ArgumentNullException.ThrowIfNull(loudness);
        if (loudness.Count == 0)
        {
            return [];
        }
        var sorted = loudness.Order().ToList();
        var quiet = sorted[(int)(sorted.Count * 0.9)] - BelowLoud;
        // the loud runs, joined over short pauses, the shortest dropped
        var phrases = new List<(int Start, int End)>();
        for (var w = 0; w < loudness.Count; w++)
        {
            if (loudness[w] < quiet)
            {
                continue;
            }
            var start = w;
            while (w < loudness.Count && loudness[w] >= quiet)
            {
                w++;
            }
            var (from, to) = (start * WindowMs, w * WindowMs);
            if (phrases.Count > 0 && from - phrases[^1].End < JoinedGapMs)
            {
                phrases[^1] = (phrases[^1].Start, to);
            }
            else
            {
                phrases.Add((from, to));
            }
        }
        phrases.RemoveAll(p => p.End - p.Start <= ShortestMs);
        // a long phrase in equal parts
        var parts = phrases.SelectMany(p =>
        {
            var n = (p.End - p.Start + SplitOverMs - 1) / SplitOverMs;
            var length = (p.End - p.Start) / Math.Max(1, n);
            return Enumerable.Range(0, Math.Max(1, n)).Select(i => (Start: p.Start + i * length, End: i == n - 1 ? p.End : p.Start + (i + 1) * length));
        }).ToList();
        // phrases close together in one cue up to its longest
        var cues = new List<(int Start, int End)>();
        foreach (var p in parts)
        {
            if (cues.Count > 0 && p.Start - cues[^1].End <= CueGapMs && p.End - cues[^1].Start <= LongestCueMs)
            {
                cues[^1] = (cues[^1].Start, p.End);
            }
            else
            {
                cues.Add(p);
            }
        }
        // held a little after the sound, at least a second, never into the next cue
        return [.. cues.Select((c, i) =>
        {
            var next = i + 1 < cues.Count ? cues[i + 1].Start : int.MaxValue;
            var end = Math.Min(Math.Max(c.End + HeldMs, c.Start + ShortestCueMs), next);
            return (c.Start, Math.Max(end, c.Start + 1));
        })];
    }
}

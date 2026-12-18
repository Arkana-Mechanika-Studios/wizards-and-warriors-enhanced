using System.Globalization;
using System.Text.RegularExpressions;

namespace WW.Localization;

/// <summary>
/// One subtitle of a movie: shown while the movie's frame on screen is at <see cref="StartMs"/> or later and before <see cref="EndMs"/>; its lines as written
/// (one to three; tags dropped); <see cref="Key"/> names it (<c>sub:intro/3</c>: the movie and its place in time order) for the logs and the Workshop.
/// </summary>
/// <param name="Key">The cue's key: <c>sub:MOVIE/N</c>, N its place in time order from 1.</param>
/// <param name="StartMs">When it shows, milliseconds of the movie.</param>
/// <param name="EndMs">When it goes, milliseconds of the movie (after the start).</param>
/// <param name="Lines">Its lines.</param>
/// <param name="Line">The line of the file its times are on (for the check's messages).</param>
// new: not in the original
public sealed record SubtitleCue(string Key, int StartMs, int EndMs, IReadOnlyList<string> Lines, int Line);

/// <summary>
/// A movie's subtitles, read from a language pack's SubRip file (<c>subtitles/intro.srt</c>): its cues in time
/// order and what the reader found wrong. The file: UTF-8 (a byte order mark and CRLF accepted), blocks of a cue number (not trusted: the order is by
/// start time), a times line <c>HH:MM:SS,mmm --&gt; HH:MM:SS,mmm</c> (a '.' for the comma accepted), one or more lines of text and a blank line. Tags
/// (<c>&lt;i&gt;</c>, <c>{\an8}</c>) are dropped with a warning: they are never drawn.
/// </summary>
/// <param name="Movie">The movie's name (<c>intro</c>, <c>ending1</c> ...).</param>
/// <param name="Cues">The cues, by start time (two may overlap: both show).</param>
/// <param name="Findings">Errors (a times line that cannot be read, an end not after its start: the file is not used) and warnings.</param>
// new: not in the original; SubRip, the subtitle format translators' tools (Subtitle Edit, Aegisub, VLC) read and write
public sealed partial record Subtitles(string Movie, IReadOnlyList<SubtitleCue> Cues, IReadOnlyList<LanguageCheck.Finding> Findings)
{
    /// <summary>The most lines a cue should have on screen (more is a warning).</summary>
    public const int MostLines = 3;

    /// <summary>The prefix of a cue's key.</summary>
    public const string KeyPrefix = "sub:";

    /// <summary>Whether the file has an error: a run does not use it, the check refuses its pack.</summary>
    public bool Broken => Findings.Any(f => f.Error);

    /// <summary>The cues showing at <paramref name="ms"/> milliseconds of the movie (start included, end not), in time order.</summary>
    public IReadOnlyList<SubtitleCue> At(double ms) => [.. Cues.Where(c => c.StartMs <= ms && ms < c.EndMs)];

    [GeneratedRegex(@"^\s*(\d{1,3}):([0-5]\d):([0-5]\d)[,.](\d{1,3})\s*-->\s*(\d{1,3}):([0-5]\d):([0-5]\d)[,.](\d{1,3})(?:\s.*)?$")]
    private static partial Regex Times();

    // a tag of HTML's kind (<i>, </b>, <font color=...>) or of the ASS kind ({\an8}, {\i1})
    [GeneratedRegex(@"</?[a-zA-Z][^<>]*>|\{\\[^{}]*\}")]
    private static partial Regex Tag();

    /// <summary>
    /// Reads the SubRip text <paramref name="text"/> of the file <paramref name="where"/> (for the findings) as the subtitles of <paramref name="movie"/>;
    /// with <paramref name="keepEmpty"/> a cue with no text is kept (no lines, no warning: the Deep7 Workshop edits a timing template's empty cues).
    /// </summary>
    public static Subtitles Read(string movie, string where, string text, bool keepEmpty = false)
    {
        var lines = text.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var findings = new List<LanguageCheck.Finding>();
        var cues = new List<(int Start, int End, List<string> Lines, int Line)>();
        var tagged = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim().Length == 0)
            {
                continue;
            }
            // a block: its number (skipped when it is one), its times, its text up to a blank line
            var first = i;
            if (lines[i].Trim().All(char.IsAsciiDigit) && i + 1 < lines.Length)
            {
                i++;
            }
            var match = Times().Match(lines[i]);
            var block = new List<string>();
            var timesLine = i + 1;
            for (i++; i < lines.Length && lines[i].Trim().Length > 0; i++)
            {
                block.Add(lines[i]);
            }
            if (!match.Success)
            {
                findings.Add(new(true, $"{where}:{timesLine}", $"the cue at line {first + 1} has no times line \"00:00:01,000 --> 00:00:02,500\" (found \"{Shorten(lines[timesLine - 1])}\")"));
                continue;
            }
            var (start, end) = (Ms(match, 1), Ms(match, 5));
            if (end <= start)
            {
                findings.Add(new(true, $"{where}:{timesLine}", $"the cue ends at {Shown(end)}, not after its start {Shown(start)}"));
                continue;
            }
            var shown = block.Select(l => Tag().Replace(l, "")).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            tagged |= block.Any(l => Tag().IsMatch(l));
            if (shown.Count == 0 && !keepEmpty)
            {
                findings.Add(new(false, $"{where}:{timesLine}", "the cue has no text: it shows nothing"));
                continue;
            }
            if (shown.Count > MostLines)
            {
                findings.Add(new(false, $"{where}:{timesLine}", $"the cue has {shown.Count} lines: more than {MostLines} cover the picture"));
            }
            cues.Add((start, end, shown, timesLine));
        }
        if (tagged)
        {
            findings.Add(new(false, where, "tags such as <i> or {\\an8} are not drawn: they are left out"));
        }
        if (cues.Count == 0 && !findings.Any(f => f.Error))
        {
            findings.Add(new(false, where, "the file holds no cue"));
        }
        var ordered = cues.OrderBy(c => c.Start).ThenBy(c => c.Line).Select((c, n) => new SubtitleCue($"{KeyPrefix}{movie}/{n + 1}", c.Start, c.End, c.Lines, c.Line));
        return new Subtitles(movie, [.. ordered], findings);
    }

    /// <summary>
    /// The SubRip text of <paramref name="cues"/> (each its times and lines; no lines: an empty cue, as a timing template writes it), numbered from 1 in the
    /// order given, UTF-8 lines ending in LF, a blank line after each.
    /// </summary>
    public static string Write(IEnumerable<(int StartMs, int EndMs, IReadOnlyList<string> Lines)> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var text = new System.Text.StringBuilder();
        var number = 0;
        foreach (var (start, end, lines) in cues)
        {
            text.Append(++number).Append('\n').Append(Shown(start)).Append(" --> ").Append(Shown(end)).Append('\n');
            foreach (var line in lines.Where(l => l.Trim().Length > 0))
            {
                text.Append(line.Trim()).Append('\n');
            }
            text.Append('\n');
        }
        return text.ToString();
    }

    /// <summary>A time as a SubRip file writes it: <c>00:01:02,500</c>.</summary>
    public static string Shown(int ms) =>
        string.Create(CultureInfo.InvariantCulture, $"{ms / 3_600_000:00}:{ms / 60_000 % 60:00}:{ms / 1000 % 60:00},{ms % 1000:000}");

    // the times of a match's four groups from `at` (hours, minutes, seconds, milliseconds: "5" is 500 ms, as "0.5" s)
    private static int Ms(Match m, int at)
    {
        int N(int g) => int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
        var fraction = m.Groups[at + 3].Value;
        var ms = N(at + 3) * (fraction.Length == 1 ? 100 : fraction.Length == 2 ? 10 : 1);
        return (((N(at) * 60) + N(at + 1)) * 60 * 1000) + (N(at + 2) * 1000) + ms;
    }

    // a line for a message, at most 40 characters
    private static string Shorten(string line) => line.Length <= 40 ? line.Trim() : line[..40].Trim() + "...";
}

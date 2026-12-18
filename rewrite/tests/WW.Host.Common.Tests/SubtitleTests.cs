using System.IO.Compression;
using System.Text;
using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Recording;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Movies;

namespace WW.Host.Common.Tests;

/// <summary>
/// A language pack's movie subtitles and movies without the game: the SubRip reader, the cue of a frame's time, the
/// subtitle drawn over a movie's picture on the software canvas, the setting, and the pack check's and the run's reading of the files (a folder and a zip).
/// The game-needing runs (the picture of a cue, a pack's movie played, the check's decoding) are WW.Host.Tests' MovieShotTests.
/// </summary>
// new: tests Subtitles, SubtitleLayout, MoviePainter's subtitle, PackMovies, PackSettings.Subtitles and the subtitles row
public sealed class SubtitleTests : IDisposable
{
    private const string Version = "1.2.0";
    private readonly string _root = Directory.CreateTempSubdirectory("ww-subtitles-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// A file as translators' tools write it reads whole: a byte order mark, CRLF, times with a comma or a point, several lines, a cue number that lies (the
    /// order is by start time, and the keys follow it), tags dropped with a warning; cues that overlap both show.
    /// </summary>
    [Fact]
    public void ASubRipFileReadsItsCuesInTimeOrder()
    {
        var text = "﻿1\r\n00:00:05,000 --> 00:00:07,250\r\nThe second words\r\n\r\n7\r\n00:00:01.5 --> 00:00:06,000\r\n<i>First</i> words,\r\n{\\an8}on two lines\r\n\r\n";
        var subtitles = Subtitles.Read("intro", "subtitles/intro.srt", text);
        Assert.False(subtitles.Broken);
        Assert.Equal(["sub:intro/1", "sub:intro/2"], subtitles.Cues.Select(c => c.Key));
        Assert.Equal((1500, 6000, 6), (subtitles.Cues[0].StartMs, subtitles.Cues[0].EndMs, subtitles.Cues[0].Line));
        Assert.Equal(["First words,", "on two lines"], subtitles.Cues[0].Lines);
        Assert.Equal((5000, 7250), (subtitles.Cues[1].StartMs, subtitles.Cues[1].EndMs));
        Assert.Single(subtitles.Findings, f => !f.Error && f.Text.Contains("not drawn", StringComparison.Ordinal));
        Assert.Equal(["sub:intro/1", "sub:intro/2"], subtitles.At(5500).Select(c => c.Key));     // the overlap: both
        Assert.Equal("01:02:03,045", Subtitles.Shown(3_723_045));
    }

    /// <summary>A times line that cannot be read, or an end not after its start, is an error naming the line; four lines are a warning; an empty file says so.</summary>
    [Fact]
    public void ABrokenSubRipFileSaysWhereAndWhy()
    {
        var bad = Subtitles.Read("ending1", "subtitles/ending1.srt", "1\n00:00:01 -> 00:00:02\nWords\n\n2\n00:00:05,000 --> 00:00:04,000\nMore\n");
        Assert.True(bad.Broken);
        Assert.Equal(["subtitles/ending1.srt:2", "subtitles/ending1.srt:6"], bad.Findings.Where(f => f.Error).Select(f => f.Where));
        Assert.Contains("no times line", bad.Findings[0].Text, StringComparison.Ordinal);
        Assert.Contains("not after its start", bad.Findings[1].Text, StringComparison.Ordinal);
        var tall = Subtitles.Read("intro", "x.srt", "1\n00:00:01,000 --> 00:00:02,000\na\nb\nc\nd\n");
        Assert.False(tall.Broken);
        Assert.Contains(tall.Findings, f => f.Text.Contains("4 lines", StringComparison.Ordinal));
        Assert.Contains(Subtitles.Read("intro", "x.srt", "").Findings, f => f.Text.Contains("no cue", StringComparison.Ordinal));
    }

    /// <summary>
    /// A cue shows from its start (included) to its end (not): the frame on screen's time, at the intro's 30 frames a second and the endings' 29.97, decides;
    /// two cues at once: the later one above.
    /// </summary>
    [Fact]
    public void TheCueOfAFrameIsTheOneAtItsTime()
    {
        var subtitles = Subtitles.Read("intro", "x.srt", "1\n00:00:01,000 --> 00:00:02,000\nFirst\n\n2\n00:00:01,500 --> 00:00:03,000\nSecond\n");
        Assert.Equal(1000, MoviePlayer.TimeOf(30, 30, 1));
        Assert.Equal(1001, MoviePlayer.TimeOf(30, 30000, 1001), 6);
        Assert.Empty(subtitles.At(MoviePlayer.TimeOf(29, 30, 1)));             // 966.7 ms: not yet
        Assert.Single(subtitles.At(MoviePlayer.TimeOf(30, 30, 1)));            // 1000 ms: its start
        Assert.Empty(subtitles.At(MoviePlayer.TimeOf(29, 30000, 1001)));       // 967.6 ms at 29.97
        Assert.Single(subtitles.At(MoviePlayer.TimeOf(30, 30000, 1001)));      // 1001 ms
        Assert.Equal(["Second", "First"], MenuHost.Caption(subtitles, 1600, null)!.Lines);
        Assert.Equal(["Second"], MenuHost.Caption(subtitles, 2000, null)!.Lines);  // the first's end: gone
        Assert.Null(MenuHost.Caption(subtitles, 3000, null));
        Assert.Null(MenuHost.Caption(null, 1600, null));
    }

    /// <summary>
    /// The subtitle over a grey picture: the band at the picture's foot is darker, its letters (white, outlined) inside the band and the safe area, nothing
    /// changed above it or beside the picture; on a wide and a tall window alike. A line too wide for the picture is broken at a space.
    /// </summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(800, 1000)]
    [InlineData(640, 480)]
    public void TheSubtitleIsDrawnInABandAtThePicturesFoot(int width, int height)
    {
        var grey = new TextureImage(320, 240, [.. Enumerable.Range(0, 320 * 240).SelectMany(_ => new byte[] { 128, 128, 128, 255 })]);
        var plain = Painted(width, height, grey, null);
        var caption = new MovieCaption(["A lantern burns in the dark hall, and the night is long."], FontSet.Default);
        var titled = Painted(width, height, grey, caption);
        var scale = Math.Min(width / 320f, height / 240f);
        var (left, top) = ((width - (320 * scale)) / 2, (height - (240 * scale)) / 2);
        var laid = SubtitleLayout.Lay(caption, left, top, 320 * scale, 240 * scale, 1)!;
        Assert.Equal(2, laid.Runs.Count);                                       // broken at a space: two lines
        var (bright, outside) = (0, 0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (a, b) = (Pixel(plain, x, y), Pixel(titled, x, y));
                var inBand = y >= laid.Band.Y0 && y <= laid.Band.Y1 && x >= left && x < left + (320 * scale);
                if (!inBand)
                {
                    outside += a == b ? 0 : 1;
                    continue;
                }
                if (b.R > 200)
                {
                    bright++;
                    Assert.InRange(x, left + (320 * scale * 0.05f) - 2, left + (320 * scale * 0.95f) + 2);    // the safe area
                }
            }
        }
        Assert.Equal(0, outside);
        Assert.True(bright > 200, $"{bright} letter pixels");
        Assert.True(laid.Band.Y1 <= top + (240 * scale) && laid.Band.Y0 > top + (240 * scale * 0.6f), $"band {laid.Band}");
        Assert.Equal((64, 64, 64), Pixel(titled, (int)left + 2, laid.Band.Y1));                    // the band: half black
    }

    /// <summary>The setting is on by default, the Display page's row turns it off and on, the file keeps it, and a file without it reads as on.</summary>
    [Fact]
    public void TheSubtitlesSettingIsOnByDefaultAndItsRowTurnsItOff()
    {
        var settings = new GameSettings();
        Assert.True(settings.Packs.Subtitles);
        var row = SettingRows.All.Single(r => r.Id == "subtitles");
        Assert.Equal(("Display", "Movie subtitles", "on"), (row.Page, row.Label, row.Value(settings)));
        var off = row.Step(settings, 1);
        Assert.False(off.Packs.Subtitles);
        Assert.Equal("off", row.Value(off));
        Assert.False(GameSettingsJson.FromJson(GameSettingsJson.ToJson(off), out _).Packs.Subtitles);
        Assert.True(GameSettingsJson.FromJson("""{ "packs": { "language": "ru" } }""", out _).Packs.Subtitles);
        Assert.True(row.Restore(off, settings).Packs.Subtitles);
        // after the language row, which the host puts after the interface text
        var rows = SettingRows.WithLanguage(SettingRows.Of(0), SettingRows.LanguageRow([]));
        Assert.Equal(["interfaceText", "language", "subtitles"], rows.SkipWhile(r => r.Id != "interfaceText").Take(3).Select(r => r.Id));
    }

    /// <summary>
    /// The pack check: a subtitle file with an error refuses the pack (the file and line named), one of a movie the game does not have is a warning, a movie of
    /// another revision or no movie at all refuses it, and without the game's player the frames are said not to be checked.
    /// </summary>
    [Fact]
    public void ThePackCheckRefusesABrokenSubtitleOrMovie()
    {
        var good = Pack("good", ("subtitles/intro.srt", "1\n00:00:01,000 --> 00:00:02,000\nOur words\n"), ("subtitles/credits.srt", "1\n00:00:01,000 --> 00:00:02,000\nx\n"));
        var (code, lines) = Check(good);
        Assert.Equal(PackCheck.Warnings, code);
        Assert.Contains(lines, l => l.StartsWith("warning: subtitles/credits.srt: no movie is called credits", StringComparison.Ordinal));

        var (broken, brokenLines) = Check(Pack("broken", ("subtitles/ending2.srt", "1\n00:00:03,000 --> 00:00:02,000\nWords\n")));
        Assert.Equal(PackCheck.Refused, broken);
        Assert.Contains("refused: subtitles/ending2.srt:2: the cue ends at 00:00:02,000, not after its start 00:00:03,000", brokenLines);

        var older = Pack("older", ("movies/intro.bik", "BIKh" + new string('\0', 60)));
        var (olderCode, olderLines) = Check(older);
        Assert.Equal(PackCheck.Refused, olderCode);
        Assert.Contains(olderLines, l => l.StartsWith("refused: movies/intro.bik cannot be played: movies/intro.bik: a Bink 1 movie of revision h", StringComparison.Ordinal));
        var (_, otherLines) = Check(Pack("other", ("movies/intro.bik", "RIFF....AVI LIST")));
        Assert.Contains(otherLines, l => l.Contains("not a Bink movie", StringComparison.Ordinal));
        var (_, namedLines) = Check(Pack("named", ("movies/credits.bik", "BIKi")));
        Assert.Contains(namedLines, l => l.StartsWith("warning: movies/credits.bik: the game has no movie of that name", StringComparison.Ordinal));
    }

    /// <summary>
    /// A run reads a pack's subtitles and movies, from a folder or a zip alike: a subtitle file with an error is left out (the log says why, the movie plays
    /// without), a movie the reader refuses is left out (the game's plays), a good one is kept and read from the zip whole into memory, its bytes the file's.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARunReadsThePacksSubtitlesAndMovies(bool zip)
    {
        var movie = new byte[] { (byte)'B', (byte)'I', (byte)'K', (byte)'i', 1, 2, 3, 4, 5 };
        var folder = Pack("run", ("subtitles/intro.srt", "1\n00:00:01,000 --> 00:00:02,000\nOur words\n"), ("subtitles/ending1.srt", "1\nnot a time\nWords\n"),
            ("movies/intro.bik", "BIKb"));
        File.WriteAllBytes(Path.Combine(folder, "movies", "book.bik"), movie);
        var path = folder;
        if (zip)
        {
            path = folder + ".zip";
            ZipFile.CreateFromDirectory(folder, path, CompressionLevel.NoCompression, includeBaseDirectory: false);
        }
        var pack = Packs.Pack.Read(path, Version);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        Assert.Equal(["subtitles", "movies"], pack.Manifest!.Capabilities);       // inferred from the files of a manifest without capabilities
        var log = new List<string>();
        var read = PackMovies.Read(PackFiles.Open(path, out _)!, pack.Manifest, log.Add);
        Assert.Equal(["intro"], read.Subtitled);
        Assert.Equal(["Our words"], read.SubtitlesOf("intro")!.At(1500)[0].Lines);
        Assert.Null(read.SubtitlesOf("ending1"));
        Assert.Equal(["book.bik"], read.Replaced);
        Assert.Contains(log, l => l.StartsWith("movie: the language pack's subtitles/ending1.srt is not used", StringComparison.Ordinal));
        Assert.Contains(log, l => l.StartsWith("movie: the language pack's movies/intro.bik is not played (a Bink 1 movie of revision b", StringComparison.Ordinal));
        using var stream = PackFiles.Open(path, out _)!.OpenRead("movies/book.bik");
        Assert.True(stream.CanSeek);
        var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        Assert.Equal(movie, bytes.ToArray());
    }

    // a language pack folder of a Darklands-style manifest (capabilities from its files) and these files
    private string Pack(string name, params (string File, string Text)[] files)
    {
        var folder = Path.Combine(_root, name);
        foreach (var (file, text) in files.Prepend(("pack.json", """{ "language": "en", "name": "Test" }""")))
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
        return folder;
    }

    // the checker's exit code and lines, without a game folder
    private static (int Code, string[] Lines) Check(string path)
    {
        var output = new StringWriter();
        var code = PackCheck.Run(path, Version, output);
        return (code, output.ToString().Split(Environment.NewLine));
    }

    private static Framebuffer Painted(int width, int height, TextureImage picture, MovieCaption? caption)
    {
        var screen = new Framebuffer(width, height);
        MoviePainter.Paint(new FramebufferCanvas(screen), 1, picture, UiScaling.Smooth, caption);
        return screen;
    }

    private static (int R, int G, int B) Pixel(Framebuffer picture, int x, int y)
    {
        var at = ((y * picture.Width) + x) * 4;
        return (picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]);
    }
}

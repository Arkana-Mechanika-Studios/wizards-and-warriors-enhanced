using System.IO.Compression;
using System.Text;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// A language pack's subtitles and movie in the program: <c>--play-movie NAME --shot-at TIME FILE</c> draws the movie's
/// picture at a time, without a window, with the pack's subtitle; the pack check reads its movie whole. The test packs are made in a temp folder: our own
/// words, and the player's own <c>intro.bik</c> copied in as the pack's <c>book.bik</c> (never committed). NOT RUN without the game folder; the GPU canvas's
/// part NOT RUN without a GPU device.
/// </summary>
// new: no original counterpart; tests MovieRun, PackMovies, the subtitle's drawing on both canvases and the check's movie lines
public sealed class MovieShotTests : IDisposable
{
    private const string Size = "640x480";
    private const int Width = 640, Height = 480;
    private const string Cue = "1\n00:00:19,000 --> 00:00:21,000\nOur own test words\n\n2\n00:00:30,000 --> 00:00:31,000\nLater words\n";
    private readonly string _root = Directory.CreateTempSubdirectory("ww-movieshot-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// The cue from 19 to 21 s is drawn at 20 s in the band at the picture's foot (the rest of the picture as without the pack), and nothing at 25 s (the
    /// cue at 30 s not yet), by the software canvas and by the GPU canvas; with the setting off, the picture is the one without the pack.
    /// </summary>
    [Fact]
    public void ACueIsDrawnAtItsTimeAndGoneAfterIt()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var pack = Pack("subtitled", ("subtitles/intro.srt", Cue));
        var off = Path.Combine(_root, "off.json");
        File.WriteAllText(off, """{ "packs": { "subtitles": false } }""");
        foreach (var gpu in new[] { false, true })
        {
            var renderer = gpu ? "gpu" : "cpu";
            var (plain, _) = Shots(game, "intro", null, null, gpu, 20, 25);
            var (titled, output) = Shots(game, "intro", pack, null, gpu, 20, 25);
            if (gpu && output.Contains("no GPU renderer", StringComparison.Ordinal))
            {
                Console.WriteLine("NOT RUN: the GPU canvas's part needs a GPU device");
                break;
            }
            Assert.Contains("subtitle \"Our own test words\"", output, StringComparison.Ordinal);
            var changed = Rows(plain[0], titled[0]);
            Assert.True(changed.Count > 10, $"{renderer}: the subtitle changed {changed.Count} rows");
            Assert.True(changed.Min() > Height * 0.75 && changed.Max() < Height, $"{renderer}: the rows changed are {changed.Min()} to {changed.Max()}, not the picture's foot");
            Assert.Equal(plain[1], titled[1]);                                  // 25 s: no cue shows
            var (offShots, offOutput) = Shots(game, "intro", pack, off, gpu, 20);
            Assert.Contains("the setting turns them off", offOutput, StringComparison.Ordinal);
            Assert.Equal(plain[0], offShots[0]);
        }
    }

    /// <summary>
    /// A pack's <c>movies/book.bik</c> plays in place of the game's: ending 1 at 20 s is the intro's picture (the copy's), from a folder and from a zip alike,
    /// with the pack's subtitle; the check reads it whole and warns that ending 2 has no sound track in it. A copy cut short: the check refuses the pack, and a
    /// run plays the game's own ending with a line that says why.
    /// </summary>
    [Fact]
    public void APacksMovieIsPlayedInPlaceOfTheGames()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var intro = Path.Combine(game, "movie", "intro.bik");
        var pack = Pack("dubbed", ("subtitles/ending1.srt", Cue));
        File.Copy(intro, Path.Combine(pack, "movies", "book.bik"));
        var zip = pack + ".zip";
        ZipFile.CreateFromDirectory(pack, zip, CompressionLevel.NoCompression, includeBaseDirectory: false);

        var (introShots, _) = Shots(game, "intro", null, null, false, 20);
        var (subtitledIntro, _) = Shots(game, "intro", Pack("introsubs", ("subtitles/intro.srt", Cue)), null, false, 20);
        var (folderShots, folderOutput) = Shots(game, "ending1", pack, null, false, 20);
        Assert.Contains("movie: ending1 plays the language pack's movies/book.bik", folderOutput, StringComparison.Ordinal);
        Assert.Equal(subtitledIntro[0], folderShots[0]);                       // the intro's picture, the same subtitle
        var (zipShots, zipOutput) = Shots(game, "ending1", zip, null, false, 20);
        Assert.Contains("movie: ending1 plays the language pack's movies/book.bik", zipOutput, StringComparison.Ordinal);
        Assert.Equal(folderShots[0], zipShots[0]);
        Assert.NotEqual(introShots[0], folderShots[0]);

        var (checkCode, check) = HostProcess.Exited("WW.Host.Sdl.dll", true, "--check-language-pack", pack, "--game", game, "--settings", Path.Combine(_root, "none.json"));
        Assert.True(checkCode == 1, check);
        Assert.Contains("warning: movies/book.bik has no sound track 1: ending 2 will be silent", check, StringComparison.Ordinal);
        Assert.Contains("note: movies/book.bik: 320 x 240, 30 frames a second, 3899 frames (2:10.0), sound tracks 0, every frame decoded", check, StringComparison.Ordinal);

        var cut = Pack("cut");
        using (var source = File.OpenRead(intro))
        {
            var bytes = new byte[300_000];
            source.ReadExactly(bytes);
            File.WriteAllBytes(Path.Combine(cut, "movies", "book.bik"), bytes);
        }
        var (cutCode, cutCheck) = HostProcess.Exited("WW.Host.Sdl.dll", true, "--check-language-pack", cut, "--game", game, "--settings", Path.Combine(_root, "none.json"));
        Assert.True(cutCode == 2, cutCheck);
        Assert.Contains("refused: movies/book.bik cannot be played: movies/book.bik: the file is cut short", cutCheck, StringComparison.Ordinal);
        var (gameEnding, _) = Shots(game, "ending1", null, null, false, 20);
        var (cutShots, cutOutput) = Shots(game, "ending1", cut, null, false, 20);
        Assert.Contains("movie: the language pack's movies/book.bik is not played", cutOutput, StringComparison.Ordinal);
        Assert.Equal(gameEnding[0], cutShots[0]);
    }

    // the game folder, or null (NOT RUN)
    private static string? Game()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (!string.IsNullOrEmpty(game) && Directory.Exists(game))
        {
            return game;
        }
        Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the movie shots need WW_GAME_DIR");
        Console.WriteLine("NOT RUN: the movie shots need WW_GAME_DIR");
        return null;
    }

    // the movie's pictures at those seconds (RGB), drawn with the pack (null: none) and the settings file (null: none there), and the run's output
    private (List<byte[]> Shots, string Output) Shots(string game, string movie, string? pack, string? settings, bool gpu, params int[] seconds)
    {
        var folder = Path.Combine(_root, "shots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        List<string> arguments = ["--play-movie", movie, "--game", game, "--settings", settings ?? Path.Combine(_root, "none.json"), "--size", Size,
            "--renderer", gpu ? "gpu" : "cpu", "--no-sound"];
        if (pack is not null)
        {
            arguments.AddRange(["--language-pack", pack]);
        }
        var files = seconds.Select(s => Path.Combine(folder, $"{s}.png")).ToList();
        foreach (var (s, file) in seconds.Zip(files))
        {
            arguments.AddRange(["--shot-at", s.ToString(System.Globalization.CultureInfo.InvariantCulture), file]);
        }
        try
        {
            var output = HostProcess.Output("WW.Host.Sdl.dll", !gpu, [.. arguments]);
            var shots = files.Select(f => HostPng.Read(f)).Select(p =>
            {
                Assert.Equal((Width, Height), (p.Width, p.Height));
                return p.Rgb;
            }).ToList();
            return (shots, output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // the rows where two pictures differ
    private static List<int> Rows(byte[] a, byte[] b) =>
        [.. Enumerable.Range(0, Height).Where(y => !a.AsSpan(y * Width * 3, Width * 3).SequenceEqual(b.AsSpan(y * Width * 3, Width * 3)))];

    // a language pack folder (Darklands-style manifest: its capabilities from its files) with these files and an empty movies folder
    private string Pack(string name, params (string File, string Text)[] files)
    {
        var folder = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(folder, "movies"));
        foreach (var (file, text) in files.Prepend(("pack.json", """{ "language": "en", "name": "Movie test" }""")))
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
        return folder;
    }
}

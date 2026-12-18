using WW.Content.Movies;
using WW.Runner.Movies;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The movies' player: the frames its clock reaches, the picture and the sound it hands the host, each ending's sound track.</summary>
public sealed class MoviePlayerTests
{
    private static FolderGameFiles? Files()
    {
        if (WalkGameTests.GameFolder() is { } game)
        {
            return new FolderGameFiles(game);
        }
        Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the movies' player needs WW_GAME_DIR");
        Console.WriteLine("NOT RUN: the movies' player needs WW_GAME_DIR");
        return null;
    }

    /// <summary>
    /// The intro plays at its 30 frames a second: the first frame at once with the sound that comes ahead of the picture (17,280 samples), no new picture
    /// before the next frame's time, 31 frames after a second; the picture is the decoder's colours of the last frame shown.
    /// </summary>
    [Fact]
    public void TheIntroPlaysAtItsRateWithItsSound()
    {
        if (Files() is not { } files)
        {
            return;
        }
        using var movie = MoviePlayer.Intro(files, out var problem);
        Assert.True(movie is not null, problem);
        Assert.Equal((3899, 22050, 1, 0, false), (movie.FrameCount, movie.SampleRate, movie.Channels, movie.Shown, movie.Ended));
        Assert.Equal((320, 240), (movie.Picture.Width, movie.Picture.Height));
        Assert.All(movie.Picture.Rgba.Chunk(4), pixel => Assert.Equal(new byte[] { 0, 0, 0, 255 }, pixel));
        Assert.True(movie.Turn(0));
        Assert.Equal(1, movie.Shown);
        Assert.Equal(17280, movie.TakeSound().Length);
        Assert.Empty(movie.TakeSound());
        Assert.False(movie.Turn(20));               // frame 1 is due at 33.3 ms
        Assert.True(movie.Turn(20));
        Assert.Equal(2, movie.Shown);
        for (var turn = 0; turn < 10; turn++)
        {
            movie.Turn(96);
        }
        Assert.Equal(31, movie.Shown);              // a second in: frame 0 and thirty more
        Assert.False(movie.Ended);

        using var file = BinkFile.Open(files.Open(MoviePlayer.IntroFile), "intro");
        var video = new BinkVideo(file.Width, file.Height, MoviePlayer.PlayerTables(files), "intro");
        for (var frame = 0; frame < movie.Shown; frame++)
        {
            video.Decode(file.ReadFrame(frame).Picture.Span);
        }
        var expected = new byte[movie.Picture.Rgba.Length];
        BinkColour.ToRgba(video, expected);
        Assert.Equal(expected, movie.Picture.Rgba);
    }

    /// <summary>
    /// A turn decodes no frame past its last: a scripted run's ten frames stay ten when one slow turn reaches many more (a loaded machine; the host test of
    /// the front end once read 11 of 3899 frames), and the frames come on again without the bound.
    /// </summary>
    // new: Tools 1 (2026-12-04)
    [Fact]
    public void ATurnStopsAtItsLastFrame()
    {
        if (Files() is not { } files)
        {
            return;
        }
        using var movie = MoviePlayer.Intro(files, out var problem);
        Assert.True(movie is not null, problem);
        Assert.True(movie.Turn(300, last: 10));      // eleven frames due, ten shown
        Assert.Equal(10, movie.Shown);
        Assert.False(movie.Turn(300, last: 10));
        Assert.Equal(10, movie.Shown);
        Assert.True(movie.Turn(0));
        Assert.Equal(19, movie.Shown);               // 600 ms: frame 0 and eighteen more
    }

    /// <summary>
    /// The endings share one movie and differ by their sound track: the first ending's is track 0 (mono), the second's track 1 (stereo), the third asks
    /// for a track the file does not have and plays without sound, as the original's player finds none; a number outside 1 to 3 plays the first's.
    /// </summary>
    [Fact]
    public void AnEndingsMovieHasItsOwnSoundTrack()
    {
        if (Files() is not { } files)
        {
            return;
        }
        (int Rate, int Channels, int FirstSamples)[] expected = [(11025, 1, 8640), (11025, 2, 17280), (0, 0, 0), (11025, 1, 8640)];
        int[] endings = [1, 2, 3, 9];
        for (var i = 0; i < endings.Length; i++)
        {
            using var movie = MoviePlayer.Ending(files, endings[i], out var problem);
            Assert.True(movie is not null, problem);
            Assert.Equal(4902, movie.FrameCount);
            Assert.True(movie.Turn(0));
            Assert.Equal(expected[i], (movie.SampleRate, movie.Channels, movie.TakeSound().Length));
        }
    }

    /// <summary>
    /// A movie that is not in the folder, or a file that is no movie of the game's kind, is not played and says why; a damaged or cut movie ends
    /// where it breaks with its reason, without an error.
    /// </summary>
    [Fact]
    public void AMovieThatCannotPlayIsReported()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ww-movie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "movie"));
        try
        {
            Assert.Null(MoviePlayer.Intro(new FolderGameFiles(folder), out var missing));
            Assert.Contains("not in the game folder", missing);
            File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), new byte[100]);
            Assert.Null(MoviePlayer.Intro(new FolderGameFiles(folder), out var wrong));
            Assert.Contains("not a Bink movie", wrong);
            // another revision of Bink 1, and Bink 2, are refused by name (only revision i, the game's own kind, is read)
            File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), [(byte)'B', (byte)'I', (byte)'K', (byte)'h', .. new byte[96]]);
            Assert.Null(MoviePlayer.Intro(new FolderGameFiles(folder), out var older));
            Assert.Contains("revision h", older);
            File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), [(byte)'K', (byte)'B', (byte)'2', (byte)'j', .. new byte[96]]);
            Assert.Null(MoviePlayer.Intro(new FolderGameFiles(folder), out var bink2));
            Assert.Contains("Bink 2", bink2);
            if (Files() is { } files)
            {
                File.WriteAllBytes(Path.Combine(folder, BinkTables.PlayerFile), files.Read(BinkTables.PlayerFile));
                using var real = files.Open(MoviePlayer.IntroFile);
                var bytes = new byte[200_000];
                real.ReadExactly(bytes);
                // the real intro cut after its first frames: refused at once, as a cut copy is
                File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), bytes);
                Assert.Null(MoviePlayer.Intro(new FolderGameFiles(folder), out var cut));
                Assert.Contains("cut short", cut);
                // its head made to say four frames, the second frame's bytes overwritten: the movie shows its first frame and ends where it breaks
                BitConverter.TryWriteBytes(bytes.AsSpan(8), 4);
                var second = (int)(BitConverter.ToUInt32(bytes, 44 + 12 + 4) & ~1u);
                bytes.AsSpan(second + 4, 80).Fill(0xA7);
                File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), bytes);
                using var damaged = MoviePlayer.Intro(new FolderGameFiles(folder), out var problem);
                Assert.True(damaged is not null, problem);
                Assert.True(damaged.Turn(0));
                damaged.Turn(600_000);
                Assert.True(damaged.Ended && damaged.Shown < damaged.FrameCount, $"{damaged.Shown} frames shown");
                Assert.NotNull(damaged.Problem);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// A movie whose folder has no Bink player, a file that is no library in its place, or a player of another build (its bytes changed), is skipped and
    /// says why: the format's tables come from the game's own player. With the game's player beside it, the same movie plays.
    /// </summary>
    [Fact]
    public void AMovieWithoutTheGamesPlayerIsSkipped()
    {
        if (Files() is not { } files)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "ww-movie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "movie"));
        try
        {
            using (var real = files.Open(MoviePlayer.IntroFile))
            {
                var bytes = new byte[200_000];
                real.ReadExactly(bytes);
                BitConverter.TryWriteBytes(bytes.AsSpan(8), 4);        // the head made to say four frames: a whole movie of them
                File.WriteAllBytes(Path.Combine(folder, MoviePlayer.IntroFile), bytes);
            }
            var copy = new FolderGameFiles(folder);
            Assert.Null(MoviePlayer.Intro(copy, out var missing));
            Assert.Contains($"{BinkTables.PlayerFile} (RAD's Bink player, whose tables decode the movies) is not in the game folder", missing);
            var dll = Path.Combine(folder, BinkTables.PlayerFile);
            File.WriteAllBytes(dll, new byte[100]);
            Assert.Null(MoviePlayer.Intro(copy, out var notALibrary));
            Assert.Contains("is not the version of RAD's Bink player the game ships (it is no 32-bit Windows library)", notALibrary);
            var player = files.Read(BinkTables.PlayerFile);
            var other = player.ToArray();
            for (var i = other.Length / 2; i < other.Length; i++)
            {
                other[i] ^= 0x55;
            }
            File.WriteAllBytes(dll, other);
            Assert.Null(MoviePlayer.Intro(copy, out var otherBuild));
            Assert.Contains("is not the version of RAD's Bink player the game ships", otherBuild);
            File.WriteAllBytes(dll, player);
            using var plays = MoviePlayer.Intro(copy, out var problem);
            Assert.True(plays is not null, problem);
            Assert.True(plays.Turn(0));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

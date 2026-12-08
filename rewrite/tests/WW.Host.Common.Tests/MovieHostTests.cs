using WW.Runner.Assets;
using WW.Runner.Movies;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>The host's side of a movie: the sound queued to the mixer while it plays, and the picture's place and size on the screen.</summary>
public sealed class MovieHostTests
{
    /// <summary>Any key (a printable one, an arrow, Escape) or a click leaves a movie; no input leaves it playing (the registered deviation from the original's Escape only).</summary>
    [Fact]
    public void AnyKeyOrAClickLeavesAMovie()
    {
        Assert.False(MenuHost.LeavesMovie("", null, false));
        Assert.True(MenuHost.LeavesMovie("", "Escape", false));
        Assert.True(MenuHost.LeavesMovie("a", "A", false));
        Assert.True(MenuHost.LeavesMovie("", "Left", false));
        Assert.True(MenuHost.LeavesMovie("", null, true));
    }

    /// <summary>
    /// Queued samples come out in order, a mono track on both sides and a stereo track's channels each on its side, under the master volume; an empty queue
    /// is silent and the sound goes on where it was when more is queued.
    /// </summary>
    [Fact]
    public void AStreamedSoundPlaysFromItsQueue()
    {
        var mixer = new SoundMixer(1);
        var mono = new StreamedSound(100, 1);
        mixer.Stream = mono;
        mono.Add([16384, -16384, 8192]);
        var output = new float[8];
        mixer.Mix(output, 100, master: 0.5f);
        // the last queued sample waits for the one after it (the interpolation's right side)
        Assert.Equal(new[] { 0.25f, 0.25f, -0.25f, -0.25f, 0f, 0f, 0f, 0f }, output);
        Assert.Equal(1, mono.QueuedFrames);
        mono.Add([0, 0]);
        mixer.Mix(output, 100);
        Assert.Equal(new[] { 0.25f, 0.25f, 0f, 0f, 0f, 0f, 0f, 0f }, output);

        var stereo = new StreamedSound(100, 2);
        mixer.Stream = stereo;
        stereo.Add([16384, -16384, 8192, -8192, 0, 0]);
        mixer.Mix(output, 100);
        Assert.Equal(new[] { 0.5f, -0.5f, 0.25f, -0.25f, 0f, 0f, 0f, 0f }, output);
        mixer.Stream = null;
        mixer.Mix(output, 100);
        Assert.All(output, sample => Assert.Equal(0f, sample));
    }

    /// <summary>A track at half the output's rate is stretched, and a queue filled in many pieces plays as one sound.</summary>
    [Fact]
    public void AStreamedSoundIsResampledAcrossItsPieces()
    {
        var sound = new StreamedSound(50, 1);
        var output = new float[8];
        sound.Add([0, 16384]);
        sound.MixInto(output, 100, 1f);
        Assert.Equal(new[] { 0f, 0.25f, 0f, 0f }, output.Where((_, i) => i % 2 == 0).ToArray());
        Array.Clear(output);
        sound.Add([0]);
        sound.MixInto(output, 100, 1f);
        Assert.Equal(new[] { 0.5f, 0.25f, 0f, 0f }, output.Where((_, i) => i % 2 == 0).ToArray());
        for (var piece = 0; piece < 100; piece++)
        {
            sound.Add(new short[1000]);
        }
        Assert.Equal(100_001, sound.QueuedFrames);
    }

    /// <summary>
    /// The movie's 320 x 240 picture fills a 640 x 480 screen, each pixel four; on a wider screen it keeps its shape in the middle with black beside it:
    /// by whole numbers twice its size, smoothly as high as the screen.
    /// </summary>
    [Fact]
    public void TheMoviesPictureFillsTheScreenInItsShape()
    {
        var picture = new TextureImage(320, 240, new byte[320 * 240 * 4]);
        for (var i = 0; i < 320 * 240; i++)
        {
            (picture.Rgba[i * 4], picture.Rgba[(i * 4) + 1], picture.Rgba[(i * 4) + 2], picture.Rgba[(i * 4) + 3]) = ((byte)(i % 320), (byte)(i / 320), 77, 255);
        }
        var screen = new Framebuffer(640, 480);
        MoviePainter.Paint(new FramebufferCanvas(screen), 1, picture, UiScaling.Integer);
        Assert.Equal((0, 0, 77), Pixel(screen, 0, 0));
        Assert.Equal((0, 0, 77), Pixel(screen, 1, 1));
        Assert.Equal((100, 50, 77), Pixel(screen, 201, 100));
        Assert.Equal((319 % 256, 239, 77), Pixel(screen, 639, 479));

        var wide = new Framebuffer(1000, 600);
        MoviePainter.Paint(new FramebufferCanvas(wide), 1, picture, UiScaling.Integer);
        Assert.Equal((0, 0, 0), Pixel(wide, 179, 300));                 // 640 x 480 in the middle: 180 to 819 across, 60 to 539 down
        Assert.Equal((0, 120, 77), Pixel(wide, 180, 300));
        Assert.Equal((319 % 256, 239, 77), Pixel(wide, 819, 539));
        Assert.Equal((0, 0, 0), Pixel(wide, 820, 300));
        Assert.Equal((0, 0, 0), Pixel(wide, 500, 59));

        MoviePainter.Paint(new FramebufferCanvas(wide), 1, picture, UiScaling.Smooth);
        Assert.Equal((0, 0, 0), Pixel(wide, 99, 300));                  // 800 x 600 in the middle: 100 to 899 across
        Assert.Equal(77, Pixel(wide, 100, 0).B);
        Assert.Equal(77, Pixel(wide, 899, 599).B);
        Assert.Equal((0, 0, 0), Pixel(wide, 900, 300));
    }

    /// <summary>
    /// The intro's first ten seconds played as the host plays them (the player's turns of 40 ms, each turn's sound queued, the device's share mixed
    /// at the track's own rate): what comes out of the mixer is the movie's decoded samples in order, none lost or doubled between the pieces, and the
    /// queue never runs dry while the frames come on time.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMoviesSoundReachesTheMixerWhole()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the movie's sound needs WW_GAME_DIR");
            return;
        }
        using var movie = MoviePlayer.Intro(new DirectoryGameFiles(game), out var problem);
        Assert.True(movie is not null, problem);
        var mixer = new SoundMixer(1) { Stream = new StreamedSound(movie.SampleRate, movie.Channels) };
        var (decoded, heard) = (new List<short>(), new List<float>());
        const int TurnMs = 40;
        var turn = new float[movie.SampleRate * TurnMs / 1000 * 2];
        for (var ms = 0; ms < 10_000; ms += TurnMs)
        {
            movie.Turn(TurnMs);
            var samples = movie.TakeSound();
            decoded.AddRange(samples);
            mixer.Stream.Add(samples);
            Assert.True(mixer.Stream.QueuedFrames > turn.Length / 2, $"the queue holds {mixer.Stream.QueuedFrames} frames {ms} ms in");
            mixer.Mix(turn, movie.SampleRate);
            heard.AddRange(turn.Where((_, i) => i % 2 == 0));
        }
        Assert.Equal(movie.SampleRate * 10, heard.Count);
        Assert.Equal(decoded.Take(heard.Count).Select(s => s / 32768f), heard);
        Assert.Contains(heard, sample => MathF.Abs(sample) > 0.1f);
    }

    private static (int R, int G, int B) Pixel(Framebuffer picture, int x, int y)
    {
        var at = ((y * picture.Width) + x) * 4;
        return (picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]);
    }
}

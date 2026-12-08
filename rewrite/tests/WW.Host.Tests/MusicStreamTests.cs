using WW.Host.Sdl.Audio;
using NLayer;
using WW.Content.Sound;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>The music's stream and its place in the mixer, mixed into buffers (no sound device is opened); the game's tracks when a game folder is set.</summary>
public sealed class MusicStreamTests
{
    // MPEG-1 layer III frames with a zero body (silence), as the game's tracks' header has them
    private static byte[] SilentFrames(int count)
    {
        var file = new List<byte>();
        for (var i = 0; i < count; i++)
        {
            file.AddRange([0xFF, 0xFB, 0x90, 0x44]);
            file.AddRange(new byte[413]);
        }
        return [.. file];
    }

    /// <summary>Bytes that are not MPEG audio give no stream.</summary>
    [Fact]
    public void NonMusicGivesNoStream() => Assert.Null(MusicStream.Open("not an mp3 file at all, only text"u8.ToArray()));

    /// <summary>A short track ends; the mixer then drops it, and the music adds nothing more.</summary>
    [Fact]
    public void AStreamEndsAndTheMixerDropsIt()
    {
        var stream = MusicStream.Open(SilentFrames(20));
        Assert.NotNull(stream);
        var mixer = new SoundMixer(1) { MusicGain = 1f };
        mixer.PlayMusic(stream);
        var output = new float[2 * 48000];
        mixer.Mix(output, 48000);
        Assert.True(stream!.Ended);
        Assert.Null(mixer.Music);
    }

    /// <summary>The master volume scales the music too (the user's choice; the original's master leaves it alone), and so does the music's gain.</summary>
    [Fact]
    public void TheMasterVolumeScalesTheMusic()
    {
        if (Track("daytime1.mp3") is not { } bytes)
        {
            return;
        }
        var loud = MixedPeak(bytes, master: 1f, gain: 1f);
        Assert.True(loud > 0.01f, $"daytime1's first two seconds are silent ({loud})");
        Assert.Equal(0f, MixedPeak(bytes, master: 0f, gain: 1f));
        Assert.Equal(loud / 2, MixedPeak(bytes, master: 0.5f, gain: 1f), 4);
        Assert.Equal(loud / 2, MixedPeak(bytes, master: 1f, gain: 0.5f), 4);
    }

    /// <summary>
    /// Each of the game's tracks plays for the length the rules count (<see cref="Mp3File.PlayMs"/>, within a frame of the decoder's own), and decodes
    /// from start to end a piece at a time (a decoded sample may overshoot 1 a little, as MP3 does; the mixer clamps).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheGamesTracksDecodeToTheirEnd()
    {
        if (TestSettings.ExistingGameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheGamesTracksDecodeToTheirEnd needs the game files (MUSIC/*.mp3)");
            return;
        }
        foreach (var path in Directory.EnumerateFiles(Path.Combine(game, "MUSIC"), "*.mp3"))
        {
            var bytes = File.ReadAllBytes(path);
            using (var file = new MpegFile(new MemoryStream(bytes)))
            {
                Assert.InRange(Mp3File.PlayMs(bytes), file.Duration.TotalMilliseconds - 27, file.Duration.TotalMilliseconds + 27);
            }
            var stream = MusicStream.Open(bytes)!;
            var piece = new float[2 * 44100];
            var seconds = 0;
            while (!stream.Ended)
            {
                Array.Clear(piece);
                stream.MixInto(piece, 44100, 1f);
                Assert.All(piece, v => Assert.InRange(v, -1.1f, 1.1f));
                seconds++;
            }
            Assert.InRange(seconds, Mp3File.PlayMs(bytes) / 1000, (Mp3File.PlayMs(bytes) / 1000) + 1);
        }
    }

    /// <summary>The music slider on Miles' scale, as the original reckons it: 100 gives 126 (0.01f is a little under a hundredth), 75 gives 95, 1 gives 1, 0 silence.</summary>
    [Fact]
    public void TheMusicVolumeIsTheOriginals()
    {
        Assert.Equal(126, SoundLevels.MusicVolume(100));
        Assert.Equal(95, SoundLevels.MusicVolume(75));
        Assert.Equal(1, SoundLevels.MusicVolume(1));
        Assert.Equal(0, SoundLevels.MusicVolume(0));
        Assert.Equal(0f, SoundLevels.MusicGain(0));
        // Miles' scale: 16 a volume step over 2,048 (linear), volume 127 full
        Assert.Equal(126 * 16 / 2048f, SoundLevels.MusicGain(100));
        Assert.Equal(63 * 16 / 2048f, SoundLevels.MusicGain(50));
    }

    /// <summary>
    /// The player starts the track a frame names, follows the music slider at every frame (the settings applied while it plays), stops it on a stop, and
    /// stops it when it is closed. No device: the stream is opened, not decoded.
    /// </summary>
    [Fact]
    public void ThePlayerFollowsTheRequestsAndTheSlider()
    {
        if (TestSettings.ExistingGameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: ThePlayerFollowsTheRequestsAndTheSlider needs the game files (MUSIC/*.mp3)");
            return;
        }
        var player = new SoundPlayer(new SoundAssets(new DirectoryGameFiles(game)), null, new SoundSettings());
        player.Play(default, new MusicRequest(MusicAction.Play, 0));
        Assert.NotNull(player.Mixer.Music);
        Assert.Equal(SoundLevels.MusicGain(75), player.Mixer.MusicGain);
        player.Use(new SoundSettings { Volumes = [100, 20, 100, 100, 100] });
        player.Play(default);
        Assert.Equal(SoundLevels.MusicGain(20), player.Mixer.MusicGain);
        player.Play(default, new MusicRequest(MusicAction.Stop, 0));
        Assert.Null(player.Mixer.Music);
        player.Play(default, new MusicRequest(MusicAction.Play, 6));
        Assert.NotNull(player.Mixer.Music);
        player.Dispose();
        Assert.Null(player.Mixer.Music);
    }

    private static float MixedPeak(byte[] mp3, float master, float gain)
    {
        var mixer = new SoundMixer(1) { MusicGain = gain };
        mixer.PlayMusic(MusicStream.Open(mp3));
        var output = new float[2 * 48000 * 2];
        mixer.Mix(output, 48000, master);
        return output.Max(MathF.Abs);
    }

    private static byte[]? Track(string name)
    {
        if (TestSettings.ExistingGameFolder() is not { } game)
        {
            TestSettings.NotRun($"NOT RUN: needs the game files (MUSIC/{name})");
            return null;
        }
        return File.ReadAllBytes(Path.Combine(game, "MUSIC", name));
    }
}

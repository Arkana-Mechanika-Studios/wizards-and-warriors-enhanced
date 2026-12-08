using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>The host's mixer and level conversion, mixed into a buffer (no sound device is opened).</summary>
public sealed class SoundMixerTests
{
    private static SoundClip Sound(int rate, params short[] samples) => new(rate, samples);

    /// <summary>A sound at the output's rate comes out sample for sample, on each side at its gain; it frees its voice at its end.</summary>
    [Fact]
    public void ASoundPlaysOnceAtItsGains()
    {
        var mixer = new SoundMixer(4);
        mixer.Start(0, Sound(100, 16384, -16384), left: 1f, right: 0.5f, loop: false);
        var output = new float[8];
        mixer.Mix(output, 100);
        Assert.Equal(new[] { 0.5f, 0.25f, -0.5f, -0.25f, 0f, 0f, 0f, 0f }, output);
        Assert.Equal(0, mixer.Playing);
    }

    /// <summary>A sound at half the output's rate is stretched: every other output sample lies halfway between two of its samples.</summary>
    [Fact]
    public void ASlowerSoundIsResampled()
    {
        var mixer = new SoundMixer(1);
        mixer.Start(0, Sound(50, 0, 16384, 0), 1f, 1f, loop: false);
        var output = new float[12];
        mixer.Mix(output, 100);
        Assert.Equal(new[] { 0f, 0.25f, 0.5f, 0.25f, 0f, 0f }, output.Where((_, i) => i % 2 == 0).ToArray());
    }

    /// <summary>A looping sound starts again until it is stopped by its key; two voices add up and are clamped.</summary>
    [Fact]
    public void ALoopPlaysUntilStoppedAndVoicesAdd()
    {
        var mixer = new SoundMixer(2);
        mixer.Start(7, Sound(100, 32767, 0), 1f, 1f, loop: true);
        mixer.Start(0, Sound(100, 32767), 1f, 1f, loop: false);
        var output = new float[10];
        mixer.Mix(output, 100);
        Assert.Equal(new[] { 1f, 0f, 1f, 0f, 1f }, output.Where((_, i) => i % 2 == 0).Select(v => MathF.Round(v, 3)).ToArray());
        Assert.True(mixer.IsPlaying(7));
        mixer.SetLevel(7, 0.5f, 0.5f);
        mixer.Mix(output, 100);
        Assert.Equal(0.5f, output.Max(), 3);
        mixer.Stop(7);
        Assert.False(mixer.IsPlaying(7));
        Assert.Equal(0, mixer.Playing);
    }

    /// <summary>With every voice busy a new sound takes the voice started first; a key already sounding is restarted, not doubled.</summary>
    [Fact]
    public void ABusyMixerTakesTheOldestVoice()
    {
        var mixer = new SoundMixer(2);
        var tone = Sound(100, 1000, 1000, 1000, 1000);
        mixer.Start(1, tone, 1f, 1f, loop: true);
        mixer.Start(2, tone, 1f, 1f, loop: true);
        mixer.Start(3, tone, 1f, 1f, loop: true);
        Assert.False(mixer.IsPlaying(1));
        Assert.True(mixer.IsPlaying(2) && mixer.IsPlaying(3));
        mixer.Start(3, tone, 1f, 1f, loop: true);
        Assert.Equal(2, mixer.Playing);
        mixer.StopAll();
        Assert.Equal(0, mixer.Playing);
    }

    /// <summary>One sound sounds at most eight times at once: a ninth start is dropped, a different sound still starts.</summary>
    [Fact]
    public void ASoundSoundsAtMostEightTimes()
    {
        var mixer = new SoundMixer(16);
        var tone = Sound(100, 1000, 1000);
        for (var i = 1; i <= 9; i++)
        {
            mixer.Start(i, tone, 1f, 1f, loop: true);
        }
        Assert.Equal(8, mixer.Playing);
        Assert.False(mixer.IsPlaying(9));
        mixer.Start(10, Sound(100, 5), 1f, 1f, loop: true);
        Assert.Equal(9, mixer.Playing);
    }

    /// <summary>DirectSound's levels: -10,000 is silence, -2,000 hundredths of a decibel a tenth; a pan attenuates the other side only.</summary>
    [Fact]
    public void LevelsFollowDirectSoundsLaw()
    {
        Assert.Equal(1f, SoundLevels.Gain(0));
        Assert.Equal(0.1f, SoundLevels.Gain(-2000), 5);
        Assert.Equal(0f, SoundLevels.Gain(SoundLevels.Silent));
        var (left, right) = SoundLevels.Gains(-2000, 2000);
        Assert.Equal(0.01f, left, 5);
        Assert.Equal(0.1f, right, 5);
        Assert.Equal(1f, SoundLevels.SliderGain(100));
        Assert.Equal(0f, SoundLevels.SliderGain(0));
    }
}

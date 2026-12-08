namespace WW.Host.Common.Audio;

/// <summary>
/// The game's sound levels as gains: a volume and a pan in hundredths of a decibel, as the original hands them to DirectSound (volume -10,000 silent to 0
/// as recorded; pan -10,000 left only to 10,000 right only, 0 centred). A pan attenuates the far side by its size; the near side keeps the volume.
/// </summary>
// new: DirectSound's own volume and pan law (IDirectSoundBuffer::SetVolume, SetPan), which the original's numbers are made for; the conversion is the host's
public static class SoundLevels
{
    /// <summary>The quietest level: silence.</summary>
    public const int Silent = -10000;

    /// <summary>The gain of an attenuation in hundredths of a decibel (0 for <see cref="Silent"/> or below, 1 for 0 or above).</summary>
    public static float Gain(int hundredthsOfDecibel) =>
        hundredthsOfDecibel <= Silent ? 0f : hundredthsOfDecibel >= 0 ? 1f : MathF.Pow(10f, hundredthsOfDecibel / 2000f);

    /// <summary>The gains of the left and the right side for a volume and a pan.</summary>
    public static (float Left, float Right) Gains(int volume, int pan)
    {
        var left = volume + Math.Min(0, -pan);
        var right = volume + Math.Min(0, pan);
        return (Gain(left), Gain(right));
    }

    /// <summary>The gain of a volume slider, 0 to 100, as the original's sound options scale it: 0 is silent, 1 to 100 run from -20 dB to 0 dB.</summary>
    // orig: SoundOptions_Update_ (config.c), _soundScale (config.c); a slider of 0 is silent, another is its value times 20.0 less 2,000
    public static float SliderGain(int slider) => slider <= 0 ? 0f : Gain((slider * 20) - 2000);

    /// <summary>The highest volume of the music's stream on the Miles Sound System's scale (0 silent to 127).</summary>
    public const int MusicScale = 127;

    /// <summary>
    /// The music's volume for the music slider (0 to 100): the slider times 0.01f times 127.0f, cut toward 0 and kept in 0 to 127 (the original reckons it on the
    /// x87, where the products of a slider up to 100 are exact in a double: 100 gives 126, not 127).
    /// </summary>
    // orig: MP3Play_Handle_ (MP3Play.c), MP3Play_Play_ (MP3Play.c); gSoundVolumeControl[1] * 0.01f * 127.0f, __CHP, fistp
    public static int MusicVolume(int slider) => Math.Clamp((int)(slider * (double)0.01f * 127.0), 0, MusicScale);

    /// <summary>
    /// The music's gain for the music slider, as the Miles Sound System scales a sample: linear. Its mixer multiplies by an 11-bit scale: the volume (0 to
    /// 127) times the pan table's 128 at the centre, over 8, which is 16 a step; a scale of 2,032 or more (volume 127) counts as full (2,047).
    /// </summary>
    // orig: MP3Play_Play_ (MP3Play.c); its stream volume, which the game's Mss32.dll (6.0h) turns into the sample's scale at 0x21113A80 of that
    // library (read from its code: no decibel table; the driver's master volume at its 127); the master slider does not reach it (only
    // Audio__SetPanANDVolume_ reads it)
    public static float MusicGain(int slider)
    {
        var scale = MusicVolume(slider) * MilesStep;
        return (scale >= MilesFull ? MilesMost : scale) / (float)MilesRange;
    }

    private const int MilesStep = 16, MilesFull = 0x7F0, MilesMost = 0x7FF, MilesRange = 0x800;
}

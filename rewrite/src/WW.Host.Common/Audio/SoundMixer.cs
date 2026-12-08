using WW.Runner.Assets;

namespace WW.Host.Common.Audio;

/// <summary>
/// The host's mixer: a fixed number of voices, each playing one decoded sound once or looping, at its own gain for the left and the right channel; mixed into
/// interleaved stereo floats at the output's rate, each sound resampled from its own rate by linear interpolation. A voice is started under a key the caller
/// chooses, so that it can later be stopped or have its level changed; key 0 is anonymous (a sound played to its end). As in the original, one sound sounds at
/// most <see cref="CopiesOfASound"/> times at once: a start beyond that is dropped. With every voice busy a new sound takes the voice that has played longest. No device here: <c>SdlAudioOutput</c> feeds the device from <see cref="Mix"/>, and tests mix into a buffer.
/// </summary>
// new: the original mixes through DirectSound's secondary buffers; the mixer is ours
// orig: SFXCache_FetchReference_ (sfxcache.c); eight buffers a sound, a start with all eight playing fails (-2) and is dropped
public sealed class SoundMixer(int voiceCount)
{
    /// <summary>The most copies of one sound that sound at once.</summary>
    public const int CopiesOfASound = 8;

    private readonly Voice[] _voices = [.. Enumerable.Range(0, voiceCount).Select(_ => new Voice())];
    private long _started;

    /// <summary>The number of voices sounding now.</summary>
    public int Playing => _voices.Count(v => v.Sound is not null);

    /// <summary>Whether a voice with this key is sounding.</summary>
    public bool IsPlaying(int key) => key != 0 && Array.Exists(_voices, v => v.Sound is not null && v.Key == key);

    /// <summary>
    /// Starts a sound on a free voice (the longest playing one when none is free), at a gain for each side (1 is the sound as recorded). A keyed voice
    /// already sounding under <paramref name="key"/> is stopped first.
    /// </summary>
    public void Start(int key, SoundClip sound, float left, float right, bool loop)
    {
        if (sound.Samples.Length == 0)
        {
            return;
        }
        Stop(key);
        if (_voices.Count(v => ReferenceEquals(v.Sound, sound)) >= CopiesOfASound)
        {
            return;
        }
        var voice = Array.Find(_voices, v => v.Sound is null) ?? _voices.MinBy(v => v.Order)!;
        voice.Sound = sound;
        voice.Key = key;
        voice.Position = 0;
        voice.Loop = loop;
        voice.Left = left;
        voice.Right = right;
        voice.Order = ++_started;
    }

    /// <summary>Stops the voice of a key (nothing for key 0 or a key not sounding).</summary>
    public void Stop(int key)
    {
        foreach (var voice in _voices)
        {
            if (key != 0 && voice.Key == key)
            {
                voice.Sound = null;
            }
        }
    }

    /// <summary>Stops every voice.</summary>
    public void StopAll()
    {
        foreach (var voice in _voices)
        {
            voice.Sound = null;
        }
    }

    /// <summary>Changes the gains of the voice of a key.</summary>
    public void SetLevel(int key, float left, float right)
    {
        foreach (var voice in _voices)
        {
            if (key != 0 && voice.Key == key && voice.Sound is not null)
            {
                voice.Left = left;
                voice.Right = right;
            }
        }
    }

    /// <summary>The music track playing (null: none); it is closed and dropped once it has ended.</summary>
    public MusicStream? Music { get; private set; }

    /// <summary>
    /// The music's gain (<see cref="SoundLevels.MusicGain"/>). DIVERGENCE: the master volume applies to it too (the user's choice); the original's master
    /// slider leaves the music alone.
    /// </summary>
    public float MusicGain { get; set; }

    /// <summary>
    /// A sound that is queued while it plays (a movie's sound track; null: none), mixed as it is recorded under the master volume only. DIVERGENCE: the
    /// original's movies sound at their full level whatever the sliders (RAD's player has its own DirectSound buffer, and the game never sets its
    /// volume); the master volume applies here as it does to the music.
    /// </summary>
    public StreamedSound? Stream { get; set; }

    /// <summary>Plays a music track in place of the one playing (null: stops the music).</summary>
    // orig: MP3Play_NewStream_ (MP3Play.c); the stream playing is closed first
    public void PlayMusic(MusicStream? track)
    {
        Music?.Dispose();
        Music = track;
    }

    /// <summary>
    /// Mixes the next <c>stereo.Length / 2</c> frames at <paramref name="outputRate"/> into <paramref name="stereo"/> (left, right, ...; overwritten): the voices
    /// and the music (at <see cref="MusicGain"/>) both scaled by <paramref name="master"/>, clamped to -1 to 1; a sound that ends frees its voice, a looping one starts again.
    /// </summary>
    public void Mix(Span<float> stereo, int outputRate, float master = 1f)
    {
        stereo.Clear();
        foreach (var voice in _voices)
        {
            if (voice.Sound is { } sound)
            {
                voice.MixInto(stereo, sound, (double)sound.SampleRate / outputRate);
            }
        }
        for (var i = 0; i < stereo.Length; i++)
        {
            stereo[i] *= master;
        }
        Stream?.MixInto(stereo, outputRate, master);
        if (Music is { } music)
        {
            music.MixInto(stereo, outputRate, MusicGain * master);
            if (music.Ended)
            {
                PlayMusic(null);
            }
        }
        for (var i = 0; i < stereo.Length; i++)
        {
            stereo[i] = Math.Clamp(stereo[i], -1f, 1f);
        }
    }

    // new: one voice of the mixer
    private sealed class Voice
    {
        public SoundClip? Sound;
        public int Key;
        public double Position;
        public bool Loop;
        public float Left, Right;
        public long Order;

        // adds the sound from its position, one source step per output frame, interpolating between the two nearest samples
        public void MixInto(Span<float> stereo, SoundClip sound, double step)
        {
            const float Scale = 1f / 32768f;
            var samples = sound.Samples;
            var frames = samples.Length;
            for (var i = 0; i + 1 < stereo.Length; i += 2)
            {
                if (Position >= frames)
                {
                    if (!Loop)
                    {
                        Sound = null;
                        return;
                    }
                    Position %= frames;
                }
                var at = (int)Position;
                var next = at + 1 < frames ? at + 1 : Loop ? 0 : at;
                var t = (float)(Position - at);
                var value = ((samples[at] * (1 - t)) + (samples[next] * t)) * Scale;
                stereo[i] += value * Left;
                stereo[i + 1] += value * Right;
                Position += step;
            }
        }
    }
}

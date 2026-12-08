using SDL;

namespace WW.Host.Sdl.Audio;

/// <summary>
/// The sound device: SDL3's default playback device as a stream of stereo floats at the device's own rate. Each call of <see cref="Pump"/> tops the stream up
/// with the mixer's next frames to <see cref="QueuedMs"/> ahead, from the frame loop (no audio thread of ours). Without a device (none, or SDL's audio cannot start)
/// it is silent: <see cref="IsOpen"/> is false and <see cref="Pump"/> does nothing; it never throws. <c>SDL_AUDIO_DRIVER=dummy</c> opens a device that plays nothing.
/// </summary>
// new: the original opens DirectSound and its primary buffer; the device is ours
// orig: Audio__DSInit_ (audioc.c), Audio__DSPrimaryInit_ (audioc.c)
public sealed unsafe class SdlAudioOutput : IDisposable
{
    /// <summary>How far ahead of the device the stream is kept filled, in milliseconds: the sound's delay after its frame.</summary>
    public const int QueuedMs = 60;

    private const int Channels = 2, FallbackRate = 48000;
    private SDL_AudioStream* _stream;
    private float[] _buffer = [];

    /// <summary>Opens the default playback device; on failure the output stays closed and <paramref name="problem"/> says why.</summary>
    public SdlAudioOutput(out string? problem)
    {
        problem = null;
        if (!SDL3.SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO))
        {
            problem = "SDL audio: " + SDL3.SDL_GetError();
            return;
        }
        SDL_AudioSpec device;
        int frames;
        var rate = SDL3.SDL_GetAudioDeviceFormat(SDL3.SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &device, &frames) && device.freq > 0 ? device.freq : FallbackRate;
        var spec = new SDL_AudioSpec { format = SDL_AudioFormat.SDL_AUDIO_F32LE, channels = Channels, freq = rate };
        _stream = SDL3.SDL_OpenAudioDeviceStream(SDL3.SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, null, IntPtr.Zero);
        if (_stream == null)
        {
            problem = "SDL audio device: " + SDL3.SDL_GetError();
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
            return;
        }
        Rate = rate;
        SDL3.SDL_ResumeAudioStreamDevice(_stream);
    }

    /// <summary>Whether a device is open.</summary>
    public bool IsOpen => _stream != null;

    /// <summary>The device's samples a second (0 when closed): the rate the mixer mixes at.</summary>
    public int Rate { get; }

    /// <summary>Mixes what the device will need next (up to <see cref="QueuedMs"/> ahead) and hands it over.</summary>
    public void Pump(SoundMixer mixer, float master)
    {
        if (_stream == null)
        {
            return;
        }
        var bytesPerFrame = Channels * sizeof(float);
        var queued = SDL3.SDL_GetAudioStreamQueued(_stream) / bytesPerFrame;
        var wanted = (Rate * QueuedMs / 1000) - queued;
        if (wanted <= 0)
        {
            return;
        }
        if (_buffer.Length < wanted * Channels)
        {
            _buffer = new float[wanted * Channels];
        }
        var span = _buffer.AsSpan(0, wanted * Channels);
        mixer.Mix(span, Rate, master);
        fixed (float* data = span)
        {
            SDL3.SDL_PutAudioStreamData(_stream, (IntPtr)data, span.Length * sizeof(float));
        }
    }

    /// <summary>Closes the device.</summary>
    public void Dispose()
    {
        if (_stream != null)
        {
            SDL3.SDL_DestroyAudioStream(_stream);
            _stream = null;
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
        }
    }
}

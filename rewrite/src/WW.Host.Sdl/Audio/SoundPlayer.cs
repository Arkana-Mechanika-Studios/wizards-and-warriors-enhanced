using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Host.Sdl.Audio;

/// <summary>
/// Plays the game's sound requests: each frame's <see cref="SoundFrame"/> starts, changes and stops the mixer's voices, at the request's volume and pan under the
/// player's volumes (the master's, and its kind's for effects, speech and ambient sounds; an interface sound has the master's only), and the device is topped up. Without a device it only keeps the voices' books.
/// </summary>
// new: the host's sound output
public sealed class SoundPlayer : IGameSound
{
    /// <summary>The mixer's voices: the original has no limit but eight copies of each sound (<see cref="SoundMixer.CopiesOfASound"/>); this many play at once here.</summary>
    public const int Voices = 64;

    private readonly SoundAssets _assets;
    private readonly SdlAudioOutput? _output;
    private readonly SoundMixer _mixer = new(Voices);
    private IReadOnlyList<int> _volumes;

    /// <summary>A player of the game folder's sounds; <paramref name="output"/> null: no device (the requests are followed, nothing is heard).</summary>
    public SoundPlayer(SoundAssets assets, SdlAudioOutput? output, SoundSettings settings)
    {
        _assets = assets;
        _output = output;
        _volumes = settings.Volumes;
    }

    /// <summary>The mixer (for tests: what is sounding).</summary>
    internal SoundMixer Mixer => _mixer;

    /// <summary>The player's volumes changed (the settings menu applied).</summary>
    public void Use(SoundSettings settings) => _volumes = settings.Volumes;

    /// <summary>Carries out a frame's sound requests and its music request, then tops the device up (the music at the music volume of the moment).</summary>
    public void Play(in SoundFrame frame, in MusicRequest music = default)
    {
        Music(music);
        foreach (ref readonly var request in frame.RequestSpan)
        {
            Carry(frame, request);
        }
        _mixer.MusicGain = SoundLevels.MusicGain(_volumes[SoundSettings.Music]);
        _output?.Pump(_mixer, SoundLevels.SliderGain(_volumes[SoundSettings.Master]));
    }

    // a frame's music request: a track's file of the game folder starts in place of the one playing (a missing or unreadable file: the music stops), or the
    // music stops; the stream decodes only as the device takes it (none without a device)
    private void Music(in MusicRequest request)
    {
        switch (request.Action)
        {
            case MusicAction.Play:
                _mixer.PlayMusic(_assets.MusicBytes(request.Track) is { } bytes ? MusicStream.Open(bytes) : null);
                break;
            case MusicAction.Stop:
                _mixer.PlayMusic(null);
                break;
        }
    }

    private void Carry(in SoundFrame frame, in SoundRequest request)
    {
        switch (request.Action)
        {
            case SoundAction.Play:
                if ((request.PathLength > 0 ? _assets.Clip(frame.PathOf(request).ToString()) : _assets.Effect(request.Sound)) is { } clip)
                {
                    var (left, right) = Gains(request);
                    _mixer.Start(request.Voice, clip, left, right, request.Looping);
                }
                break;
            case SoundAction.Level:
                var (l, r) = Gains(request);
                _mixer.SetLevel(request.Voice, l, r);
                break;
            case SoundAction.Stop:
                _mixer.Stop(request.Voice);
                break;
            case SoundAction.StopAll:
                _mixer.StopAll();
                break;
        }
    }

    // the request's own levels under its kind's slider
    // orig: Audio__SetPanANDVolume_ (audioc.c); its category table
    // types 1 to 5, 10, 11 the effects, 6 and 9 the ambient sounds, 7 and 8 the speech, 0 none
    private (float Left, float Right) Gains(in SoundRequest request)
    {
        var kind = request.Kind switch
        {
            SoundKind.Speech => SoundLevels.SliderGain(_volumes[SoundSettings.Speech]),
            SoundKind.Ambient => SoundLevels.SliderGain(_volumes[SoundSettings.Ambient]),
            SoundKind.Interface => 1f,
            _ => SoundLevels.SliderGain(_volumes[SoundSettings.Effects]),
        };
        var (left, right) = SoundLevels.Gains(request.Volume, request.Pan);
        return (left * kind, right * kind);
    }

    /// <summary>
    /// A player of the game folder's sounds on the default device, or with none when sound is turned off: <paramref name="mute"/> (<c>--no-sound</c>), the
    /// environment's <c>WW_NO_SOUND=1</c>, or no display (<c>SDL_VIDEODRIVER=dummy</c>: tests and pictures make no sound). A device that cannot open is reported.
    /// </summary>
    public static SoundPlayer Open(IGameFiles files, SoundSettings settings, bool mute)
    {
        mute |= Environment.GetEnvironmentVariable("WW_NO_SOUND") == "1" || Environment.GetEnvironmentVariable("SDL_VIDEODRIVER") == "dummy";
        SdlAudioOutput? output = null;
        if (!mute)
        {
            output = new SdlAudioOutput(out var problem);
            if (problem is not null)
            {
                Console.WriteLine($"no sound: {problem}");
                output.Dispose();
                output = null;
            }
        }
        return new SoundPlayer(new SoundAssets(files), output, settings);
    }

    /// <summary>A movie's sound track starts to play from its queue (null: it ends, whatever is still queued).</summary>
    public void Stream(StreamedSound? sound) => _mixer.Stream = sound;

    /// <summary>Stops every sound (the walk ended); the device stays open.</summary>
    public void Silence() => _mixer.StopAll();

    /// <summary>Stops every sound and the music and closes the device.</summary>
    public void Dispose()
    {
        _mixer.StopAll();
        _mixer.PlayMusic(null);
        _output?.Dispose();
    }
}

namespace WW.Core.Sound;

/// <summary>What a sound cue asks for.</summary>
// new: the original's calls of its sound driver, as requests the rules leave for the host
public enum CueAction : byte
{
    /// <summary>Start a sound.</summary>
    Play = 0,
    /// <summary>Stop the sound of a voice.</summary>
    Stop = 1,
    /// <summary>Change the volume and pan of a voice.</summary>
    Level = 2,
    /// <summary>Stop every sound.</summary>
    StopAll = 3,
}

/// <summary>Which of the player's volumes a cue is heard at.</summary>
// orig: _gSoundVolumeControl (d6glob.c), Audio__SetPanANDVolume_ (audioc.c); the master's slider applies to every sound, the speech's,
// the effects' or the ambient sounds' over it by the sound's type; a sound of no place (type 0) has the master's only
public enum CueVolume : byte
{
    /// <summary>A sound effect of the world.</summary>
    Effect = 0,
    /// <summary>Speech.</summary>
    Speech = 1,
    /// <summary>An ambient sound.</summary>
    Ambient = 2,
    /// <summary>An interface sound: the master volume only.</summary>
    Interface = 3,
}

/// <summary>
/// One sound cue: a sound of the game's sound list (<see cref="Sound"/>, 0 and up) or a speech file (<see cref="SpeechFile"/>), at a volume and a pan in hundredths
/// of a decibel (volume -10,000 silent to 0; pan -10,000 left to 10,000 right), on a voice that later cues can stop or change (0: none).
/// </summary>
/// <param name="Action">What is asked.</param>
/// <param name="Voice">The voice (0 none).</param>
/// <param name="Sound">The sound's number in the game's sound list (MONSOUND.DAT), -1 for none.</param>
/// <param name="SpeechFile">The speech file's path relative to the game folder, null for none.</param>
/// <param name="Volume">The volume.</param>
/// <param name="Pan">The pan.</param>
/// <param name="Looping">The sound plays again at its end until stopped.</param>
/// <param name="Heard">Which volume applies.</param>
// new: replaces a call of the original's sound driver
public readonly record struct SoundCue(CueAction Action, int Voice, int Sound, string? SpeechFile, int Volume, int Pan, bool Looping, CueVolume Heard);

/// <summary>
/// The sound cues of a frame, in the order the rules make them. The rules only add; the runner takes them once a frame and hands them to the host. No rule reads
/// them back (the speech queue keeps its own state: <see cref="Speech.SpeechQueue"/>).
/// </summary>
// new: the boundary between the rules and the sound output
public sealed class SoundCues
{
    /// <summary>The loudest volume, a sound as recorded.</summary>
    public const int Full = 0;

    /// <summary>The volume of silence.</summary>
    public const int Silent = -10000;

    private readonly List<SoundCue> _cues = [];

    /// <summary>The cues not yet taken.</summary>
    public IReadOnlyList<SoundCue> Pending => _cues;

    /// <summary>Plays an interface sound of the sound list once, centred at full volume; a number below 0 plays nothing.</summary>
    // orig: Audio__WavePlay_ (audioc.c); a start of type 0 (no place): volume and pan 0
    public void Play(int sound) => Play(sound, Full, 0, CueVolume.Interface);

    /// <summary>Plays a sound of the sound list once at a volume and a pan; a number below 0 plays nothing.</summary>
    public void Play(int sound, int volume, int pan, CueVolume heard = CueVolume.Effect)
    {
        if (sound >= 0)
        {
            _cues.Add(new SoundCue(CueAction.Play, 0, sound, null, volume, pan, false, heard));
        }
    }

    /// <summary>Starts a sound of the sound list on a voice (looping or not), at a volume and a pan; a number below 0 plays nothing.</summary>
    public void Start(int voice, int sound, int volume, int pan, bool looping, CueVolume heard = CueVolume.Effect)
    {
        if (sound >= 0)
        {
            _cues.Add(new SoundCue(CueAction.Play, voice, sound, null, volume, pan, looping, heard));
        }
    }

    /// <summary>Starts a speech file on a voice, centred at full volume.</summary>
    public void Speak(int voice, string path) => _cues.Add(new SoundCue(CueAction.Play, voice, -1, path, Full, 0, false, CueVolume.Speech));

    /// <summary>Starts a speech file on a voice at a volume and a pan (a creature's speech from its head).</summary>
    public void Speak(int voice, string path, int volume, int pan) => _cues.Add(new SoundCue(CueAction.Play, voice, -1, path, volume, pan, false, CueVolume.Speech));

    /// <summary>Changes the volume and pan of a voice.</summary>
    public void Level(int voice, int volume, int pan) => _cues.Add(new SoundCue(CueAction.Level, voice, -1, null, volume, pan, false, CueVolume.Effect));

    /// <summary>Stops a voice.</summary>
    public void Stop(int voice) => _cues.Add(new SoundCue(CueAction.Stop, voice, -1, null, Silent, 0, false, CueVolume.Effect));

    /// <summary>Stops every sound.</summary>
    public void StopAll() => _cues.Add(new SoundCue(CueAction.StopAll, 0, -1, null, Silent, 0, false, CueVolume.Effect));

    /// <summary>Adds a cue made elsewhere (another screen's), in order.</summary>
    public void Add(SoundCue cue) => _cues.Add(cue);

    /// <summary>The cues made since the last call, in order; the list is emptied.</summary>
    public SoundCue[] Take()
    {
        var taken = _cues.ToArray();
        _cues.Clear();
        return taken;
    }
}

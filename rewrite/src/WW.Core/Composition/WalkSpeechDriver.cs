using WW.Core.Speech;

namespace WW.Core.Composition;

/// <summary>
/// The walk's sound driver for speech: a speech file is there when the game's folder has it; a started file plays for its play time, counted in the game's
/// frame time (the original's driver plays it in real time and answers "playing" until its buffer stops). With <see cref="SoundOff"/> no file starts, as in
/// the oracle's runs with the sound off (<c>D6PLAT_NO_SOUND</c>: <c>Audio__WavePlay_Ex_</c> returns -1 at once): the status of no instance cannot be read,
/// so each segment ends at the queue's next step. A file started is heard on the world's sound cues, one let go stops.
/// </summary>
// new: the walk's answer to the speech queue's driver calls (decision 1)
// orig: SFXCache_GetStatus_ (sfxcache.c); an instance below 0 has no status (-1)
public sealed class WalkSpeechDriver(Func<string, bool> exists, Func<string, int> playMs, Sound.SoundCues? cues = null, Sound.SoundStage? stage = null,
    Func<int, (float Height, short Species)>? speakerFacts = null) : ISpeechDriver
{
    // the speech files' voices, apart from the placed sounds' and the ambient sounds'
    private const int SpeechVoices = 1 << 28;

    private readonly Dictionary<int, LoadedSpeech> _loaded = [];
    private int _nextHandle;

    /// <summary>No speech starts (the oracle's sound off): the replay of a reference recorded so.</summary>
    public bool SoundOff { get; set; }

    /// <inheritdoc/>
    public int Open(string path)
    {
        if (!exists(path))
        {
            return -1;
        }
        _loaded[_nextHandle] = new LoadedSpeech(path);
        return _nextHandle++;
    }

    /// <inheritdoc/>
    // orig: CheckSFXQueue_ (soundefx.c); 'C' and 'P' lines are type 7 from the speaker's head (its +0x5C height up), 'K' and 'N' type 8 (heard centred)
    public int Play(int handle, short kind, int speaker)
    {
        if (SoundOff)
        {
            return -1;
        }
        var file = _loaded[handle];
        file.Length = playMs(file.Path);
        file.Played = 0;
        file.Started = true;
        var voice = SpeechVoices + handle;
        if (kind is SpeechQueue.Npc or SpeechQueue.Member && stage is not null && speakerFacts is not null)
        {
            var (height, species) = speakerFacts(speaker);
            stage.Speak(file.Path, Sound.SoundPlace.CreatureSpeech, speaker, new Vec3(0f, height, 0f), Sound.SoundStage.SpeechFar(species), voice, file.Length);
        }
        else
        {
            cues?.Speak(voice, file.Path);
        }
        return 0;
    }

    /// <inheritdoc/>
    public bool Stopped(int handle, int instance) => instance < 0 || !_loaded.TryGetValue(handle, out var file) || !file.Started || file.Played >= file.Length;

    /// <inheritdoc/>
    public void Close(int handle)
    {
        if (_loaded.Remove(handle, out var file) && file.Started)
        {
            if (stage is not null)
            {
                stage.Stop(SpeechVoices + handle);
            }
            else
            {
                cues?.Stop(SpeechVoices + handle);
            }
        }
    }

    /// <summary>The frame's time passes for every file playing.</summary>
    public void Advance(int ms)
    {
        foreach (var file in _loaded.Values)
        {
            if (file.Started)
            {
                file.Played += ms;
            }
        }
    }
}

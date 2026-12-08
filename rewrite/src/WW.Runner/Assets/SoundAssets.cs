using WW.Content;
using WW.Content.Records;
using WW.Content.Sound;
using WW.Core.Sound;

namespace WW.Runner.Assets;

/// <summary>A sound ready to mix: mono signed 16-bit samples at a rate.</summary>
/// <param name="SampleRate">Samples a second.</param>
/// <param name="Samples">The samples (a file of several channels keeps its first).</param>
// new: the host's view of a decoded wave file
public sealed record SoundClip(int SampleRate, short[] Samples);

/// <summary>
/// Turns the game folder's wave files into <see cref="SoundClip"/>s for a host to mix, and tells how long each plays (the game's placed and ambient sounds sound
/// for their length): hosts see only this class, never the content readers. A sound of the sound
/// list is the file <c>sounds/NAME.wav</c> that MONSOUND.DAT gives its number (the last line of a number wins, as the original reads it). A file is decoded on
/// first use and kept; a missing or unreadable file, or a number the list does not have, gives null (the host plays nothing for it).
/// </summary>
// new: stands in for the original's sound cache loading for a host of ours
// orig: LoadSounds_ (soundefx.c), LoadNonResidentSound_ (soundefx.c); the file of a sound number: "sounds/%s.wav"
public sealed class SoundAssets(IGameFiles files)
{
    private const string ListFile = "MONSOUND.DAT";
    private readonly Dictionary<string, SoundClip?> _clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, int> _lengths = [];
    private const string PathsFile = "SSPATH.DAT";
    private readonly Dictionary<int, int> _musicLengths = [];
    private Dictionary<int, string>? _names;
    private string? _musicFolder;

    /// <summary>The file of a sound number (relative to the game folder), or null when the list does not have it.</summary>
    public string? FileOf(int sound)
    {
        _names ??= ReadList();
        return _names.TryGetValue(sound, out var name) ? name : null;
    }

    /// <summary>The sound of a sound number, or null.</summary>
    public SoundClip? Effect(int sound) => FileOf(sound) is { } path ? Clip(path) : null;

    /// <summary>How long a sound of the sound list plays, in milliseconds (its data over its header's bytes a second); 0 when the game folder does not have it.</summary>
    public int LengthMs(int sound)
    {
        if (!_lengths.TryGetValue(sound, out var length))
        {
            length = FileOf(sound) is { } path && files.Exists(path) ? Length(path) : 0;
            _lengths[sound] = length;
        }
        return length;
    }

    private int Length(string path)
    {
        try
        {
            return SpeechFiles.PlayMs(files.Read(path));
        }
        catch (ContentFormatException)
        {
            return 0;
        }
    }

    /// <summary>The file of a music track (relative to the game folder): the paths file's music folder (MUSIC in SSPATH.DAT, "MUSIC/" without it) and the track's name.</summary>
    // orig: StartCDMusic_, CheckMP3Music_ (playsam.c); gFilePath's path 4 and _musicName[track]
    public string MusicFile(int track)
    {
        _musicFolder ??= files.Exists(PathsFile) ? SpeechFiles.MusicFolder(files.Read(PathsFile)) : SpeechFiles.DefaultMusicFolder;
        return _musicFolder + MusicRules.TrackFiles[track];
    }

    /// <summary>The bytes of a music track's file, or null when the game folder does not have it.</summary>
    public byte[]? MusicBytes(int track) => track is >= 0 and < MusicRules.Tracks && files.Exists(MusicFile(track)) ? files.Read(MusicFile(track)) : null;

    /// <summary>How long a music track plays, in milliseconds (its frames' samples over its rate); 0 when the game folder does not have it.</summary>
    public int MusicLengthMs(int track)
    {
        if (!_musicLengths.TryGetValue(track, out var length))
        {
            length = MusicBytes(track) is { } bytes ? Mp3File.PlayMs(bytes) : 0;
            _musicLengths[track] = length;
        }
        return length;
    }

    /// <summary>The sound in the file at <paramref name="path"/> (relative to the game folder), or null when it is missing or not a wave file of ours.</summary>
    public SoundClip? Clip(string path)
    {
        if (!_clips.TryGetValue(path, out var clip))
        {
            clip = Load(path);
            _clips[path] = clip;
        }
        return clip;
    }

    private Dictionary<int, string> ReadList()
    {
        var names = new Dictionary<int, string>();
        if (files.Exists(ListFile))
        {
            foreach (var entry in SoundList.Parse(files.Read(ListFile)).Entries)
            {
                names[entry.Id] = "sounds/" + entry.Name + ".wav";
            }
        }
        return names;
    }

    private SoundClip? Load(string path)
    {
        if (!files.Exists(path))
        {
            return null;
        }
        try
        {
            var sound = WaveFile.Read(files.Read(path));
            var channels = Math.Max(1, sound.Format.Channels);
            var samples = channels == 1 ? sound.Samples : [.. Enumerable.Range(0, sound.FrameCount).Select(i => sound.Samples[i * channels])];
            return new SoundClip(sound.Format.SampleRate, samples);
        }
        catch (ContentFormatException)
        {
            return null;
        }
    }
}

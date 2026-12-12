using System.Globalization;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Flow;

namespace WW.Recording;

/// <summary>
/// The input recording of a session: from the program's start, everything the host gives the game that a replay must
/// give it again: each frame's input, the clock's values, the player's folder's answers (the saves the game read, the time of day), and the host actions
/// between frames (settings applied, the options book closed, the save screen opened). Inputs only: no output, no picture, no path of the player's. It lives in
/// memory, packed small (<see cref="TapeWriter"/>), until a problem report packs it; a frame costs a few bytes and one lock.
/// </summary>
/// <remarks>
/// Notes (<see cref="Note"/>): <c>settings:N</c> (the settings file <c>settings/N.json</c> is applied to the game), <c>options-closed</c>, <c>save-screen</c>,
/// <c>load-screen</c>, <c>walk-ended</c>. A walk begun from a save is replayable; one begun from new-game screens is recorded but a replay cannot start it
/// (<see cref="RecordingHeader.NotReplayable"/>).
/// </remarks>
// new: not in the original; after Darklands Restoration's GameRecording (the user's own code, GPL-3): rewrite/PROVENANCE.md
public sealed class SessionRecorder : IWalkStartNote
{
    /// <summary>A checkpoint (the walk's frames so far and the hash of their outputs) is written every this many frames.</summary>
    public const int CheckpointEvery = 300;

    private const long FilesLimit = 6L * 1024 * 1024;
    private readonly TapeWriter _tape = new();
    private readonly TapeEntryWriter _entries;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);
    private readonly string _program, _commit;
    private long _fileBytes, _walkFrames, _frames;
    private ulong _combined = FrameHasher.CombinedStart;
    private int _walks, _settingsFiles;
    private bool _active, _filesCut;
    private byte[]? _pendingSave;
    private string _notReplayable = "";
    // the packs the session played, by kind and id, in the order first played: each described (its content hashed) once, when a snapshot first needs it
    private readonly Dictionary<string, Lazy<RecordedPack>> _packs = new(StringComparer.Ordinal);
    private readonly List<string> _packOrder = [];

    /// <summary>A recorder for a build: its program version and commit.</summary>
    public SessionRecorder(string program, string commit)
    {
        (_program, _commit) = (program, commit);
        _entries = new TapeEntryWriter(_tape);
    }

    /// <summary>The tape's packed size so far, in bytes (about).</summary>
    public long TapeBytes => _tape.PackedBytes;

    /// <summary>The frames recorded so far, over every walk.</summary>
    public long Frames => Volatile.Read(ref _frames);

    /// <summary>
    /// Where the running walk stands: its number (from 1, in the order the recording starts them), the frames played of it and the combined hash of their
    /// outputs. A glitch mark keeps it, and the replay of the recording stops at the same place (<c>ReportReplay.Reach</c>).
    /// </summary>
    public (int Walk, long Frame, ulong Hash) Position
    {
        get
        {
            lock (_gate)
            {
                return (_walks, _walkFrames, _combined);
            }
        }
    }

    /// <summary>The clock handed to the program flow, noting each value it gives.</summary>
    public Func<uint> Clock(Func<uint> inner) => () =>
    {
        var value = inner();
        lock (_gate)
        {
            _entries.Clock(value);
        }
        return value;
    };

    /// <summary>The player's folder handed to the program flow, noting what the game reads from it.</summary>
    public IPlayerFolder Folder(IPlayerFolder inner) => new RecordingPlayerFolder(inner, this);

    /// <inheritdoc/>
    public void FromSave(byte[] save)
    {
        lock (_gate)
        {
            _pendingSave = save;
        }
    }

    /// <inheritdoc/>
    public void FromElsewhere(string where)
    {
        lock (_gate)
        {
            _pendingSave = null;
            _notReplayable = _notReplayable.Length > 0 ? _notReplayable : where;
        }
    }

    /// <summary>The walk the flow made is played now with these settings (their JSON, without paths); begins its run of frames.</summary>
    public void WalkBegan(string settingsJson, bool showsLoading)
    {
        lock (_gate)
        {
            _walks++;
            var save = _pendingSave is { } bytes ? Keep($"walk/{_walks}.sav", bytes) : "";
            _pendingSave = null;
            _entries.WalkStart(new WalkStartEntry(save, Keep($"settings/{++_settingsFiles}.json", System.Text.Encoding.UTF8.GetBytes(settingsJson)), showsLoading));
            (_walkFrames, _combined, _active) = (0, FrameHasher.CombinedStart, true);
        }
    }

    /// <summary>
    /// A pack the session plays (a mod a walk plays, the language pack it draws in), by its kind and id; <paramref name="describe"/> gives its id, version, content
    /// hash and rules when a snapshot first needs them (hashing a large pack waits until a report is made). A pack noted again is kept once.
    /// </summary>
    public void PackPlayed(string kind, string id, Func<RecordedPack> describe)
    {
        lock (_gate)
        {
            var key = kind + ":" + id;
            if (_packs.TryAdd(key, new Lazy<RecordedPack>(describe)))
            {
                _packOrder.Add(key);
            }
        }
    }

    /// <summary>The settings changed while the game plays (the settings screen, the options book): the game is given them before the next frame.</summary>
    public void SettingsChanged(string settingsJson)
    {
        lock (_gate)
        {
            _entries.Note("settings:" + Keep($"settings/{++_settingsFiles}.json", System.Text.Encoding.UTF8.GetBytes(settingsJson)));
        }
    }

    /// <summary>A host action between two frames (see the class's remarks).</summary>
    public void Note(string text)
    {
        lock (_gate)
        {
            _entries.Note(text);
            _active &= text != "walk-ended";
        }
    }

    /// <summary>A frame's input, before the game is given it (so a frame that fails is in the tape).</summary>
    public void Input(in FrameInput input)
    {
        lock (_gate)
        {
            _entries.Frame(input);
        }
    }

    /// <summary>The hash of the output of the frame <see cref="Input"/> noted; every <see cref="CheckpointEvery"/> frames it is written down.</summary>
    public void Output(ulong hash)
    {
        lock (_gate)
        {
            _combined = FrameHasher.Combine(_combined, hash);
            _frames++;
            if (++_walkFrames % CheckpointEvery == 0)
            {
                _entries.Checkpoint(_walkFrames, _combined);
            }
        }
    }

    /// <summary>The recording as it is now (the session goes on): a checkpoint is added where the running walk is.</summary>
    public SessionRecording Snapshot()
    {
        lock (_gate)
        {
            if (_active && _walkFrames % CheckpointEvery != 0)
            {
                _entries.Checkpoint(_walkFrames, _combined);
            }
            return new SessionRecording
            {
                Header = new RecordingHeader
                {
                    Program = _program, Commit = _commit, Frames = _frames, Walks = _walks, Cut = _tape.Full || _filesCut, NotReplayable = _notReplayable,
                    Packs = [.. _packOrder.Select(k => _packs[k].Value)],
                },
                Tape = _tape.Snapshot(),
                Files = new Dictionary<string, byte[]>(_files, StringComparer.Ordinal),
            };
        }
    }

    /// <summary>One line for a report: how much the recording holds.</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"since the program started: {Frames} frames in {_walks} walk(s), {Math.Max(1, _tape.PackedBytes / 1024)} KB")
        + (_tape.Full ? "; cut at its limit (the end of the session is not in it)" : "")
        + (_filesCut ? "; a saved game left out (the saves folder is over the limit)" : "")
        + (_notReplayable.Length > 0 ? $"; not replayable from its start: {_notReplayable}" : "");

    // what the game read from the player's folder the first time (before anything was written there), by name
    internal void Read(string name, byte[]? bytes)
    {
        lock (_gate)
        {
            if (bytes is not null && !_written.Contains(name))
            {
                Keep(name, bytes);
            }
        }
    }

    internal void Wrote(string name)
    {
        lock (_gate)
        {
            _written.Add(name);
        }
    }

    internal void Now(DateTime now)
    {
        lock (_gate)
        {
            _entries.Now(now.Ticks);
        }
    }

    // a file kept by name, once, within the limit; returns the name ("" when it was left out)
    private string Keep(string name, byte[] bytes)
    {
        if (_files.ContainsKey(name))
        {
            return name;
        }
        if (_fileBytes + bytes.Length > FilesLimit)
        {
            _filesCut = true;
            return "";
        }
        _fileBytes += bytes.Length;
        _files[name] = bytes;
        return name;
    }
}

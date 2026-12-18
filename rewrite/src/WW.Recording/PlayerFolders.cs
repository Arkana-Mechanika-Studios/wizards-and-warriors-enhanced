using WW.Runner.Flow;
using WW.Runner.Walk;

namespace WW.Recording;

/// <summary>
/// The player's folder as the recording sees it: every answer the real folder gives the game the first time is kept (a slot's bytes, the roster, the time
/// of day), so a replay answers the same.
/// </summary>
// new: not in the original; a decorator of the host's folder for the input recording
public sealed class RecordingPlayerFolder(IPlayerFolder inner, SessionRecorder recorder) : IPlayerFolder
{
    /// <summary>The recording's name of a slot.</summary>
    public static string SlotName(int slot) => $"slot/{slot:00}";

    /// <summary>The recording's name of a file of the folder.</summary>
    public static string FileName(string name) => "file/" + name;

    /// <summary>The folder the game really reads and writes (the host reaches its own type through it).</summary>
    public IPlayerFolder Inner => inner;

    /// <summary>The folder a game's save folder really is: the one a recording wraps, or the folder itself.</summary>
    public static ISaveFolder? Real(ISaveFolder? folder) => folder is RecordingPlayerFolder recording ? recording.Inner : folder;

    /// <inheritdoc/>
    public byte[]? Read(int slot)
    {
        var bytes = inner.Read(slot);
        recorder.Read(SlotName(slot), bytes);
        return bytes;
    }

    /// <inheritdoc/>
    public void Write(int slot, byte[] bytes)
    {
        recorder.Wrote(SlotName(slot));
        inner.Write(slot, bytes);
    }

    /// <inheritdoc/>
    public DateTime Now
    {
        get
        {
            var now = inner.Now;
            recorder.Now(now);
            return now;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<int> NewestFirst() => inner.NewestFirst();

    /// <inheritdoc/>
    public byte[]? ReadFile(string name)
    {
        var bytes = inner.ReadFile(name);
        recorder.Read(FileName(name), bytes);
        return bytes;
    }

    /// <inheritdoc/>
    public void WriteFile(string name, byte[] bytes)
    {
        recorder.Wrote(FileName(name));
        inner.WriteFile(name, bytes);
    }
}

/// <summary>
/// The player's folder of a replay: what the recording kept of the real one, answered the first time; what the game writes stays in memory and is read
/// back, as in the real folder. The time of day is the recorded one, in order.
/// </summary>
// new: not in the original; the replay's side of the recorded folder
public sealed class ReplayPlayerFolder(IReadOnlyDictionary<string, byte[]> recorded, Queue<long> nows) : IPlayerFolder
{
    private readonly Dictionary<string, byte[]> _now = new(recorded, StringComparer.Ordinal);

    /// <inheritdoc/>
    public byte[]? Read(int slot) => _now.GetValueOrDefault(RecordingPlayerFolder.SlotName(slot));

    /// <inheritdoc/>
    public void Write(int slot, byte[] bytes) => _now[RecordingPlayerFolder.SlotName(slot)] = bytes;

    /// <inheritdoc/>
    public DateTime Now => new(nows.Count > 0 ? nows.Dequeue() : throw new ReplayDivergedException("the game asked for the time of day more often than the recording did"));

    /// <inheritdoc/>
    public IReadOnlyList<int> NewestFirst() => [];

    /// <inheritdoc/>
    public byte[]? ReadFile(string name) => _now.GetValueOrDefault(RecordingPlayerFolder.FileName(name));

    /// <inheritdoc/>
    public void WriteFile(string name, byte[] bytes) => _now[RecordingPlayerFolder.FileName(name)] = bytes;
}

/// <summary>A replay asked the host for something the recording does not hold: the run differs from the recorded one.</summary>
// new: not in the original; a replay's own stop
public sealed class ReplayDivergedException(string message) : Exception(message);

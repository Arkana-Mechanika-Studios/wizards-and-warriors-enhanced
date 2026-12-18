using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// A save folder in memory: the slots a host or a replay starts from, and what the game writes kept beside them (the slots, the roster, the shops' stock),
/// at a fixed clock. A replay gives its game the recording's saves this way; a test reads back what was written.
/// </summary>
// new: an IPlayerFolder without files (the runner reads and writes none of its own)
public sealed class MemorySaveFolder(IReadOnlyDictionary<int, byte[]> slots, DateTime now) : Flow.IPlayerFolder
{
    private readonly Dictionary<int, byte[]> _slots = new(slots);
    private readonly Dictionary<string, byte[]> _files = [];
    private int? _newest = slots.Count == 0 ? null : slots.Keys.Max();

    /// <summary>The slots written since the start, by number.</summary>
    public Dictionary<int, byte[]> Written { get; } = [];

    /// <inheritdoc/>
    public byte[]? Read(int slot) => _slots.GetValueOrDefault(slot);

    /// <inheritdoc/>
    public void Write(int slot, byte[] bytes)
    {
        _slots[slot] = bytes;
        Written[slot] = bytes;
        _newest = slot;
    }

    /// <inheritdoc/>
    /// <remarks>The clock is fixed: the slot written last, then the others from the highest down.</remarks>
    public IReadOnlyList<int> NewestFirst() => [.. _slots.Keys.OrderByDescending(s => s == _newest).ThenByDescending(s => s)];

    /// <inheritdoc/>
    public byte[]? ReadFile(string name) => _files.GetValueOrDefault(name);

    /// <inheritdoc/>
    public void WriteFile(string name, byte[] bytes) => _files[name] = bytes;

    /// <inheritdoc/>
    public DateTime Now => now;
}

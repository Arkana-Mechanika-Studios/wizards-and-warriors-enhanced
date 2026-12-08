using System.Collections.ObjectModel;

namespace WW.Core.Scripts;

/// <summary>One of an NPC record's 16 waiting entries (18 bytes at +0x2EC) as the record holds it: a wait's four fields, then two dwords no rule reads.</summary>
/// <param name="Member">The party slot (+0).</param>
/// <param name="Kind">The kind (+2).</param>
/// <param name="Resume">Where the script resumes (+4).</param>
/// <param name="MsLeft">The milliseconds left (+6).</param>
/// <param name="Word10">The dword +10, zeroed by an add.</param>
/// <param name="Word14">The dword +14, left by an add.</param>
// orig: NPCGreet_ (npc.c); as the original behaves: the entry's words +0, +2, +4 and dwords +6, +10
public readonly record struct WaitEntry(short Member, short Kind, short Resume, int MsLeft, int Word10, int Word14);

/// <summary>
/// An NPC's waiting runs (count +0x2E8, 16 entries at +0x2EC) and its 16 entries as the record holds them: an entry past the count keeps what was last in it,
/// since the record drops an entry by moving the later ones down and never clears the last.
/// </summary>
// orig: NPCGreet_, KillLocalQEvents_, PurgeNpcLocQ_, NPCCodeLoop_, SetNpcAlone_ (npc.c): an entry is
// written at the count's place, its dword +10 zeroed (by NPCGreet_ and by ExecuteCode_'s wait), +14 left; a drop moves the whole entries after it down one
// (q[j] = q[j + 1] up to the new count); a clear sets the count to 0 only
// orig: ExecuteCode_ (npc.c); as the original behaves: zeroes the new entry's dword +10
public sealed class WaitQueue : Collection<ScriptWait>
{
    private readonly WaitEntry[] _entries = new WaitEntry[NpcMind.QueueSize];

    /// <summary>The entries are set (the record as a segment's read left them); the waits must be added after.</summary>
    public void TakeEntries(IReadOnlyList<WaitEntry> entries)
    {
        for (var i = 0; i < _entries.Length && i < entries.Count; i++)
        {
            _entries[i] = entries[i];
        }
    }

    /// <summary>The 16 entries now: the waits with their values now, the places past the count as they were left.</summary>
    public WaitEntry[] EntriesNow()
    {
        Keep();
        return [.. _entries];
    }

    /// <inheritdoc/>
    protected override void InsertItem(int index, ScriptWait item)
    {
        Keep();
        base.InsertItem(index, item);
        if (index < NpcMind.QueueSize)
        {
            _entries[index] = _entries[index] with { Word10 = 0 };
        }
        Keep();
    }

    /// <inheritdoc/>
    protected override void RemoveItem(int index)
    {
        Keep();
        var last = Math.Min(Count, NpcMind.QueueSize) - 1;
        Array.Copy(_entries, index + 1, _entries, index, Math.Max(0, last - index));
        base.RemoveItem(index);
    }

    /// <inheritdoc/>
    protected override void SetItem(int index, ScriptWait item)
    {
        base.SetItem(index, item);
        Keep();
    }

    /// <inheritdoc/>
    protected override void ClearItems()
    {
        Keep();
        base.ClearItems();
    }

    // the waits in their places, with their values now (a wait's milliseconds run down in place); the places past the count are left
    private void Keep()
    {
        for (var i = 0; i < Count && i < NpcMind.QueueSize; i++)
        {
            var w = this[i];
            _entries[i] = _entries[i] with { Member = w.Member, Kind = w.Kind, Resume = w.Resume, MsLeft = w.MsLeft };
        }
    }
}

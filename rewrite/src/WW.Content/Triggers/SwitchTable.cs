using WW.Content.Records;

namespace WW.Content.Triggers;

/// <summary>One switch of a spoke (D6SWITnn.DAT): a lever, button or brush that toggles a world state or runs a trigger.</summary>
// orig: LoadSwitches_ (events.c), HitTheSwitch_ (events.c), SetLinkSwitch_ (events.c)
public sealed record SwitchRecord
{
    /// <summary>Switch number (1-based).</summary>
    public required int Id { get; init; }

    /// <summary>All 20 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Object id, or for a BSP entity (<see cref="IsBspEntity"/>) bsp * 100000 + entity number.</summary>
    public required int ObjectId { get; init; }

    /// <summary>Next switch of a ring of linked switches; 0 = none.</summary>
    public required int LinkedSwitch { get; init; }

    /// <summary>Zero or more: world state set to the switch position; below zero: runs trigger -Target.</summary>
    public required short Target { get; init; }

    /// <summary>Sound record played on toggle; 0 = the prop's own sound.</summary>
    public required short Sound { get; init; }

    /// <summary>Item required to use the switch; 0 = none.</summary>
    public required short KeyItem { get; init; }

    /// <summary>True when the switch is a BSP entity, false for a placed object.</summary>
    public required bool IsBspEntity { get; init; }

    /// <summary>Bits: 1 animate model, 2 consume key, 4 give key back when switched off, 8 hide polygons, 0x10 key latches, 0x20 key needed even when on, 0x40 only via "use item" (medium confidence).</summary>
    public required byte Flags { get; init; }

    /// <summary>Whether the switch can be used.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Initial position, applied to the world state at load.</summary>
    public required bool On { get; init; }

    /// <summary>Disable after one use.</summary>
    public required bool OneShot { get; init; }

    /// <summary>Run-time "unlocked" byte (stale in the file; medium confidence).</summary>
    public required byte UnlockedRuntime { get; init; }
}

/// <summary>Reader for D6SWITnn.DAT (record size 0x14 = 20 bytes, at most 254 switches).</summary>
// orig: LoadSwitches_ (events.c)
public static class SwitchTable
{
    private const int RecordSize = 0x14;

    /// <summary>Parses one spoke's switch file.</summary>
    public static RecordTable<SwitchRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6SWIT.DAT", Decode);

    private static SwitchRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6SWIT.DAT record {id}");
        return new SwitchRecord
        {
            Id = id,
            RecordBytes = bytes,
            ObjectId = r.ReadInt32(),
            LinkedSwitch = r.ReadInt32(),
            Target = r.ReadInt16(),
            Sound = r.ReadInt16(),
            KeyItem = r.ReadInt16(),
            IsBspEntity = r.ReadByte() != 0,
            Flags = r.ReadByte(),
            Enabled = r.ReadByte() != 0,
            On = r.ReadByte() != 0,
            OneShot = r.ReadByte() != 0,
            UnlockedRuntime = r.ReadByte(),
        };
    }
}

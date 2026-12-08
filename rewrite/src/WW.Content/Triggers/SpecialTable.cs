using WW.Content.Records;

namespace WW.Content.Triggers;

/// <summary>The condition a special tests.</summary>
// orig: CheckSpecials_ (events.c)
public enum SpecialCondition : byte
{
    /// <summary>The world clock is inside [a, b) (wraps around midnight).</summary>
    WorldClockBetween = 1,
    /// <summary>All listed objects are dead.</summary>
    AllObjectsDead = 2,
    /// <summary>The party has the item.</summary>
    PartyHasItem = 3,
}

/// <summary>One special of a spoke (D6SPECnn.DAT): a condition checked every frame that fires a trigger or sets a state.</summary>
// orig: LoadSpecials_ (events.c), CheckSpecials_ (events.c)
public sealed record SpecialRecord
{
    /// <summary>Special number (1-based).</summary>
    public required int Id { get; init; }

    /// <summary>All 28 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>World state set to the condition result when no trigger is given.</summary>
    public required short State { get; init; }

    /// <summary>Always -1 in the shipped files (meaning unknown, UNCERTAIN).</summary>
    public required short Reserved02 { get; init; }

    /// <summary>Trigger number fired when the condition holds.</summary>
    public required short Trigger { get; init; }

    /// <summary>Which condition is tested.</summary>
    public required SpecialCondition Condition { get; init; }

    /// <summary>Whether the special is active.</summary>
    public required byte Enabled { get; init; }

    /// <summary>Unknown byte at +0x08 (UNCERTAIN).</summary>
    public required byte Reserved08 { get; init; }

    /// <summary>Non-zero: disable once the condition has held.</summary>
    public required byte OneShot { get; init; }

    /// <summary>Condition arguments: clock start and end, up to four object ids, or an item id.</summary>
    public required IReadOnlyList<int> Arguments { get; init; }
}

/// <summary>Reader for D6SPECnn.DAT (record size 0x1C = 28 bytes, at most 127 specials).</summary>
// orig: LoadSpecials_ (events.c)
public static class SpecialTable
{
    private const int RecordSize = 0x1C;
    private const int ArgumentCount = 4;

    /// <summary>Parses one spoke's specials file (a spoke without specials ships only the 4-byte count).</summary>
    public static RecordTable<SpecialRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6SPEC.DAT", Decode);

    private static SpecialRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6SPEC.DAT record {id}");
        var state = r.ReadInt16();
        var reserved02 = r.ReadInt16();
        var trigger = r.ReadInt16();
        var condition = (SpecialCondition)r.ReadByte();
        var enabled = r.ReadByte();
        var reserved08 = r.ReadByte();
        var oneShot = r.ReadByte();
        r.Seek(0x0C); // +0x0A: two unused bytes
        return new SpecialRecord
        {
            Id = id,
            RecordBytes = bytes,
            State = state,
            Reserved02 = reserved02,
            Trigger = trigger,
            Condition = condition,
            Enabled = enabled,
            Reserved08 = reserved08,
            OneShot = oneShot,
            Arguments = FixedRecordFile.ReadInt32s(r, ArgumentCount),
        };
    }
}

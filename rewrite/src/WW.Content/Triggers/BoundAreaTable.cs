using WW.Content.Records;
using WW.Core;

namespace WW.Content.Triggers;

/// <summary>Which actors a bound area reacts to.</summary>
// orig: CheckBounds_ (events.c)
public enum BoundAreaActors : byte
{
    /// <summary>Party members.</summary>
    PartyMembers = 0,
    /// <summary>Party slots 0 to 5.</summary>
    PartySlots = 1,
    /// <summary>Creatures that are not hidden.</summary>
    VisibleCreatures = 2,
    /// <summary>Creatures outside the party.</summary>
    NonPartyCreatures = 3,
    /// <summary>One specific object.</summary>
    SingleObject = 4,
    /// <summary>All creatures.</summary>
    AllCreatures = 5,
}

/// <summary>One boundary box of a spoke (D6BOUNnn.DAT) that fires a trigger or sets a state for actors inside it.</summary>
// orig: LoadBoundAreaData_ (events.c), CheckBounds_ (events.c)
public sealed record BoundAreaRecord
{
    /// <summary>Bound area number (1-based).</summary>
    public required int Id { get; init; }

    /// <summary>All 40 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>World state set each frame when no trigger is given.</summary>
    public required short State { get; init; }

    /// <summary>BSP the box is relative to; -1 means the world (the loader adds the BSP origin to the corners).</summary>
    public required short Bsp { get; init; }

    /// <summary>Trigger number fired for each actor inside; below 1 means state mode.</summary>
    public required short Trigger { get; init; }

    /// <summary>1 on, 0x3F per-party-member mask mode.</summary>
    public required byte Enabled { get; init; }

    /// <summary>Party members already handled (run-time scratch, stale in the file).</summary>
    public required byte HandledMask { get; init; }

    /// <summary>0 repeat, 1 disable after the first hit, 2 once per party member.</summary>
    public required byte OneShot { get; init; }

    /// <summary>Which actors count.</summary>
    public required BoundAreaActors Actors { get; init; }

    /// <summary>Minimum corner of the box.</summary>
    public required Vec3 Min { get; init; }

    /// <summary>Maximum corner of the box.</summary>
    public required Vec3 Max { get; init; }

    /// <summary>The object tested when <see cref="Actors"/> is <see cref="BoundAreaActors.SingleObject"/>.</summary>
    public required int ObjectId { get; init; }
}

/// <summary>Reader for D6BOUNnn.DAT (record size 0x28 = 40 bytes, at most 255 areas).</summary>
// orig: LoadBoundAreaData_ (events.c)
public static class BoundAreaTable
{
    private const int RecordSize = 0x28;

    /// <summary>Parses one spoke's bound area file.</summary>
    public static RecordTable<BoundAreaRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6BOUN.DAT", Decode);

    private static BoundAreaRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6BOUN.DAT record {id}");
        var state = r.ReadInt16();
        var bsp = r.ReadInt16();
        var trigger = r.ReadInt16();
        var enabled = r.ReadByte();
        var handled = r.ReadByte();
        var oneShot = r.ReadByte();
        var actors = (BoundAreaActors)r.ReadByte();
        r.Seek(0x0C); // +0x0A: two unused bytes
        var min = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        var max = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        return new BoundAreaRecord
        {
            Id = id,
            RecordBytes = bytes,
            State = state,
            Bsp = bsp,
            Trigger = trigger,
            Enabled = enabled,
            HandledMask = handled,
            OneShot = oneShot,
            Actors = actors,
            Min = min,
            Max = max,
            ObjectId = r.ReadInt32(),
        };
    }
}

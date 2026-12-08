using System.Buffers.Binary;
using WW.Core.Items;

namespace WW.Content.Records;

/// <summary>Reads a level's locks and traps (<c>D6TRAPnn.DAT</c>, nn the spoke): a count, then 36-byte records, the first at 36.</summary>
// orig: InitSpokeTraps_ (traps.c); fread of the count (at most 255), then each record from 36 * (i + 1) into gTrap; the fields as Trap names them
public static class TrapReader
{
    /// <summary>The size of a record.</summary>
    public const int RecordSize = 36;
    /// <summary>The most records a level may have (the original stops with an error at 256).</summary>
    public const int Most = 255;

    /// <summary>The traps of a file.</summary>
    public static IReadOnlyList<Trap> Read(ReadOnlySpan<byte> file)
    {
        var count = BinaryPrimitives.ReadInt32LittleEndian(file);
        if (count is < 0 or > Most || file.Length < RecordSize * (count + 1))
        {
            throw new InvalidDataException($"D6TRAP: {count} records in {file.Length} bytes");
        }
        var traps = new Trap[count];
        for (var i = 0; i < count; i++)
        {
            traps[i] = Record(file.Slice(RecordSize * (i + 1), RecordSize));
        }
        return traps;
    }

    private static Trap Record(ReadOnlySpan<byte> r)
    {
        var t = new Trap
        {
            ObjectId = BinaryPrimitives.ReadInt32LittleEndian(r),
            Kinds = BinaryPrimitives.ReadInt32LittleEndian(r[4..]),
            Kind = BinaryPrimitives.ReadInt32LittleEndian(r[8..]),
            State = BinaryPrimitives.ReadInt16LittleEndian(r[0xC..]),
            TreasureRecord = BinaryPrimitives.ReadInt16LittleEndian(r[0xE..]),
            Inspected = BinaryPrimitives.ReadInt16LittleEndian(r[0x10..]),
            SetOffs = BinaryPrimitives.ReadInt16LittleEndian(r[0x12..]),
            Level = r[0x14],
            NeverSprings = r[0x15],
            AbsentChance = r[0x1C],
            MonsterChance = r[0x1D],
            MonsterType = BinaryPrimitives.ReadInt16LittleEndian(r[0x1E..]),
            MonsterKind = BinaryPrimitives.ReadInt32LittleEndian(r[0x20..]),
        };
        r.Slice(0x16, t.Ratings.Length).CopyTo(t.Ratings);
        return t;
    }
}

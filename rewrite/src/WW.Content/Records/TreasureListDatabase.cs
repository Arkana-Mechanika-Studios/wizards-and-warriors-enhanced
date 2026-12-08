namespace WW.Content.Records;

/// <summary>A range of item numbers in a treasure list; unused when <c>First</c> is 0 or less; a single item when <c>Last</c> does not exceed <c>First</c>.</summary>
/// <param name="First">First D6ITEM record of the range.</param>
/// <param name="Last">Last D6ITEM record of the range.</param>
// orig: GetTreasureListItem_ (treasure.c)
public readonly record struct ItemRange(short First, short Last);

/// <summary>One treasure list from D6TRLIST.DAT (60 bytes): a name and ten item ranges.</summary>
// orig: LoadTreasureLists_ (treasure.c), GetTreasureListItem_ (treasure.c)
public sealed record TreasureListRecord
{
    /// <summary>List number (1-based), referenced by kind-3 treasure entries.</summary>
    public required int Id { get; init; }

    /// <summary>All 60 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>List name (editor only).</summary>
    public required string Name { get; init; }

    /// <summary>The ten ranges in file order.</summary>
    public required IReadOnlyList<ItemRange> Ranges { get; init; }
}

/// <summary>Reader for D6TRLIST.DAT.</summary>
// orig: LoadTreasureLists_ (treasure.c)
public static class TreasureListDatabase
{
    private const int RecordSize = 0x3C;
    private const int NameSize = 20;
    private const int RangeCount = 10;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<TreasureListRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6TRLIST.DAT", Decode);

    private static TreasureListRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6TRLIST.DAT record {id}");
        var name = r.ReadFixedString(NameSize);
        var ranges = new ItemRange[RangeCount];
        for (var i = 0; i < ranges.Length; i++)
        {
            ranges[i] = new ItemRange(r.ReadInt16(), r.ReadInt16());
        }
        return new TreasureListRecord { Id = id, RecordBytes = bytes, Name = name, Ranges = ranges };
    }
}

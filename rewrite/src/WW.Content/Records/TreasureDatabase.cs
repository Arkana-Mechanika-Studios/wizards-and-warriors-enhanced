namespace WW.Content.Records;

/// <summary>What one treasure entry hands out.</summary>
// orig: SetChestTreasure_ (traps.c), MakeMonInventory_ (monster.c), LoadNPCInventory_ (npc.c)
public enum TreasureEntryKind : short
{
    /// <summary>Unused entry.</summary>
    Unused = 0,
    /// <summary>Item number rolled as dice (a fixed item is 0 dice, 0 sides, bonus = item).</summary>
    ItemDice = 1,
    /// <summary>Same as <see cref="ItemDice"/> (the data uses both).</summary>
    ItemDiceAlternate = 2,
    /// <summary>Item taken from treasure lists A, B or C (<see cref="TreasureEntry"/> value A/B/C are list numbers).</summary>
    ItemFromLists = 3,
    /// <summary>Experience points rolled as dice, shared by the party (chests only).</summary>
    Experience = 4,
}

/// <summary>One of the ten entries of a treasure record.</summary>
/// <param name="Kind">What the entry gives.</param>
/// <param name="ChancePercent">Chance in percent that the entry is used.</param>
/// <param name="ValueA">Dice count (kinds 1, 2, 4) or first list number (kind 3).</param>
/// <param name="ValueB">Dice sides (kinds 1, 2, 4) or second list number (kind 3).</param>
/// <param name="ValueC">Dice bonus (kinds 1, 2, 4) or fallback list number (kind 3).</param>
/// <param name="PercentA">Kind 3: chance in percent for list A.</param>
/// <param name="PercentB">Kind 3: chance in percent for list B.</param>
// orig: SetChestTreasure_ (traps.c)
public readonly record struct TreasureEntry(TreasureEntryKind Kind, short ChancePercent, int ValueA, int ValueB, int ValueC, short PercentA, short PercentB);

/// <summary>One treasure record from D6TREAS.DAT (200 bytes: ten 20-byte entries).</summary>
// orig: SetChestTreasure_ (traps.c), MakeMonInventory_ (monster.c), LoadNPCInventory_ (npc.c)
public sealed record TreasureRecord
{
    /// <summary>Record number (1-based).</summary>
    public required int Id { get; init; }

    /// <summary>All 200 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>The ten entries in file order.</summary>
    public required IReadOnlyList<TreasureEntry> Entries { get; init; }
}

/// <summary>Reader for D6TREAS.DAT.</summary>
// orig: SetChestTreasure_ (traps.c)
public static class TreasureDatabase
{
    private const int RecordSize = 200;
    private const int EntryCount = 10;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<TreasureRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6TREAS.DAT", Decode);

    private static TreasureRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6TREAS.DAT record {id}");
        var entries = new TreasureEntry[EntryCount];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = new TreasureEntry((TreasureEntryKind)r.ReadInt16(), r.ReadInt16(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(),
                r.ReadInt16(), r.ReadInt16());
        }
        return new TreasureRecord { Id = id, RecordBytes = bytes, Entries = entries };
    }
}

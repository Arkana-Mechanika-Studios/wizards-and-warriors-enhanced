namespace WW.Content.Records;

/// <summary>One NPC from D6NPC.DAT (36 bytes). Dialogue lives in NPCDATA.PAK, so NPC ids stay below 160.</summary>
// orig: LoadNPC_ (npc.c), LoadNPCNames_ (jentry.c)
public sealed record NpcRecord
{
    /// <summary>NPC id (1-based), the value of a monster's NPC field.</summary>
    public required int Id { get; init; }

    /// <summary>All 36 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>NPC name (23 characters at most).</summary>
    public required string Name { get; init; }

    /// <summary>Gold carried.</summary>
    public required uint Gold { get; init; }

    /// <summary>D6TREAS record for the NPC's inventory.</summary>
    public required ushort InventoryTreasureA { get; init; }

    /// <summary>Price percentage used when trading (medium confidence).</summary>
    public required ushort PricePercent { get; init; }

    /// <summary>Greater than 0 enables <see cref="PricePercent"/> (medium confidence).</summary>
    public required ushort Trader { get; init; }

    /// <summary>Second D6TREAS record for the NPC's inventory.</summary>
    public required ushort InventoryTreasureB { get; init; }
}

/// <summary>Reader for D6NPC.DAT.</summary>
// orig: LoadNPC_ (npc.c)
public static class NpcDatabase
{
    private const int RecordSize = 0x24;
    private const int NameSize = 24;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<NpcRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6NPC.DAT", Decode);

    private static NpcRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6NPC.DAT record {id}");
        return new NpcRecord
        {
            Id = id,
            RecordBytes = bytes,
            Name = r.ReadFixedString(NameSize),
            Gold = r.ReadUInt32(),
            InventoryTreasureA = r.ReadUInt16(),
            PricePercent = r.ReadUInt16(),
            Trader = r.ReadUInt16(),
            InventoryTreasureB = r.ReadUInt16(),
        };
    }
}

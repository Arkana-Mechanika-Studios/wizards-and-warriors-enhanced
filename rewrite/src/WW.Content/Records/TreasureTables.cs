using WW.Core.Items;

namespace WW.Content.Records;

/// <summary>The treasure records and lists as the item rules read them (D6TREAS.DAT, D6TRLIST.DAT).</summary>
// orig: LoadTreasureLists_ (treasure.c), MakeMonInventory_ (monster.c); the records the original reads into memory and points at
public static class TreasureTables
{
    /// <summary>Each treasure record's ten entries, by record number (index 0 is no record).</summary>
    public static IReadOnlyList<IReadOnlyList<WW.Core.Items.TreasureEntry>?> Records(ReadOnlyMemory<byte> file)
    {
        var table = TreasureDatabase.Parse(file);
        var records = new IReadOnlyList<WW.Core.Items.TreasureEntry>?[table.Records.Count + 1];
        for (var id = 1; id <= table.Records.Count; id++)
        {
            records[id] = table[id].Entries.Select(e =>
            {
                var entry = new WW.Core.Items.TreasureEntry { Kind = (short)e.Kind, Chance = e.ChancePercent, ChanceFirst = e.PercentA, ChanceSecond = e.PercentB };
                entry.Values[0] = e.ValueA;
                entry.Values[1] = e.ValueB;
                entry.Values[2] = e.ValueC;
                return entry;
            }).ToArray();
        }
        return records;
    }

    /// <summary>The treasure lists by list number (index 0 is an empty list).</summary>
    public static IReadOnlyList<TreasureList> Lists(ReadOnlyMemory<byte> file)
    {
        var table = TreasureListDatabase.Parse(file);
        var lists = new TreasureList[table.Records.Count + 1];
        lists[0] = new TreasureList(new short[TreasureList.Ranges], new short[TreasureList.Ranges]);
        for (var id = 1; id <= table.Records.Count; id++)
        {
            var ranges = table[id].Ranges;
            lists[id] = new TreasureList(ranges.Select(r => r.First).ToArray(), ranges.Select(r => r.Last).ToArray());
        }
        return lists;
    }
}

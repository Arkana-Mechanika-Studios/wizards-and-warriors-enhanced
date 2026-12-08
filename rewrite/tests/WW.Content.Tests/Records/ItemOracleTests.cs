using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>
/// Oracle check: the item table the ORIGINAL holds in memory after LoadItems_ (dumped from the running port build by
/// a study tool, kept in scratch/, never committed) equals what the rewrite's reader makes of D6ITEM.DAT.
/// The reader's records are re-serialised and compared with the memory bytes record by record, so every decoded field and
/// every kept byte is proven against the original's own copy. Reported "NOT RUN" when the dump is absent.
/// </summary>
// new: replaces nothing in the original; oracle test (study section 3.1, level "data readers")
public sealed class ItemOracleTests
{
    private const int RecordSize = 0x11C;

    [Fact]
    public void ItemRecordsEqualTheOriginalsMemoryAfterLoadItems()
    {
        var memory = OracleDumps.Read("item", nameof(ItemRecordsEqualTheOriginalsMemoryAfterLoadItems));
        var files = GameFiles.Find("D6ITEM.DAT");
        if (memory is null || files.Count == 0)
        {
            return;
        }
        var table = ItemDatabase.Parse(File.ReadAllBytes(files[0]));
        Assert.Equal((table.Records.Count + 1) * RecordSize, memory.Length);
        for (var i = 1; i <= table.Records.Count; i++)
        {
            var expected = memory.AsSpan(i * RecordSize, RecordSize);
            Assert.True(expected.SequenceEqual(RecordWriters.Item(table[i])), $"item record {i} differs from the original's memory");
        }
    }
}

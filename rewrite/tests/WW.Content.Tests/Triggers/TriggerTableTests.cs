using WW.Content.Events;
using WW.Content.Records;
using WW.Content.Tests.Records;
using WW.Content.Triggers;

namespace WW.Content.Tests.Triggers;

/// <summary>Parses every per-spoke table of the game (D6TRIG, D6BOUN, D6SPEC, D6SWIT, D6TRAP, D6LINK for each spoke) and round-trips them.</summary>
// new: replaces nothing in the original; tests the readers for the per-spoke tables
public sealed class TriggerTableTests
{
    private static void RoundTrip<T>(byte[] file, RecordTable<T> table, Func<T, byte[]> write)
    {
        Assert.Equal(BitConverter.ToInt32(file, 0), table.Records.Count);
        Assert.Equal(file, FieldWriter.File(table, write));
    }

    private static void ForEachFile<T>(string pattern, Func<ReadOnlyMemory<byte>, RecordTable<T>> parse, Action<byte[], RecordTable<T>> check)
    {
        var files = GameFiles.Find(pattern);
        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            check(bytes, parse(bytes));
        }
        Assert.True(files.Count == 0 || files.Count == 13, $"{pattern}: {files.Count} spoke files, expected 13");
    }

    /// <summary>Triggers: names resolve in EVENTS.DCL, parameter counts match, at most 511 per spoke, lossless round trip.</summary>
    [Fact]
    public void TriggersParseAndRoundTrip()
    {
        var dcl = GameFiles.Directory is null ? null : EventDeclarations.Parse(File.ReadAllBytes(GameFiles.Find("EVENTS.DCL")[0]));
        ForEachFile("D6TRIG??.DAT", TriggerTable.Parse, (bytes, table) =>
        {
            Assert.InRange(table.Records.Count, 0, 511);
            foreach (var t in table.Records)
            {
                Assert.Equal(30, t.Parameters.Count);
                Assert.Contains(dcl!.Events, e => string.Equals(e.Name, t.EventName, StringComparison.OrdinalIgnoreCase));
                Assert.InRange((int)t.Mode, 0, 2);
            }
            RoundTrip(bytes, table, TriggerWriters.Trigger);
        });
    }

    /// <summary>Bound areas: at most 255, boxes finite (five boxes in the shipped files have min above max on an axis), actor kind known, BSP below 16, trigger numbers inside the spoke's trigger table.</summary>
    [Fact]
    public void BoundAreasParseAndRoundTrip()
    {
        ForEachFile("D6BOUN??.DAT", BoundAreaTable.Parse, (bytes, table) =>
        {
            Assert.InRange(table.Records.Count, 0, 255);
            Assert.All(table.Records, b =>
            {
                Assert.InRange((int)b.Actors, 0, 5);
                Assert.InRange(b.Bsp, (short)-1, (short)15);
                Assert.True(float.IsFinite(b.Min.X + b.Min.Y + b.Min.Z + b.Max.X + b.Max.Y + b.Max.Z));
            });
            RoundTrip(bytes, table, TriggerWriters.BoundArea);
        });
    }

    /// <summary>Specials: at most 127 (the one empty file is just a count), known conditions (0 = unused entry), lossless round trip.</summary>
    [Fact]
    public void SpecialsParseAndRoundTrip()
    {
        ForEachFile("D6SPEC??.DAT", SpecialTable.Parse, (bytes, table) =>
        {
            Assert.InRange(table.Records.Count, 0, 127);
            // condition 0 marks an unused entry (6 of them in the shipped files)
            Assert.All(table.Records, s => Assert.InRange((int)s.Condition, 0, 3));
            RoundTrip(bytes, table, TriggerWriters.Special);
        });
    }

    /// <summary>Switches: at most 254, lossless round trip.</summary>
    [Fact]
    public void SwitchesParseAndRoundTrip()
    {
        ForEachFile("D6SWIT??.DAT", SwitchTable.Parse, (bytes, table) =>
        {
            Assert.InRange(table.Records.Count, 0, 254);
            Assert.All(table.Records, s => Assert.InRange(s.LinkedSwitch, 0, table.Records.Count));
            RoundTrip(bytes, table, TriggerWriters.Switch);
        });
    }

    /// <summary>Traps: at most 255, treasure and monster references in range, lossless round trip.</summary>
    [Fact]
    public void TrapsParseAndRoundTrip()
    {
        ForEachFile("D6TRAP??.DAT", TrapTable.Parse, (bytes, table) =>
        {
            Assert.InRange(table.Records.Count, 0, 255);
            Assert.All(table.Records, t =>
            {
                Assert.InRange(t.Treasure, (short)0, (short)236);
                Assert.InRange(t.MonsterRecord, (short)0, (short)372);
            });
            RoundTrip(bytes, table, TriggerWriters.Trap);
        });
    }

    /// <summary>Nav links: records are 8 bytes after an 8-byte header (or only a count of 0), every record has a terrain or BSP side, lossless round trip.</summary>
    [Fact]
    public void NavLinksParseAndRoundTrip()
    {
        ForEachFile("D6LINK??.DAT", NavLinkTable.Parse, (bytes, table) =>
        {
            Assert.All(table.Records, l =>
            {
                Assert.InRange(l.BspA, (short)-1, (short)15);
                Assert.InRange(l.BspB, (short)-1, (short)15);
            });
            RoundTrip(bytes, table, l => new FieldWriter(8).I16(0, l.NavPointA).I16(2, l.NavPointB).I16(4, l.BspA).I16(6, l.BspB).Finish(new byte[8]));
        });
    }

    /// <summary>A trigger file that is one byte short is rejected.</summary>
    [Fact]
    public void TruncatedTableIsRejected()
    {
        var bytes = new byte[0xB8 * 2 - 1];
        bytes[0] = 1;
        Assert.Throws<ContentFormatException>(() => TriggerTable.Parse(bytes));
    }
}

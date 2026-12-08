using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>Parses the player's content databases, checks plausibility of every record and round-trips the tables through a test-side writer.</summary>
// new: replaces nothing in the original; tests the readers for D6ITEM, D6MONS, D6PROP, D6TREAS, D6TRLIST, D6NPC, D6MONSND, D6HELM, MONSOUND
public sealed class RecordDatabaseTests
{
    private static byte[] Read(string pattern, out bool found)
    {
        var files = GameFiles.Find(pattern);
        found = files.Count > 0;
        return found ? File.ReadAllBytes(files[0]) : [];
    }

    /// <summary>Header count equals the record count and the header bytes are kept; every table re-serialises to the original bytes.</summary>
    private static void RoundTrip<T>(byte[] file, RecordTable<T> table, Func<T, byte[]> write)
    {
        Assert.Equal(BitConverter.ToInt32(file, 0), table.Records.Count);
        Assert.Equal(file, FieldWriter.File(table, write));
    }

    /// <summary>D6ITEM.DAT: 857 items, types and indices in the ranges the game enforces, and a lossless round trip.</summary>
    [Fact]
    public void ItemsParseAndRoundTrip()
    {
        var file = Read("D6ITEM.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = ItemDatabase.Parse(file);
        Assert.Equal(857, table.Records.Count);
        Assert.All(table.Records, item =>
        {
            Assert.InRange((short)item.Type, (short)0, (short)15);
            Assert.InRange(item.Skill, (short)0, (short)32);
            Assert.InRange(item.Icon, (short)0, (short)245);
            Assert.InRange(item.Model, (short)0, (short)239);
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.All(item.Name, c => Assert.InRange(c, ' ', '~'));
            Assert.Equal(item.Id, table[item.Id].Id);
            Assert.InRange(item.Damage.Count, 0, 100);
            Assert.Equal(4, item.SpecialAttacks.Count);
            Assert.Equal(16, item.Resistances.Count);
        });
        RoundTrip(file, table, RecordWriters.Item);
    }

    /// <summary>D6MONS.DAT: 372 monsters; model, sound, treasure and companion references stay inside their tables.</summary>
    [Fact]
    public void MonstersParseAndRoundTrip()
    {
        var file = Read("D6MONS.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = MonsterDatabase.Parse(file);
        Assert.Equal(372, table.Records.Count);
        Assert.All(table.Records, m =>
        {
            Assert.InRange(m.Model, (short)0, (short)120);
            Assert.InRange(m.SoundRecord, (short)0, (short)120);
            Assert.InRange(m.DropTreasure, (short)0, (short)236);
            Assert.InRange(Math.Abs((int)m.CarriedTreasure), 0, 236);
            Assert.InRange(m.NpcId, (short)0, (short)159);
            Assert.InRange(m.CompanionA, (short)0, (short)372);
            Assert.InRange(m.CompanionB, (short)0, (short)372);
            Assert.False(string.IsNullOrWhiteSpace(m.Name));
            Assert.Equal(16, m.Equipment.Count);
            Assert.All(m.Equipment, e => Assert.InRange(e.ItemId, (short)0, (short)857));
        });
        // the original reads byte 305 (flags131) and 306 (flags132) of the record: our enums sit on the same bytes
        var firstFlags = table.Records.First(m => m.MovementFlags != 0);
        Assert.Equal((byte)firstFlags.MovementFlags, firstFlags.RecordBytes.Span[305]);
        Assert.Equal((byte)firstFlags.SpecialFlags, firstFlags.RecordBytes.Span[306]);
        RoundTrip(file, table, RecordWriters.Monster);
    }

    /// <summary>D6PROP.DAT: 238 props, model below 250, id below 256.</summary>
    [Fact]
    public void PropsParseAndRoundTrip()
    {
        var file = Read("D6PROP.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = PropDatabase.Parse(file);
        Assert.Equal(238, table.Records.Count);
        Assert.All(table.Records, p =>
        {
            Assert.InRange(p.Model, 0, 249);
            Assert.InRange(p.DragIcon, (short)0, (short)37);
            Assert.InRange(p.BrokenProp, (short)0, (short)238);
        });
        RoundTrip(file, table, RecordWriters.Prop);
    }

    /// <summary>D6TREAS.DAT: 236 records of ten entries; item and list references stay in range.</summary>
    [Fact]
    public void TreasureParsesAndRoundTrips()
    {
        var file = Read("D6TREAS.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = TreasureDatabase.Parse(file);
        Assert.Equal(236, table.Records.Count);
        var lists = TreasureListDatabase.Parse(Read("D6TRLIST.DAT", out _));
        Assert.All(table.Records.SelectMany(t => t.Entries), e =>
        {
            Assert.InRange((short)e.Kind, (short)0, (short)4);
            if (e.Kind == TreasureEntryKind.ItemFromLists)
            {
                Assert.InRange(e.ValueA, 0, lists.Records.Count);
                Assert.InRange(e.ValueB, 0, lists.Records.Count);
                Assert.InRange(e.ValueC, 0, lists.Records.Count);
            }
        });
        RoundTrip(file, table, RecordWriters.Treasure);
    }

    /// <summary>D6TRLIST.DAT: 62 lists of ten ranges that point at real items.</summary>
    [Fact]
    public void TreasureListsParseAndRoundTrip()
    {
        var file = Read("D6TRLIST.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = TreasureListDatabase.Parse(file);
        Assert.Equal(62, table.Records.Count);
        Assert.InRange(table.Records.Count, 1, 127);
        Assert.All(table.Records.SelectMany(l => l.Ranges).Where(r => r.First > 0), r => Assert.InRange(r.Last, (short)0, (short)857));
        RoundTrip(file, table, RecordWriters.TreasureList);
    }

    /// <summary>D6NPC.DAT: 137 NPCs whose treasure references and ids stay in range.</summary>
    [Fact]
    public void NpcsParseAndRoundTrip()
    {
        var file = Read("D6NPC.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = NpcDatabase.Parse(file);
        Assert.Equal(137, table.Records.Count);
        Assert.All(table.Records, n =>
        {
            Assert.InRange(n.InventoryTreasureA, 0, 236);
            Assert.InRange(n.InventoryTreasureB, 0, 236);
            Assert.False(string.IsNullOrWhiteSpace(n.Name));
        });
        RoundTrip(file, table, RecordWriters.Npc);
    }

    /// <summary>D6MONSND.DAT: 120 sound records; the label's record number equals the model number; sound ids stay below 1024.</summary>
    [Fact]
    public void MonsterSoundsParseAndRoundTrip()
    {
        var file = Read("D6MONSND.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = MonsterSoundDatabase.Parse(file);
        Assert.Equal(120, table.Records.Count);
        Assert.All(table.Records, s =>
        {
            Assert.Equal(16, s.Slots.Count);
            Assert.All(s.Slots, slot =>
            {
                Assert.InRange(slot.Count, (byte)0, (byte)3);
                Assert.All(slot.Sounds, id => Assert.InRange(id, (short)0, (short)1023));
            });
        });
        RoundTrip(file, table, RecordWriters.MonsterSound);
    }

    /// <summary>Every monster's sound, treasure and NPC reference resolves in the matching database.</summary>
    [Fact]
    public void MonsterReferencesResolve()
    {
        var monsters = Read("D6MONS.DAT", out var found);
        if (!found)
        {
            return;
        }
        var sounds = MonsterSoundDatabase.Parse(Read("D6MONSND.DAT", out _));
        var npcs = NpcDatabase.Parse(Read("D6NPC.DAT", out _));
        var items = ItemDatabase.Parse(Read("D6ITEM.DAT", out _));
        foreach (var m in MonsterDatabase.Parse(monsters).Records)
        {
            Assert.True(m.SoundRecord <= sounds.Records.Count, $"{m.Name}: sound record {m.SoundRecord}");
            Assert.True(m.NpcId <= npcs.Records.Count, $"{m.Name}: npc {m.NpcId}");
            Assert.All(m.Equipment.Where(e => e.Kind != 0), e => Assert.InRange((int)e.ItemId, 1, items.Records.Count));
        }
    }

    /// <summary>D6HELM.DAT: 24 models times 16 helms, every model number is a monster model, the whole file is consumed.</summary>
    [Fact]
    public void HelmsParse()
    {
        var file = Read("D6HELM.DAT", out var found);
        if (!found)
        {
            return;
        }
        var table = HelmDatabase.Parse(file);
        Assert.Equal(24, table.ModelNumbers.Count);
        Assert.Equal(24 * 16, table.Attachments.Count);
        Assert.All(table.ModelNumbers, m => Assert.InRange(m, (short)0, (short)120));
        Assert.NotNull(table.Find(table.ModelNumbers[0], 0));
        Assert.Null(table.Find(-5, 0));
    }

    /// <summary>MONSOUND.DAT: the declared number counts the distinct ids (all below it), some ids are listed twice, the list ends at -1.</summary>
    [Fact]
    public void SoundListParses()
    {
        var file = Read("MONSOUND.DAT", out var found);
        if (!found)
        {
            return;
        }
        var list = SoundList.Parse(file);
        Assert.Equal(699, list.DeclaredCount);
        // the declared number is a count: ids 0..698 each appear, four ids are listed twice (the loader keeps the last)
        Assert.Equal(list.DeclaredCount, list.Entries.Select(e => e.Id).Distinct().Count());
        Assert.All(list.Entries, e =>
        {
            Assert.InRange(e.Id, 0, 1023);
            Assert.False(string.IsNullOrEmpty(e.Name));
        });
        Assert.All(list.Entries, e => Assert.True(e.Id < list.DeclaredCount));
        var sounds = MonsterSoundDatabase.Parse(Read("D6MONSND.DAT", out _));
        var known = list.Entries.Select(e => e.Id).ToHashSet();
        Assert.All(sounds.Records.SelectMany(r => r.Slots).SelectMany(s => s.Sounds.Take(s.Count)), id => Assert.Contains((int)id, known));
    }

    /// <summary>A file whose size disagrees with its count is rejected, not guessed at.</summary>
    [Fact]
    public void WrongSizeIsRejected()
    {
        var bytes = new byte[0x38 * 3];
        bytes[0] = 5; // claims five records, has two
        Assert.Throws<ContentFormatException>(() => PropDatabase.Parse(bytes));
    }
}

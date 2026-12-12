using System.Buffers.Binary;
using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The program's own game record in the save's gap, after the rules record (<see cref="ExtrasRecord"/>, <see cref="SaveGap"/>): format 4's sections (the
/// level-up's waiting picks, the training rounds, the sockets' marks, the mods, the pouches' contents) read back as written; nothing kept writes nothing; formats 1
/// to 3 of release 1.0 still read; a section of a later version is skipped; a damaged or unknown record reads as nothing with its problem, and the game then plays
/// Classic without mods and the player is told; the rules record before it reads as before, with or without it.
/// </summary>
// new: tests the extras record
public sealed class ExtrasRecordTests
{
    private static GameExtras Kept()
    {
        var extras = new GameExtras();
        extras.KeepPicks(2, 3);
        extras.KeepPicks(14, 1);
        extras.SocketMarks[850] = 0x10;
        extras.TrainingRounds[4].AddRange([0u, 0x3u]);
        return extras;
    }

    // an item record of a kind (a pouch is kind 95)
    private static InventoryItem Item(short kind, int charges)
    {
        var item = new InventoryItem { Id = kind, Charges = charges, Condition = 7, Heft = 2 };
        "Ruby Gem"u8.CopyTo(item.Name);
        return item;
    }

    [Fact]
    public void NothingKeptWritesNothing()
    {
        Assert.Empty(ExtrasRecord.Write(null));
        Assert.Empty(ExtrasRecord.Write(new GameExtras()));
        Assert.Empty(ExtrasRecord.Write(null, []));
        Assert.True(ExtrasRecord.Read([]).IsEmpty);
        Assert.Null(ExtrasRecord.Parse([]).Problem);
    }

    [Fact]
    public void ARecordReadsBackAsWritten()
    {
        var bytes = ExtrasRecord.Write(Kept());
        Assert.Equal(ExtrasRecord.Format, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8)));
        var read = ExtrasRecord.Read(bytes);
        Assert.Equal(3, read.WaitingPicks[2]);
        Assert.Equal(1, read.WaitingPicks[14]);
        Assert.Equal(0x10, read.SocketMarks[850]);
        Assert.Single(read.SocketMarks);
        Assert.Equal([0u, 0x3u], read.TrainingRounds[4]);
        Assert.Empty(read.TrainingRounds[3]);
        Assert.True(read.Pouches.IsEmpty);
    }

    [Fact]
    public void RoundsAloneAreKept()
    {
        var extras = new GameExtras();
        extras.TrainingRounds[0].Add(0);
        Assert.False(extras.IsEmpty);
        Assert.Equal([0u], ExtrasRecord.Read(ExtrasRecord.Write(extras)).TrainingRounds[0]);
    }

    /// <summary>A pouch's key is in its own item record; the record keeps its contents whole, cell and all 86 bytes, and the next key.</summary>
    [Fact]
    public void ThePouchesContentsReadBackByTheKeyTheirItemRecordsHold()
    {
        var extras = Kept();
        var pouch = Item(95, 1);
        var other = Item(95, 1);
        Assert.Equal(PouchContents.None, pouch.PouchKey);
        extras.Pouches.Open(pouch).Add(new PouchItem(3, Item(160, 1)));
        extras.Pouches.Open(pouch).Add(new PouchItem(15, Item(301, 4)));
        extras.Pouches.Open(other).Add(new PouchItem(0, Item(160, 2)));
        Assert.Equal((1u, 2u, 3u), (pouch.PouchKey, other.PouchKey, extras.Pouches.NextKey));

        // the key travels in the item record: a copy of the pouch (given, stolen, dropped) finds the same contents
        var moved = new InventoryItem();
        moved.CopyFrom(pouch);
        var read = ExtrasRecord.Read(ExtrasRecord.Write(extras, [new ModMark("ludmeister", "1.1")]));
        Assert.Equal(3u, read.Pouches.NextKey);
        var inside = read.Pouches.Of(moved);
        Assert.Equal([3, 15], inside.Select(i => (int)i.Cell));
        Assert.Equal((short)301, inside[1].Item.Id);
        Assert.Equal(4, inside[1].Item.Charges);
        Assert.True(inside[0].Item.SameMake(Item(160, 1)));
        Assert.Equal(7, inside[0].Item.Condition);
        Assert.Single(read.Pouches.Of(other));
        Assert.Empty(read.Pouches.Of(Item(95, 1)));
        Assert.Equal(3, read.WaitingPicks[2]);
    }

    /// <summary>A pouch emptied gives its key up, and a key is never given twice.</summary>
    [Fact]
    public void AnEmptiedPouchGivesItsKeyUpAndKeysAreNeverReused()
    {
        var pouches = new PouchContents();
        var first = Item(95, 1);
        pouches.Open(first).Add(new PouchItem(0, Item(160, 1)));
        pouches.Open(first).Clear();
        pouches.Settle(first);
        Assert.Equal(PouchContents.None, first.PouchKey);
        Assert.Empty(pouches.ByKey);
        var second = Item(95, 1);
        pouches.Open(second).Add(new PouchItem(0, Item(160, 1)));
        Assert.Equal(2u, second.PouchKey);
        // the next key alone is kept: a key given and given up is never given again after a load
        var extras = new GameExtras();
        extras.Pouches.Open(Item(95, 1)).Clear();
        extras.Pouches.ByKey.Clear();
        Assert.Equal(2u, ExtrasRecord.Read(ExtrasRecord.Write(extras)).Pouches.NextKey);
    }

    [Fact]
    public void FormatOneIsStillRead()
    {
        var read = ExtrasRecord.Parse(OldRecord(1, Picks(2, 3), new List<uint>[GameExtras.RosterSlots], [(850, 0x10)], []));
        Assert.Null(read.Problem);
        Assert.Equal(3, read.Extras.WaitingPicks[2]);
        Assert.Equal(0x10, read.Extras.SocketMarks[850]);
        Assert.True(read.Extras.TrainingRounds.All(r => r.Count == 0));
    }

    [Fact]
    public void FormatTwoIsStillReadAndNamesNoMod()
    {
        var rounds = new List<uint>[GameExtras.RosterSlots];
        rounds[1] = [5u];
        var read = ExtrasRecord.Parse(OldRecord(2, Picks(0, 4), rounds, [], []));
        Assert.Null(read.Problem);
        Assert.Equal(4, read.Extras.WaitingPicks[0]);
        Assert.Equal([5u], read.Extras.TrainingRounds[1]);
        Assert.Empty(read.Mods);
    }

    /// <summary>A 1.0 save's record with Ludmeister's mod (format 3) reads its mark, and a re-save in format 4 keeps it.</summary>
    [Fact]
    public void FormatThreeIsStillReadAndItsModMarkIsKept()
    {
        var old = OldRecord(3, Picks(3, 2), new List<uint>[GameExtras.RosterSlots], [(850, 0x10)], [new ModMark("ludmeister", "1.1")]);
        var read = ExtrasRecord.Parse(old);
        Assert.Null(read.Problem);
        Assert.Equal((2, 0x10), (read.Extras.WaitingPicks[3], read.Extras.SocketMarks[850]));
        var mark = Assert.Single(read.Mods);
        Assert.Equal(new ModMark("ludmeister", "1.1"), mark);
        var again = ExtrasRecord.Parse(ExtrasRecord.Write(read.Extras, read.Mods));
        Assert.Equal(read.Mods, again.Mods);
        Assert.Equal(2, again.Extras.WaitingPicks[3]);
    }

    /// <summary>A section a later version adds is skipped: the rest reads.</summary>
    [Fact]
    public void ASectionOfALaterVersionIsSkipped()
    {
        var bytes = ExtrasRecord.Write(Kept());
        var read = ExtrasRecord.Parse(WithSection(bytes, 900, [1, 2, 3]));
        Assert.Null(read.Problem);
        Assert.Equal(3, read.Extras.WaitingPicks[2]);
        // but a section out of order (or twice) makes the record unreadable
        Assert.NotNull(ExtrasRecord.Parse(WithSection(bytes, 1, [0])).Problem);
    }

    [Fact]
    public void ADamagedRecordReadsAsNothingWithItsProblem()
    {
        var bytes = ExtrasRecord.Write(Kept(), [new ModMark("ludmeister", "1.1")]);
        bytes[20] ^= 0xFF;
        var read = ExtrasRecord.Parse(bytes);
        Assert.True(read.Extras.IsEmpty);
        Assert.Empty(read.Mods);
        Assert.Equal("notice.record.check", read.Problem?.ToString());
        Assert.NotNull(ExtrasRecord.Parse(bytes.AsSpan(0, 10)).Problem);
        var future = ExtrasRecord.Write(Kept());
        BinaryPrimitives.WriteUInt16LittleEndian(future.AsSpan(8), 5);
        Assert.Equal("notice.record.formats(5, 4)", ExtrasRecord.Parse(future).Problem?.ToString());
    }

    /// <summary>A damaged or unknown game record plays Classic without mods, whatever the rules record says, and the player is told.</summary>
    [Fact]
    public void ADamagedRecordPlaysClassicAndThePlayerIsTold()
    {
        var extras = ExtrasRecord.Write(Kept(), [new ModMark("ludmeister", "1.1")]);
        var (sound, soundMods) = SavedMods.OfGap(SaveGap.Join(RulesRecord.Write(RulePreset.Fixed), extras));
        Assert.Equal((RulePreset.Fixed, (TextReason?)null), (sound.Rules.Preset, sound.Notice));
        Assert.Single(soundMods);

        extras[^2] ^= 0x01;
        var (rules, mods) = SavedMods.OfGap(SaveGap.Join(RulesRecord.Write(RulePreset.Fixed), extras));
        Assert.Same(GameRules.Classic, rules.Rules);
        Assert.Empty(mods);
        Assert.Equal("notice.gameRecordUnread(notice.record.check)", rules.Notice?.ToString());
        // a damaged marker after the rules record is found too
        var marker = ExtrasRecord.Write(Kept());
        marker[0] = (byte)'X';
        Assert.Same(GameRules.Classic, SavedMods.OfGap(SaveGap.Join(RulesRecord.Write(RulePreset.Fixed), marker)).Rules.Rules);
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void TheGapHoldsTheRulesThenTheExtras(RulePreset preset)
    {
        var rules = RulesRecord.Write(preset);
        var gap = SaveGap.Join(rules, ExtrasRecord.Write(Kept()));
        Assert.Equal(rules, SaveGap.Rules(gap).ToArray());
        Assert.Equal(GameRules.Of(preset), RulesRecord.Read(SaveGap.Rules(gap)).Rules);
        Assert.Equal(3, ExtrasRecord.Read(SaveGap.Extras(gap)).WaitingPicks[2]);
        // a gap with the rules alone has no extras
        Assert.True(ExtrasRecord.Read(SaveGap.Extras(rules)).IsEmpty);
        Assert.Null(SavedMods.OfGap(rules).Rules.Notice);
    }

    // the picks of a roster: one slot's count set
    private static byte[] Picks(int slot, byte picks)
    {
        var bytes = new byte[GameExtras.RosterSlots];
        bytes[slot] = picks;
        return bytes;
    }

    /// <summary>A record of release 1.0's formats 1 to 3, as its writer made it: the picks, the rounds (format 2 on), the marks, the mods (format 3).</summary>
    internal static byte[] OldRecord(int format, byte[] picks, List<uint>?[] rounds, (short Kind, byte Flags)[] marks, ModMark[] mods)
    {
        var body = new List<byte>(picks);
        for (var slot = 0; slot < GameExtras.RosterSlots && format >= 2; slot++)
        {
            var kept = rounds[slot] ?? [];
            body.Add((byte)kept.Count);
            kept.ForEach(r => body.AddRange(BitConverter.GetBytes(r)));
        }
        body.Add((byte)marks.Length);
        foreach (var (kind, flags) in marks)
        {
            body.AddRange(BitConverter.GetBytes(kind));
            body.Add(flags);
        }
        if (format >= 3)
        {
            body.Add((byte)mods.Length);
            body.AddRange(mods.SelectMany(m => m.Bytes()));
        }
        var bytes = new byte[12 + body.Count + 4];
        "WWEXTRA\0"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), (ushort)format);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), (ushort)(body.Count + 4));
        body.CopyTo(bytes, 12);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bytes.Length - 4), RulesRecord.Crc32(bytes.AsSpan(0, bytes.Length - 4)));
        return bytes;
    }

    // a format-4 record with one more section at its end (its length and check made again)
    private static byte[] WithSection(byte[] record, ushort tag, byte[] section)
    {
        var body = record[..^4].ToList();
        body.AddRange(BitConverter.GetBytes(tag));
        body.AddRange(BitConverter.GetBytes(section.Length));
        body.AddRange(section);
        var bytes = new byte[body.Count + 4];
        body.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(10), (uint)(bytes.Length - 14));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bytes.Length - 4), RulesRecord.Crc32(bytes.AsSpan(0, bytes.Length - 4)));
        return bytes;
    }
}

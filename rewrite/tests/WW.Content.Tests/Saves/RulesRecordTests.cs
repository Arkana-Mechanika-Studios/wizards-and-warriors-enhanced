using System.Buffers.Binary;
using System.Text;
using WW.Content.Saves;
using WW.Core.RuleSets;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The save's rules record (<see cref="RulesRecord"/>) in the gap between the picture and the adventure's archive (<see cref="SaveFile.Gap"/>): it reads back
/// as written (the preset only); a missing record is Classic quietly, a damaged or unknown one Classic with the problem. A save
/// with the record holds, in every block the original's two readers read (<c>RestoreCurrentGame_</c> by the header's offsets, <c>SegWrite_ReadSaveGameIHDI_</c>
/// the summary and exactly the picture), the same bytes as the save without it; the fixtures (the original's saves and the product's) have no gap, so they read
/// as before.
/// </summary>
// new: tests the rules record of release 1.0
public sealed class RulesRecordTests
{
    private const int HeaderWords = 21, SummaryWord = 3, StateWord = 4, AdventureWord = 5, AdventureLengthWord = 6, ArchiveWord = 7, ArchiveLengthWord = 8;
    private const int PresentWord = 9, OffsetWord = 15, SummaryFixedBytes = 0x50 + 0x40 + 4, MemberTextBytes = 32;

    private static readonly string[] Fixtures = ["save100-game00.sav", "lastparty-game00.sav", "solobegin-game02.sav", "treeend-game03.sav", "product-tour-game00.sav"];

    [Fact]
    public void PlainClassicWritesNoRecordAndAnEmptyGapReadsClassicQuietly()
    {
        Assert.Empty(RulesRecord.Write(RulePreset.Classic));
        Assert.Same(SavedRules.None, RulesRecord.Read([]));
        Assert.Null(SavedRules.None.Notice);
    }

    [Fact]
    public void ARecordReadsBackAsWritten()
    {
        var read = RulesRecord.Read(RulesRecord.Write(RulePreset.Fixed));
        Assert.Null(read.Problem);
        Assert.Equal(GameRules.Fixed, read.Rules);               // the preset's switches, as this version has them
        Assert.Null(read.Notice);
    }

    [Fact]
    public void ARecordStartsWithItsMarkerFormatAndLength()
    {
        var record = RulesRecord.Write(RulePreset.Fixed);
        Assert.Equal("WWRULES\0"u8.ToArray(), record[..8]);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(8)));
        Assert.Equal(5, BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(10)));
        Assert.Equal(1, record[12]);                             // Fixed
        Assert.Equal(17, record.Length);                         // 13 bytes and the check
    }

    [Fact]
    public void ADamagedRecordPlaysClassicAndSaysWhy()
    {
        var record = RulesRecord.Write(RulePreset.Fixed);
        for (var at = 0; at < record.Length; at++)
        {
            var damaged = (byte[])record.Clone();
            damaged[at] ^= 0x41;
            var read = RulesRecord.Read(damaged);
            Assert.True(read.Problem is not null, $"a damaged byte at {at} was read");
            Assert.Same(GameRules.Classic, read.Rules);
            Assert.Equal("notice.rulesUnread", read.Notice?.Key);
        }
        Assert.NotNull(RulesRecord.Read(record[..^1]).Problem);                  // cut short
        Assert.NotNull(RulesRecord.Read([1, 2, 3]).Problem);                        // not a record
    }

    [Fact]
    public void AnUnknownFormatOrPresetPlaysClassicAndSaysWhy()
    {
        var format = Sealed(RulesRecord.Write(RulePreset.Fixed), r => r[8] = 3);
        Assert.Equal("notice.record.format(3, 2)", RulesRecord.Read(format).Problem?.ToString());
        var preset = Sealed(RulesRecord.Write(RulePreset.Fixed), r => r[12] = 7);
        Assert.Equal("notice.record.preset(7)", RulesRecord.Read(preset).Problem?.ToString());
        Assert.Same(GameRules.Classic, RulesRecord.Read(preset).Rules);
    }

    [Fact]
    public void TheUnreleasedFormatOneWithSwitchesIsRefused()
    {
        // format 1 listed the switches set otherwise than the preset; it was never released, and a record of it plays Classic like any unknown format
        var read = RulesRecord.Read(Record(1, [("1.1.18c", 0)]));
        Assert.Equal("notice.record.format(1, 2)", read.Problem?.ToString());
        Assert.Same(GameRules.Classic, read.Rules);
    }

    [Fact]
    public void ASaveMadeFromBlocksKeepsItsGapAndFindsIt()
    {
        var save = Synthetic();
        save.Gap = RulesRecord.Write(RulePreset.Fixed);
        var bytes = save.Bytes();
        var again = SaveFile.Parse(bytes);
        Assert.Equal(save.Gap, again.Gap);
        Assert.Equal(save.Picture, again.Picture);
        Assert.Equal(bytes, again.Bytes());
        Assert.Equal(RulePreset.Fixed, RulesRecord.OfSave(bytes).Rules.Preset);
        Assert.Same(SavedRules.None, RulesRecord.OfSave(Synthetic().Bytes()));
        Assert.Same(SavedRules.None, RulesRecord.OfSave([1, 2, 3]));
    }

    [Fact]
    public void TheOriginalsAndTheProductsSavesHaveNoGapAndReadClassic()
    {
        var saves = Saves().ToList();
        if (saves.Count == 0)
        {
            GameFiles.ReportNotRun(nameof(TheOriginalsAndTheProductsSavesHaveNoGapAndReadClassic), "the fixture saves");
            return;
        }
        foreach (var (name, bytes) in saves)
        {
            var file = SaveFile.Parse(bytes);
            // the picture is what the reader took before the gap existed (everything up to the adventure's archive): the same bytes
            Assert.True(file.Gap.Length == 0, $"{name}: a gap of {file.Gap.Length} bytes");
            Assert.Equal(SaveFile.PictureBytes, file.Picture.Length);
            Assert.Same(SavedRules.None, RulesRecord.OfSave(bytes));
            var game = SaveGameReader.Parse(bytes);
            Assert.Same(GameRules.Classic, game.GameRules);
            Assert.Empty(game.RulesNotices);
        }
    }

    [Fact]
    public void ASaveWithTheRecordHasTheSameBytesInEveryBlockTheOriginalReads()
    {
        var saves = Saves().ToList();
        if (saves.Count == 0)
        {
            GameFiles.ReportNotRun(nameof(ASaveWithTheRecordHasTheSameBytesInEveryBlockTheOriginalReads), "the fixture saves");
            saves = [("synthetic", Synthetic().Bytes())];
        }
        foreach (var (name, bytes) in saves)
        {
            var file = SaveFile.Parse(bytes);
            file.Gap = RulesRecord.Write(RulePreset.Fixed);
            var recorded = file.Bytes();
            Assert.Equal(bytes.Length + file.Gap.Length, recorded.Length);
            Assert.Equal(OriginalReads(bytes), OriginalReads(recorded));
            // the slot list's reader and the game's reader see the same save, the rules apart
            Assert.Equal(SaveSlotReader.Read(bytes)!.Description, SaveSlotReader.Read(recorded)!.Description);
            Assert.Equal(SaveSlotReader.Read(bytes)!.Picture, SaveSlotReader.Read(recorded)!.Picture);
            if (name != "synthetic")
            {
                var (before, after) = (SaveGameReader.Parse(bytes), SaveGameReader.Parse(recorded));
                Assert.Equal((before.Spoke, before.WorldClockSeconds, before.Members.Count), (after.Spoke, after.WorldClockSeconds, after.Members.Count));
                Assert.Equal(before.WorldStates, after.WorldStates);
                Assert.Equal(GameRules.Fixed, after.GameRules);
            }
            // the original's own save over the slot writes the blocks back to back: the record is gone and the game reads Classic
            var resaved = SaveFile.Parse(recorded);
            resaved.Gap = [];
            Assert.Equal(bytes, resaved.Bytes());
        }
    }

    [Fact]
    public void AGameSavedWithItsRulesWritesTheRecordAndClassicWritesNone()
    {
        if (Saves().FirstOrDefault() is not { Bytes: { } bytes })
        {
            GameFiles.ReportNotRun(nameof(AGameSavedWithItsRulesWritesTheRecordAndClassicWritesNone), "the fixture saves");
            return;
        }
        var game = SaveGameReader.Parse(bytes);
        Assert.Equal(RulesRecord.Write(RulePreset.Fixed), SaveGameWriter.Lay(SaveFile.Parse(bytes), game with { GameRules = GameRules.Fixed }).Gap);
        Assert.Empty(SaveGameWriter.Lay(SaveFile.Parse(bytes), game).Gap);
    }

    // what the original's readers read of a save, by the header's offsets: the header's words that are not offsets, the summary and exactly the picture
    // (SegWrite_ReadSaveGameIHDI_), the two archives, the state block and each member block (RestoreCurrentGame_, which reads the last member's block to its end)
    private static List<string> OriginalReads(byte[] file)
    {
        var h = Enumerable.Range(0, HeaderWords).Select(i => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(i * 4))).ToArray();
        var reads = new List<string> { $"words {h[0]} {h[1]} {h[2]} {h[AdventureLengthWord]} {h[ArchiveLengthWord]} " + string.Join(' ', h[PresentWord..OffsetWord]) };
        string Block(int at, int length) => Convert.ToHexString(file, at, length);
        var count = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(h[SummaryWord] + SummaryFixedBytes - 4));
        reads.Add("summary " + Block(h[SummaryWord], SummaryFixedBytes + (count * MemberTextBytes) + SaveFile.PictureBytes));
        reads.Add("adventure " + Block(h[AdventureWord], h[AdventureLengthWord]));
        reads.Add("archive " + Block(h[ArchiveWord], h[ArchiveLengthWord]));
        var starts = Enumerable.Range(0, 6).Where(m => h[PresentWord + m] != 0).Select(m => h[OffsetWord + m]).ToList();
        reads.Add("state " + Block(h[StateWord], (starts.Count > 0 ? starts[0] : file.Length) - h[StateWord]));
        for (var i = 0; i < starts.Count; i++)
        {
            reads.Add("member " + Block(starts[i], (i + 1 < starts.Count ? starts[i + 1] : file.Length) - starts[i]));
        }
        return reads;
    }

    // a small save made from blocks: two members' texts, a picture, both archives, a state block and two member blocks
    private static SaveFile Synthetic()
    {
        var save = new SaveFile { AdventureArchive = [1, 2, 3], Archive = [4, 5], State = [6, 7, 8, 9] };
        save.MemberTexts.Add((new byte[16], new byte[16]));
        save.MemberTexts.Add((Enumerable.Repeat((byte)'A', 16).ToArray(), new byte[16]));
        save.Picture[100] = 0x55;
        save.MemberBlocks[0] = [10, 11];
        save.MemberBlocks[3] = [12];
        return save;
    }

    // a record of the unreleased format 1 made by hand (preset, switch entries), its check written
    private static byte[] Record(byte preset, (string Id, byte On)[] entries)
    {
        var body = new List<byte>("WWRULES\0"u8.ToArray()) { 1, 0, 0, 0, preset, (byte)entries.Length };
        foreach (var (id, on) in entries)
        {
            body.Add((byte)id.Length);
            body.AddRange(Encoding.ASCII.GetBytes(id));
            body.Add(on);
        }
        var bytes = body.Concat(new byte[4]).ToArray();
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), (ushort)(bytes.Length - 12));
        return Sealed(bytes, _ => { });
    }

    // a record changed, then its check written again (so only the change is wrong)
    private static byte[] Sealed(byte[] record, Action<byte[]> change)
    {
        change(record);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(record.Length - 4), Crc32(record.AsSpan(0, record.Length - 4)));
        return record;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }

    private static IEnumerable<(string Name, byte[] Bytes)> Saves()
    {
        if (GameFiles.Directory is not { } game)
        {
            yield break;
        }
        foreach (var name in Fixtures)
        {
            var path = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", name));
            if (File.Exists(path))
            {
                yield return (name, File.ReadAllBytes(path));
            }
        }
    }
}

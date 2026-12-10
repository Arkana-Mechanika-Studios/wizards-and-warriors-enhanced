using WW.Content.Saves;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The program's own game record in the save's gap, after the rules record (<see cref="ExtrasRecord"/>, <see cref="SaveGap"/>): the level-up's waiting picks
/// (G23) and the sockets' kept marks (X6) read back as written; nothing kept writes nothing; a damaged record reads as nothing; the rules record before it
/// reads as before, with or without it.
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

    [Fact]
    public void NothingKeptWritesNothing()
    {
        Assert.Empty(ExtrasRecord.Write(null));
        Assert.Empty(ExtrasRecord.Write(new GameExtras()));
        Assert.True(ExtrasRecord.Read([]).IsEmpty);
    }

    [Fact]
    public void ARecordReadsBackAsWritten()
    {
        var read = ExtrasRecord.Read(ExtrasRecord.Write(Kept()));
        Assert.Equal(3, read.WaitingPicks[2]);
        Assert.Equal(1, read.WaitingPicks[14]);
        Assert.Equal(0x10, read.SocketMarks[850]);
        Assert.Single(read.SocketMarks);
        Assert.Equal([0u, 0x3u], read.TrainingRounds[4]);
        Assert.Empty(read.TrainingRounds[3]);
    }

    [Fact]
    public void FormatOneIsStillRead()
    {
        // format 1: the marker, the format, the length, the picks, no rounds, one socket mark, the check
        var bytes = new byte[12 + 15 + 1 + 3 + 4];
        "WWEXTRA\0"u8.CopyTo(bytes);
        bytes[8] = 1;
        bytes[10] = (byte)(bytes.Length - 12);
        bytes[12 + 2] = 3;
        bytes[27] = 1;
        bytes[28] = 0x52;
        bytes[29] = 0x03;
        bytes[30] = 0x10;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(31), RulesRecord.Crc32(bytes.AsSpan(0, 31)));
        var read = ExtrasRecord.Read(bytes);
        Assert.Equal(3, read.WaitingPicks[2]);
        Assert.Equal(0x10, read.SocketMarks[850]);
        Assert.True(read.TrainingRounds.All(r => r.Count == 0));
    }

    [Fact]
    public void RoundsAloneAreKept()
    {
        var extras = new GameExtras();
        extras.TrainingRounds[0].Add(0);
        Assert.False(extras.IsEmpty);
        Assert.Equal([0u], ExtrasRecord.Read(ExtrasRecord.Write(extras)).TrainingRounds[0]);
    }

    [Fact]
    public void ADamagedRecordReadsAsNothing()
    {
        var bytes = ExtrasRecord.Write(Kept());
        bytes[^1] ^= 0xFF;
        Assert.True(ExtrasRecord.Read(bytes).IsEmpty);
        Assert.True(ExtrasRecord.Read(bytes.AsSpan(0, 10)).IsEmpty);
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
    }
}

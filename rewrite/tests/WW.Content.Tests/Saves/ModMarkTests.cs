using System.Buffers.Binary;
using WW.Content.Saves;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The mod a game plays, kept in the extras record (format 3) by the mod's id and version (<see cref="ModMark"/>), and settled against the game folder's mod at a
/// load (<see cref="SavedMods"/>): a save with a record keeps its mod or its lack of one, and a disagreement is told; a save with no record plays the folder's.
/// The save round trip uses the fixture saves (NOT RUN without the game folder).
/// </summary>
// new: tests ExtrasRecord's mods, ModMark, SavedMods and the save's round trip with a mod
public sealed class ModMarkTests
{
    private const int CheckBytes = 4;

    private static readonly GameRules ClassicMod = GameRules.Classic.WithMod(GameMods.Ludmeister), FixedMod = GameRules.Fixed.WithMod(GameMods.Ludmeister);

    [Fact]
    public void AModAloneWritesARecordThatNamesItByIdAndVersion()
    {
        var bytes = ExtrasRecord.Write(null, GameMods.Ludmeister);
        Assert.NotEmpty(bytes);
        Assert.Equal(ExtrasRecord.Format, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8)));
        var mark = Assert.Single(ExtrasRecord.Mods(bytes));
        Assert.Equal(new ModMark("ludmeister", "1.1"), mark);
        Assert.Same(GameMods.Ludmeister, mark.Known);
        Assert.Equal("Ludmeister mod v1.1", mark.ToString());
        Assert.True(ExtrasRecord.Read(bytes).IsEmpty);
        Assert.Empty(ExtrasRecord.Write(null, null));
    }

    [Fact]
    public void TheExtrasAndTheModReadBackTogether()
    {
        var extras = new GameExtras();
        extras.KeepPicks(3, 2);
        extras.SocketMarks[850] = 0x10;
        extras.TrainingRounds[1].Add(5);
        var bytes = ExtrasRecord.Write(extras, GameMods.Ludmeister);
        var read = ExtrasRecord.Read(bytes);
        Assert.Equal((2, 0x10, 5u), (read.WaitingPicks[3], read.SocketMarks[850], read.TrainingRounds[1].Single()));
        Assert.Same(GameMods.Ludmeister, ExtrasRecord.Mods(bytes).Single().Known);
        Assert.Empty(ExtrasRecord.Mods(ExtrasRecord.Write(extras)));
    }

    [Fact]
    public void FormatTwoIsStillReadAndNamesNoMod()
    {
        // format 3 with no mod ends with a zero count before the check: without it, as format 2, the same extras
        var extras = new GameExtras();
        extras.KeepPicks(0, 4);
        var three = ExtrasRecord.Write(extras);
        var two = three[..^(CheckBytes + 1)];
        BinaryPrimitives.WriteUInt16LittleEndian(two.AsSpan(8), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(two.AsSpan(10), (ushort)(two.Length + CheckBytes - 12));
        two = [.. two, 0, 0, 0, 0];
        BinaryPrimitives.WriteUInt32LittleEndian(two.AsSpan(two.Length - CheckBytes), RulesRecord.Crc32(two.AsSpan(0, two.Length - CheckBytes)));
        Assert.Equal(4, ExtrasRecord.Read(two).WaitingPicks[0]);
        Assert.Empty(ExtrasRecord.Mods(two));
    }

    [Fact]
    public void ADamagedRecordNamesNoMod()
    {
        var bytes = ExtrasRecord.Write(null, GameMods.Ludmeister);
        bytes[^1] ^= 0xFF;
        Assert.Empty(ExtrasRecord.Mods(bytes));
    }

    [Fact]
    public void AnUnknownModIsKeptByItsMarkAndPlaysNoMod()
    {
        var unknown = new GameMod("other", "2.0", "Other", []);
        var bytes = ExtrasRecord.Write(null, unknown);
        var mark = Assert.Single(ExtrasRecord.Mods(bytes));
        Assert.Null(mark.Known);
        Assert.Equal("other 2.0", mark.ToString());
        Assert.Null(SavedMods.Rules(GameRules.Fixed, [mark]).Mod);
        var settled = SavedMods.Settle(Save(GameRules.Fixed, [mark]), GameMods.Ludmeister);
        Assert.Contains("a mod this version does not know (other 2.0): it plays without it", settled.RulesNotice);
    }

    [Fact]
    public void ASaveWithNoRecordPlaysTheFoldersMod()
    {
        var plain = new SaveGame("", "", 0, [], [], 0, 0, [], false, 0, []);
        var settled = SavedMods.Settle(plain, GameMods.Ludmeister);
        Assert.Same(GameMods.Ludmeister, settled.GameRules.Mod);
        Assert.Null(settled.RulesNotice);
        Assert.Null(SavedMods.Settle(plain, null).GameRules.Mod);
    }

    [Fact]
    public void ASaveKeepsItsModAndADisagreeingFolderIsTold()
    {
        // the mod's game in the mod's folder: as it is
        var modGame = Save(FixedMod, [ModMark.Of(GameMods.Ludmeister)]);
        Assert.Equal((FixedMod.ToString(), (string?)null), (SavedMods.Settle(modGame, GameMods.Ludmeister).GameRules.ToString(), SavedMods.Settle(modGame, GameMods.Ludmeister).RulesNotice));
        // the mod's game in a plain folder: the mod's rules kept, the player told
        var away = SavedMods.Settle(modGame, null);
        Assert.Same(GameMods.Ludmeister, away.GameRules.Mod);
        Assert.StartsWith("This game was started with Ludmeister mod v1.1, but the game folder's deep6.exe is not the mod's", away.RulesNotice);
        // a plain game in the mod's folder: no mod, the player told
        var plainGame = Save(GameRules.Fixed, []);
        var there = SavedMods.Settle(plainGame, GameMods.Ludmeister);
        Assert.Null(there.GameRules.Mod);
        Assert.StartsWith("This game was started without Ludmeister mod v1.1, which the game folder holds", there.RulesNotice);
        Assert.Null(SavedMods.Settle(plainGame, null).RulesNotice);
    }

    [Fact]
    public void AGameWithTheModIsSavedWithItsMarkAndLoadsWithIt()
    {
        var path = GameFiles.Directory is { } game ? Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")) : null;
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(AGameWithTheModIsSavedWithItsMarkAndLoadsWithIt), "the fixture save100-game00");
            return;
        }
        var bytes = File.ReadAllBytes(path);
        var loaded = SaveGameReader.Parse(bytes);
        Assert.False(loaded.KeepsOwnRecord);
        foreach (var rules in new[] { ClassicMod, FixedMod })
        {
            var saved = SaveGameWriter.Write(bytes, loaded with { GameRules = rules });
            var again = SaveGameReader.Parse(saved);
            Assert.True(again.KeepsOwnRecord);
            Assert.Equal(rules.ToString(), again.GameRules.ToString());
            Assert.Equal(rules.ToString(), SavedMods.RulesOf(saved).ToString());
            Assert.True(again.GameRules.IsOn(RuleSwitches.ModSkillPicksByIntelligence));
            // in a folder without the mod it still plays the mod, and says so
            Assert.Same(GameMods.Ludmeister, SavedMods.Settle(again, null).GameRules.Mod);
            Assert.NotNull(SavedMods.Settle(again, null).RulesNotice);
            // the original reads none of it: the blocks it reads are those of a save without the mod
            Assert.Equal(SaveFile.Parse(SaveGameWriter.Write(bytes, loaded with { GameRules = GameRules.Of(rules.Preset) })).State, SaveFile.Parse(saved).State);
        }
        // a Classic game without the mod still writes no record at all
        Assert.Empty(SaveFile.Parse(SaveGameWriter.Write(bytes, loaded)).Gap);
    }

    // a save as the reader gives it: a record of the program's own, these rules, these marks
    private static SaveGame Save(GameRules rules, IReadOnlyList<ModMark> marks) =>
        new("", "", 0, [], [], 0, 0, [], false, 0, []) { GameRules = rules, KeepsOwnRecord = true, ModMarks = marks };
}

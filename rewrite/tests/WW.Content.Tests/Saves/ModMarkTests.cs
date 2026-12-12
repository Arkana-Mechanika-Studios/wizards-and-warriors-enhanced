using System.Buffers.Binary;
using WW.Content.Saves;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The mods a game plays, kept in the extras record (format 3 on) by each mod's id and version (<see cref="ModMark"/>): written for the mods the game plays
/// and kept for the ones it named but does not play (<see cref="SavedMods.MarksOf"/>); the load finds them among the installed mods (the runner's
/// ModsAtLoad). The save round trip uses the fixture saves (NOT RUN without the game folder).
/// </summary>
// new: tests ExtrasRecord's mods, ModMark, SavedMods and the save's round trip with a mod
public sealed class ModMarkTests
{
    private static readonly GameMod Ludmeister = new("ludmeister", "1.1", "Ludmeister mod v1.1", ModRules.None);
    private static readonly GameRules ClassicMod = GameRules.Classic.WithMods([Ludmeister]), FixedMod = GameRules.Fixed.WithMods([Ludmeister]);

    [Fact]
    public void AModAloneWritesARecordThatNamesItByIdAndVersion()
    {
        var bytes = ExtrasRecord.Write(null, [ModMark.Of(Ludmeister)]);
        Assert.NotEmpty(bytes);
        Assert.Equal(ExtrasRecord.Format, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8)));
        var mark = Assert.Single(ExtrasRecord.Mods(bytes));
        Assert.Equal(new ModMark("ludmeister", "1.1"), mark);
        Assert.Equal("ludmeister 1.1", mark.ToString());
        Assert.True(ExtrasRecord.Read(bytes).IsEmpty);
        Assert.Empty(ExtrasRecord.Write(null, null));
    }

    [Fact]
    public void TheExtrasAndTheModsReadBackTogether()
    {
        var extras = new GameExtras();
        extras.KeepPicks(3, 2);
        extras.SocketMarks[850] = 0x10;
        extras.TrainingRounds[1].Add(5);
        var bytes = ExtrasRecord.Write(extras, [ModMark.Of(Ludmeister), new ModMark("other", "2.0")]);
        var read = ExtrasRecord.Read(bytes);
        Assert.Equal((2, 0x10, 5u), (read.WaitingPicks[3], read.SocketMarks[850], read.TrainingRounds[1].Single()));
        Assert.Equal([new ModMark("ludmeister", "1.1"), new ModMark("other", "2.0")], ExtrasRecord.Mods(bytes));
        Assert.Empty(ExtrasRecord.Mods(ExtrasRecord.Write(extras)));
    }

    /// <summary>A mod the game named but did not play is kept waiting (section 7), so it joins the game where it is installed; a played one is not waiting.</summary>
    [Fact]
    public void AWaitingModReadsBackWaiting()
    {
        var waiting = new ModMark("other", "2.0") { Waiting = true };
        var bytes = ExtrasRecord.Write(null, [ModMark.Of(Ludmeister), waiting]);
        var marks = ExtrasRecord.Mods(bytes);
        Assert.Equal([false, true], marks.Select(m => m.Waiting));
        Assert.Equal([ModMark.Of(Ludmeister), waiting], marks);
        Assert.False(ExtrasRecord.Mods(ExtrasRecord.Write(null, [ModMark.Of(Ludmeister)])).Single().Waiting);
        // the played mod of a game that named it waiting is no longer waiting
        Assert.Equal([ModMark.Of(Ludmeister)], SavedMods.MarksOf(Save(FixedMod, [ModMark.Of(Ludmeister) with { Waiting = true }])));
    }

    [Fact]
    public void ADamagedRecordNamesNoMod()
    {
        var bytes = ExtrasRecord.Write(null, [ModMark.Of(Ludmeister)]);
        bytes[^1] ^= 0xFF;
        Assert.Empty(ExtrasRecord.Mods(bytes));
    }

    /// <summary>A save names the mods it plays, then keeps the marks of the ones it named and does not play (not installed), one per id.</summary>
    [Fact]
    public void ASaveNamesItsModsAndKeepsTheMarksOfModsItDoesNotPlay()
    {
        var other = new ModMark("other", "2.0");
        var game = Save(FixedMod, [other, ModMark.Of(Ludmeister), other]);
        var waiting = other with { Waiting = true };
        Assert.Equal([ModMark.Of(Ludmeister), waiting], SavedMods.MarksOf(game));
        Assert.Equal([waiting], SavedMods.MarksOf(Save(GameRules.Fixed, [other])));
        Assert.Empty(SavedMods.MarksOf(Save(GameRules.Classic, [])));
        // a mod played in another version than the save named: the version played is named
        var newer = GameRules.Fixed.WithMods([Ludmeister with { Version = "1.2" }]);
        Assert.Equal([new ModMark("ludmeister", "1.2")], SavedMods.MarksOf(Save(newer, [ModMark.Of(Ludmeister)])));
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
            Assert.True(again.FromFile);
            // the reader gives the preset; the load finds the mods the save names among those installed
            Assert.Equal(rules.Preset.ToString(), again.GameRules.ToString());
            Assert.Equal([new ModMark("ludmeister", "1.1")], again.ModMarks);
            Assert.Equal($"{rules.Preset} + ludmeister 1.1", SavedMods.RulesLine(saved));
            // the original reads none of it: the blocks it reads are those of a save without the mod
            Assert.Equal(SaveFile.Parse(SaveGameWriter.Write(bytes, loaded with { GameRules = GameRules.Of(rules.Preset) })).State, SaveFile.Parse(saved).State);
        }
        // a Classic game without the mod still writes no record at all
        Assert.Empty(SaveFile.Parse(SaveGameWriter.Write(bytes, loaded)).Gap);
    }

    /// <summary>
    /// A save of format 4 (a Fixed game with a mod, a pouch's contents) loads back whole; the same save with a byte of its game record damaged plays Classic
    /// without the mod, and the player is told.
    /// </summary>
    [Fact]
    public void AFormatFourSaveLoadsBackAndADamagedOnePlaysClassic()
    {
        var path = GameFiles.Directory is { } game ? Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")) : null;
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(AFormatFourSaveLoadsBackAndADamagedOnePlaysClassic), "the fixture save100-game00");
            return;
        }
        var bytes = File.ReadAllBytes(path);
        var loaded = SaveGameReader.Parse(bytes);
        var extras = new GameExtras();
        var pouch = new WW.Core.Fight.InventoryItem { Id = 95 };
        extras.Pouches.Open(pouch).Add(new WW.Core.Items.PouchItem(2, new WW.Core.Fight.InventoryItem { Id = 160, Charges = 1 }));
        var saved = SaveGameWriter.Write(bytes, loaded with { GameRules = FixedMod, Extras = extras });
        var again = SaveGameReader.Parse(saved);
        Assert.Equal(("Fixed", "ludmeister 1.1"), (again.GameRules.ToString(), again.ModMarks.Single().ToString()));
        Assert.Empty(again.RulesNotices);
        Assert.Equal((short)160, ExtrasRecord.OfSave(saved).Pouches.Of(pouch).Single().Item.Id);

        var (at, length) = SaveFile.GapOf(saved);
        saved[at + length - 6] ^= 0x40;     // a byte of the game record's last section
        var damaged = SaveGameReader.Parse(saved);
        Assert.Same(GameRules.Classic, damaged.GameRules);
        Assert.Equal("notice.gameRecordUnread(notice.record.check)", Assert.Single(damaged.RulesNotices).ToString());
        Assert.Empty(damaged.ModMarks);
        Assert.True(ExtrasRecord.OfSave(saved).IsEmpty);
    }

    // a save as the reader gives it: a record of the program's own, these rules, these marks
    private static SaveGame Save(GameRules rules, IReadOnlyList<ModMark> marks) =>
        new("", "", 0, [], [], 0, 0, [], false, 0, []) { GameRules = rules, KeepsOwnRecord = true, ModMarks = marks };
}

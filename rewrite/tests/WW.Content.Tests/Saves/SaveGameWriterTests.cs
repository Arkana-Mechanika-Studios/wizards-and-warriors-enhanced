using WW.TestSupport;
using WW.Content.Saves;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The save writer over the user's fixture save, and the slot list's header reader. The writer must give back
/// the loaded save's bytes where nothing changed, put every field the reader keeps where the reader finds it, and keep the archive and the blocks after it in
/// order when the level's segment is written anew.
/// </summary>
public sealed class SaveGameWriterTests
{
    private static byte[]? Fixture()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        return path is not null && File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    [Fact]
    public void TheSlotListReadsTheSavesHeader()
    {
        if (Fixture() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(TheSlotListReadsTheSavesHeader), "the fixture save");
            return;
        }
        var slot = SaveSlotReader.Read(bytes)!;
        Assert.Equal("Start 9999 HP", slot.Description);
        Assert.Equal(["Quickmix", "Mix", "Thief", "Pixie", "Roahh", "Drago"], slot.Members.Select(m => m.Name));
        Assert.Null(SaveSlotReader.Read(new byte[84]));
    }

    [Fact]
    public void NothingChangedGivesTheLoadedBytesBack()
    {
        if (Fixture() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(NothingChangedGivesTheLoadedBytesBack), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        Assert.Equal(bytes, SaveGameWriter.Write(bytes, save with { Segment = null }));
    }

    [Fact]
    public void WhatTheWriterPutsTheReaderFinds()
    {
        if (Fixture() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(WhatTheWriterPutsTheReaderFinds), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        var member = save.Members[2];
        var changed = save with
        {
            Description = "tour", DateText = "November 15, 2026   3:16 AM", Steered = 2, WorldClockSeconds = save.WorldClockSeconds + 61,
            ReadyModes = [33, 21, 21, 21, 21, 17], ReadyData = [0, 0, 0, 0, 0, -1], ReadyTargets = [1, 1, 1, 1, 1, 0],
            Members = [.. save.Members.Select(m => m == member ? m with { Position = m.Position with { X = m.Position.X + 100 }, AiFlags = 0x200000, Target = 7 } : m)],
        };
        var written = SaveGameWriter.Write(bytes, changed);
        var again = SaveGameReader.Parse(written);
        Assert.Equal(("tour", "November 15, 2026   3:16 AM", 2), (again.Description, again.DateText, again.Steered));
        Assert.Equal(changed.WorldClockSeconds, again.WorldClockSeconds);
        Assert.Equal(changed.ReadyModes, again.ReadyModes);
        Assert.Equal(changed.ReadyData, again.ReadyData);
        Assert.Equal(changed.ReadyTargets, again.ReadyTargets);
        Assert.Equal((member.Position.X + 100, 0x200000, 7), (again.Members[2].Position.X, again.Members[2].AiFlags, again.Members[2].Target));
        Assert.Equal(save.Members[0].Position, again.Members[0].Position);
        // the segment written anew reads back as it was, and the archive's other files and the blocks after it moved with it
        Assert.NotNull(again.Segment);
        Assert.Equal(save.Segment!.Creatures.Count, again.Segment!.Creatures.Count);
        Assert.Equal(save.Segment.Npcs.Count, again.Segment.Npcs.Count);
        Assert.Equal(save.Segment.Events!.WorldItems, again.Segment.Events!.WorldItems);
        Assert.Equal("tour", SaveSlotReader.Read(written)!.Description);
    }

    /// <summary>
    /// A member others ride saves its mount word and the mount's 18-byte record after it (SaveCurrentGame_): its block grows by the record, the other members'
    /// blocks move after it, and a member that no one rides any more loses it again.
    /// </summary>
    [Fact]
    public void AMemberOthersRideSavesItsMountRecord()
    {
        if (Fixture() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(AMemberOthersRideSavesItsMountRecord), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        var record = new byte[MountRecordReader.Bytes];
        record[0] = 3;          // the mount: member 3
        record[2] = 2;          // two seats
        record[6] = 4;          // the first rider: member 4
        var ridden = save with { Members = [.. save.Members.Select(m => m.Slot == 3 ? m with { Mount = 5, MountRecord = record } : m)] };
        var written = SaveGameWriter.Write(bytes, ridden);
        Assert.Equal(bytes.Length + MountRecordReader.Bytes, written.Length);
        var again = SaveGameReader.Parse(written);
        Assert.Equal((short)5, again.Members[3].Mount);
        Assert.Equal(record, again.Members[3].MountRecord);
        Assert.Equal(save.Members[4].Position, again.Members[4].Position);
        Assert.Equal(save.Members[5].Record, again.Members[5].Record);
        var off = SaveGameWriter.Write(written, again with { Members = [.. again.Members.Select(m => m.Slot == 3 ? m with { Mount = -1, MountRecord = null } : m)] });
        Assert.Equal(bytes, off);
    }
    /// <summary>
    /// The save carries the town's roster in its archive (SaveArchive_'s ROSTER.DAT block): a roster one slot longer is written there, the shops'
    /// files after it move, and the level's segment, the world data and the save's other blocks read back as before.
    /// </summary>
    [Fact]
    public void TheSaveCarriesTheRoster()
    {
        if (Fixture() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(TheSaveCarriesTheRoster), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        var before = GameArchive.OfSave(bytes);
        var roster = before.Roster!.Concat(new byte[10232]).ToArray();
        roster[4 * 7] = 0x48;
        var written = SaveGameWriter.Write(bytes, save with { Segment = null, Roster = roster });
        var after = GameArchive.OfSave(written);
        Assert.Equal(roster, after.Roster);
        Assert.Equal(before.File(GameArchive.WorldFile), after.File(GameArchive.WorldFile));
        Assert.Equal(before.File(GameArchive.SegmentFile(save.Spoke)), after.File(GameArchive.SegmentFile(save.Spoke)));
        var again = SaveGameReader.Parse(written);
        Assert.Equal(save.Members.Select(m => m.Record.ToArray()), again.Members.Select(m => m.Record.ToArray()));
        Assert.Equal(written.Length, bytes.Length + 10232);
        // the save without a roster given keeps the loaded one
        Assert.Equal(bytes, SaveGameWriter.Write(bytes, save with { Segment = null, Roster = null }));
    }

    // an original's save after a long play: NPCs dead (gNpcStatus 3) and the members' spells remembered
    private static byte[]? LongPlay()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        var longPlay = path is null ? null : Path.Combine(Path.GetDirectoryName(path)!, "lastparty-game00.sav");
        return longPlay is not null && File.Exists(longPlay) ? File.ReadAllBytes(longPlay) : null;
    }

    /// <summary>
    /// The NPCs' status (gNpcStatus), the members' remembered spells, vampire boons and special operations, the spells' lights and spirit eyes and the
    /// members' view rotations are read
    /// where RestoreCurrentGame_ reads them: an original's save after a long play gives back its own bytes, and a change to each is written in the state
    /// block, in the world data of the save's archive (the status) and in the member's block, where the reader finds it.
    /// </summary>
    [Fact]
    public void TheNpcsStatusAndTheMembersSpellsAndLightsAreWrittenWhereTheReaderFindsThem()
    {
        if (LongPlay() is not { } bytes)
        {
            GameFiles.ReportNotRun(nameof(TheNpcsStatusAndTheMembersSpellsAndLightsAreWrittenWhereTheReaderFindsThem), "the long play's fixture save");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        // the original's values: NPC 2 at 2 (a new world's), NPC 3 dead (death state 3); member 2's five remembered spells
        Assert.Equal((2, 3), (save.NpcStatus![2], save.NpcStatus[3]));
        Assert.Equal([11, 93, 53, 59, 5], save.Members.Single(m => m.Slot == 2).SpellMemory);
        Assert.Equal(bytes, SaveGameWriter.Write(bytes, save with { Segment = null }));

        short[] status = [.. save.NpcStatus];
        status[40] = 3;
        var changed = save with
        {
            Segment = null, NpcStatus = status, SpellLights = new(new[] { 0, 6, 0, 0, 0, 0 }, new[] { 0, 9, 0, 0, 0, 0 }), SpiritEye = [0, 0, 120_000, 0, 0, 0],
            CameraRotation = [.. save.CameraRotation.Select((r, i) => i == 1 ? r with { X = 0.25f } : r)],
            Members = [.. save.Members.Select(m => m.Slot == 1 ? m with { SpellMemory = [7, 8, -1, -1, -1], VampireBoon = 3, SpecialOperation = 4 } : m)],
        };
        var written = SaveGameWriter.Write(bytes, changed);
        var again = SaveGameReader.Parse(written);
        Assert.Equal(status, again.NpcStatus);
        Assert.Equal(status, WorldData.NpcStatus(GameArchive.OfSave(written).File(GameArchive.WorldFile)!));
        Assert.Equal((6, 9, 120_000), (again.SpellLights.Radius[1], again.SpellLights.Brightness[1], again.SpiritEye[2]));
        Assert.Equal(changed.CameraRotation, again.CameraRotation);
        var member = again.Members.Single(m => m.Slot == 1);
        Assert.Equal([7, 8, -1, -1, -1], member.SpellMemory);
        Assert.Equal((3, 4), (member.VampireBoon, member.SpecialOperation));
        Assert.Equal(save.Members.Single(m => m.Slot == 2).SpellMemory, again.Members.Single(m => m.Slot == 2).SpellMemory);
        Assert.Equal(save.Members.Select(m => m.Position), again.Members.Select(m => m.Position));
    }
}

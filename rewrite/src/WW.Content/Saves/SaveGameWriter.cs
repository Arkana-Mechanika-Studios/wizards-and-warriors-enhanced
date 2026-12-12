using System.Buffers.Binary;
using WW.Core;

namespace WW.Content.Saves;

/// <summary>
/// Writes a saved game (<c>save/gameNN.sav</c>, format 320), the inverse of <see cref="SaveGameReader"/>: every field the reader keeps goes back to
/// the place it reads it from, laid over the blocks of a save (<see cref="SaveFile"/>): the save the game was loaded from, or a new game's (
/// NewSave). What the reader skips stays as the blocks hold it (each such part is named below); the archive's files are packed again with the
/// level's segment written anew.
/// </summary>
// orig: SaveCurrentGame_, SaveArchive_, SaveWorldGameData_, SegWrite_Segment_ (segwrite.c)
// orig: RestoreCurrentGame_ (segwrite.c); the layout as SaveGameReader and it read it
// written from the game: the rows' leaders, the next order, the ready modes, data and targets, the steered member, the camera man and the members' view
// rotations, the torches', the light spells' and the spirit eyes' arrays, the world data's part (clock, stop time, the NPCs' status and mind bits, world
// states, portals; in the state block and in the archive's D6WORLD.DAT), the fountains' timers, the level's segment, the roster where given, and each
// member's block (its record, attached items, creature fields, remembered spells, vampire boon and special operation, man record, mount)
// kept as the blocks have them (a loaded save's, or NewSave's), with the reason (audit 9c, 2026-12-07):
// - gPCExpAcc: the experience owed is paid each frame (FrameSteps.AwardExperience, as AwardExp_), so it is 0 whenever a save is made
// - gPCCamFlag: the walk never changes it (OwnCamera is the start's)
// - the members' attachment extensions (an ObjExt_ record of 168 bytes behind a flag): none in any of the 40 original saves of the project's study files, long plays
//   included; an extension holds a dropped or carried item's record (treasure.c, atqlist.c), never seen on an item hanging on a member
// - the archive's other files: the other levels' segments, the journals and the automap are the working files' (WorkingFiles, packed whole)
// - gPartyS: a slot's use, changed by the network code alone (NetMsg_ joins and leaves); one player's party never changes it
// - gPartyU, gPartyF: a panel to draw again and its "busy" frame, made again each frame from the creature (PCPartyBox_, d6pc.c) and cleared by
//   InitSpoke_ at the load: a load cannot show the saved values
// - PCFollow: made again from gPCidx at each level entry and steering change (AssignPartyFollow_); the walk's following reads gBannerLeader
// - the balls' glow (gBallGlow, 18 bytes): SetBallGlow_ makes it from the steered member's ready mode, which the save holds; our
//   balls draw from the mode (ModeBalls.ShowMode), so the bytes kept are the load's (a save after a mode change differs there from the original's)
// - gPCKeepSpell (not in the save): InitSpoke_ sets it to -1 at a load, as ours (PartyControls.KeptSpell, kept across a segment change)
// STAND-IN(-): kept although the walk can change them: the members' turning objects, and the 136 x 111 picture and the members' texts in the summary
// where the host gives none
// tests: SaveGameWriterTests, SaveFileTests
public static class SaveGameWriter
{
    private const int MemberCount = SaveFile.Members, DescriptionBytes = SaveFile.DescriptionBytes, DateBytes = SaveFile.DateBytes;
    private const int SixInts = 24, Vector = 12;

    // the state block, from its start: the spoke, the party's count and the six arrays before the banner's leaders, ... (SaveGameReader's order)
    private const int SpokeAt = 0, BannerLeadersAt = 4 + 4 + SixInts * 4, NextOrderAt = BannerLeadersAt + SixInts * 2;
    private const int ReadyModesAt = 4 + 4 + SixInts * 4 + SixInts * 3;
    private const int ReadyDataAt = ReadyModesAt + SixInts, ReadyTargetsAt = ReadyDataAt + SixInts, SteeredAt = ReadyDataAt + SixInts * 5 + 4, CameraManAt = SteeredAt + 4;
    // the state block repeats the world data (WorldData's layout) from the clock on
    private const int TorchAt = CameraManAt + 4 + Vector * MemberCount + 4 + 2 * 18;
    private const int ClockAt = TorchAt + SixInts * 7;

    // orig: LoadManToNetMan_ (network.c); memcpy(net + 76, &pc[n] + 0x1D8, 12) for a party member
    private const int ManManaAt = 76, ManManaWords = 6;

    // a member's block after its 10,232-byte record (SaveGameReader.Member's order)
    private const int RecordBytes = 10232, AttachmentSlots = 28, AttachmentExtensionBytes = 168, SpellMemorySlots = 5, MountRecordBytes = MountRecordReader.Bytes;
    private const short NoMount = -1;

    /// <summary>The save of <paramref name="now"/> over the save <paramref name="loaded"/> the game was loaded from.</summary>
    /// <param name="loaded">The loaded save's bytes.</param>
    /// <param name="now">The game as it stands: the reader's fields, a description and a date, the level's segment.</param>
    public static byte[] Write(ReadOnlySpan<byte> loaded, SaveGame now) => Lay(SaveFile.Parse(loaded), now).Bytes();

    /// <summary>
    /// The fields of <paramref name="now"/> laid over a save's blocks (a loaded save's, or a new game's made by NewSave): the description and
    /// date, the state block's fields, the archive's world data, roster and level segment, each member's block; the blocks are changed in place.
    /// </summary>
    public static SaveFile Lay(SaveFile save, SaveGame now)
    {
        Text(save.Description, 0, now.Description, DescriptionBytes);
        Text(save.Date, 0, now.DateText, DateBytes);
        // the program's rules record (none for Classic: the original's layout) and its own game record (none when it keeps nothing)
        save.Gap = SaveGap.Join(RulesRecord.Write(now.GameRules.Preset), ExtrasRecord.Write(now.Extras, SavedMods.MarksOf(now)));
        if (save.Archive is { } archive)
        {
            save.Archive = Archive(GameArchive.Parse(archive), now).Bytes();
        }

        // the state block
        var state = save.State;
        // orig: SaveCurrentGame_ (segwrite.c); gSpokeNumber first: the level the party is on now, not the one the game was loaded on
        Put(state, SpokeAt, now.Spoke);
        for (var m = 0; m < MemberCount; m++)
        {
            Put(state, TorchAt + m * sizeof(int), now.Torches.Radius[m]);
            Put(state, TorchAt + SixInts + m * sizeof(int), now.Torches.Brightness[m]);
            // orig: SaveCurrentGame_ (segwrite.c); gPCSpellLight, gPCSpellBrite and gPCSpiritEye after gPCTorchBrite
            Put(state, TorchAt + SixInts * 2 + m * sizeof(int), now.SpellLights.Radius[m]);
            Put(state, TorchAt + SixInts * 3 + m * sizeof(int), now.SpellLights.Brightness[m]);
            Put(state, TorchAt + SixInts * 4 + m * sizeof(int), now.SpiritEye[m]);
            // orig: SaveCurrentGame_ (segwrite.c); gPCCombatID after gBannerLeader, gPCLatchProp after gPCReadyTarg, gPCInspectBits and
            // gPCInspectTrap after gPCSpiritEye
            Put(state, BannerLeadersAt + SixInts + m * sizeof(int), now.CombatIds[m]);
            Put(state, ReadyTargetsAt + SixInts + m * sizeof(int), now.LatchedProps[m]);
            Put(state, TorchAt + SixInts * 5 + m * sizeof(int), now.InspectLevels[m]);
            Put(state, TorchAt + SixInts * 6 + m * sizeof(int), now.InspectTraps[m]);
            // orig: SaveCurrentGame_ (segwrite.c); gBannerLeader, the rows' leaders (the member steered leads its row)
            Put(state, BannerLeadersAt + m * sizeof(int), now.BannerLeaders[m]);
            if (now.NextOrder is { } order)
            {
                // orig: SaveCurrentGame_ (segwrite.c); gPCNextOrder after gPCCombatID
                Put(state, NextOrderAt + m * sizeof(int), order[m]);
            }
            Put(state, ReadyModesAt + m * sizeof(int), now.ReadyModes[m]);
            Put(state, ReadyDataAt + m * sizeof(int), now.ReadyData[m]);
            Put(state, ReadyTargetsAt + m * sizeof(int), now.ReadyTargets[m]);
        }
        // gPCidx is set with gPCaop, so a single player's save holds the steered member in both
        // orig: SetPCAOP_ (d6spoke.c)
        Put(state, SteeredAt - sizeof(int), now.Steered);
        Put(state, SteeredAt, now.Steered);
        Put(state, CameraManAt, now.CameraMan);
        // orig: SaveCurrentGame_ (segwrite.c); PCCamRotation (72 bytes) after gCamMan: each member's view pitch, heading and roll
        for (var m = 0; m < MemberCount && m < now.CameraRotation.Count; m++)
        {
            Vec(state, CameraManAt + 4 + m * Vector, now.CameraRotation[m]);
        }
        WorldData.Write(state, ClockAt, now.WorldClockSeconds, now.NpcMindBits, now.WorldStates, now.Portals, now.NpcStopTime, now.NpcStatus);
        // orig: WriteFountainTimers_ (segwrite.c); as the original behaves: the count, then six timers a fountain
        // the fountains' timers after the world data (WriteFountainTimers_'s count and six each), where the block has as many
        var timers = ClockAt + WorldData.Bytes;
        if (state.Length >= timers + sizeof(int) && BitConverter.ToInt32(state, timers) * MemberCount == now.FountainTimers.Count)
        {
            for (var i = 0; i < now.FountainTimers.Count; i++)
            {
                Put(state, timers + sizeof(int) * (1 + i), now.FountainTimers[i]);
            }
        }
        foreach (var member in now.Members)
        {
            if (save.MemberBlocks[member.Slot] is { } block)
            {
                save.MemberBlocks[member.Slot] = LayMember(block, member);
            }
        }
        return save;
    }

    /// <summary>
    /// The archive's files as the game holds them now: the world data's clock and world states (<c>SaveWorldGameData_</c>), the roster as the town holds it
    /// and the level's segment written anew (<c>SegWrite_Segment_</c> of <c>D6SEGnn.GAM</c> before <c>SaveArchive_</c>).
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c): SegWrite_Segment_ of gSpokeNumber's file and SaveWorldGameData_ before SaveArchive_ packs the folder
    public static GameArchive Archive(GameArchive files, SaveGame now)
    {
        if (files.File(GameArchive.WorldFile) is { Length: WorldData.Bytes } world)
        {
            world = world.ToArray();
            WorldData.Write(world, 0, now.WorldClockSeconds, now.NpcMindBits, now.WorldStates, now.Portals, now.NpcStopTime, now.NpcStatus);
            files.Set(GameArchive.WorldFile, world);
        }
        if (now.Roster is { } roster)
        {
            files.Set(GameArchive.RosterFile, roster);
        }
        if (now.Segment is { } segment && now.Spoke is >= 0 and < GameArchive.Segments)
        {
            files.Set(GameArchive.SegmentFile(now.Spoke), SegmentWriter.Write(segment));
        }
        return files;
    }

    /// <summary>
    /// A member's block: the record whole, then the creature's fields where the reader takes them; the block is changed in place, and a new one is returned when the
    /// mount record's presence changed its length.
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c); the member loop's fwrites (RestoreCurrentGame_'s freads)
    public static byte[] LayMember(byte[] file, SavedMember m)
    {
        const int at = 0;
        if (m.Record.Count == RecordBytes)
        {
            m.Record.ToArray().CopyTo(file, at);
        }
        for (var i = 0; m.AttachedItems is { } hung && i < AttachmentSlots && i < hung.Count; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(at + RecordBytes + i * sizeof(short)), hung[i]);
        }
        var p = at + RecordBytes + sizeof(short) * AttachmentSlots;
        var used = file.AsSpan(p, AttachmentSlots).ToArray().Count(u => u != 0);
        p += AttachmentSlots + used * AttachmentExtensionBytes;
        p = Vec(file, p, m.Position);
        p = Vec(file, p, m.Angles);
        Put(file, p, m.AiFlags);
        Put(file, p + 4, m.Visible ? 1 : 0);
        p = Vec(file, p + 8, m.WalkGoal);
        // orig: SaveCurrentGame_ (segwrite.c); gPCSpellMemory[slot] (20 bytes), gPCVampireBoon[slot], gPCSpecOpMode[slot]
        for (var i = 0; i < SpellMemorySlots && i < m.SpellMemory.Count; i++)
        {
            Put(file, p + i * sizeof(int), m.SpellMemory[i]);
        }
        Put(file, p + SpellMemorySlots * sizeof(int), m.VampireBoon);
        Put(file, p + (SpellMemorySlots + 1) * sizeof(int), m.SpecialOperation);
        p += (SpellMemorySlots + 2) * sizeof(int);
        if (m.Man is { } man)
        {
            var record = file.AsSpan(p, ManRecordReader.Bytes).ToArray();
            SegmentWriter.WriteOver(man, record);
            // LoadManToNetMan_ copies a member's six mana words (pc +0x1D8) to +76
            for (var i = 0; i < m.Mana.Count && i < ManManaWords; i++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(record.AsSpan(ManManaAt + i * sizeof(short)), m.Mana[i]);
            }
            record.CopyTo(file, p);
        }
        p += ManRecordReader.Bytes;
        p = Vec(file, p, m.LastStep);
        PutSingle(file, p, m.Height);
        Put(file, p + 4, m.WalkDistance);
        Put(file, p + 8, m.LockedTarget);
        Put(file, p + 12, m.TargetFlag);
        p += 4 + 3 * sizeof(int);
        Put(file, p, m.Target);
        Put(file, p + 4, m.CurrentSpell);
        Put(file, p + 8, m.CurrentItem);
        p += 4 + 2 * sizeof(int);
        Put(file, p, m.ThrownWord);
        file[p + 4] = m.Damagers;
        p += 5;
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(p), m.Riding);
        file = Mount(file, p + 2, m);
        p += 4 + (m.Mount != NoMount ? MountRecordBytes : 0);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(p), m.MoveFlags);
        file[p + 2] = m.PhysicsState;
        PutSingle(file, p + 3, m.FallTime);
        p = Vec(file, p + 7, m.ImpulseDirection);
        PutSingle(file, p, m.ImpulseSpeed);
        return file;
    }

    // the member's mount word and, when others ride it, its record (gPCMount[mount]); the block grows or shrinks by the record where the word's presence changed
    // orig: SaveCurrentGame_ (segwrite.c); its fwrite of the +0x276 word, then of the 0x12 bytes of _gPCMount[mount] when it is not -1
    private static byte[] Mount(byte[] block, int at, SavedMember m)
    {
        var was = BinaryPrimitives.ReadInt16LittleEndian(block.AsSpan(at)) != NoMount ? MountRecordBytes : 0;
        var now = m.Mount != NoMount ? MountRecordBytes : 0;
        if (was != now)
        {
            block = [.. block.AsSpan(0, at + sizeof(short)), .. new byte[now], .. block.AsSpan(at + sizeof(short) + was)];
        }
        BinaryPrimitives.WriteInt16LittleEndian(block.AsSpan(at), m.Mount);
        if (now != 0 && m.MountRecord is { Length: MountRecordBytes } record)
        {
            record.CopyTo(block, at + sizeof(short));
        }
        return block;
    }

    private static void Put(byte[] bytes, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);

    private static void PutSingle(byte[] bytes, int at, float value) => BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), value);

    private static int Vec(byte[] bytes, int at, Vec3 v)
    {
        PutSingle(bytes, at, v.X);
        PutSingle(bytes, at + 4, v.Y);
        PutSingle(bytes, at + 8, v.Z);
        return at + Vector;
    }

    // a fixed text field: the text's Latin-1 bytes, zero-ended, the rest of the field as it was (sprintf and strcpy write no more)
    /// <summary>A fixed text field: <paramref name="text"/> and its zero laid over a copy of <paramref name="field"/> (cut to leave room for the zero).</summary>
    public static byte[] Field(byte[] field, string text)
    {
        var laid = field.ToArray();
        Text(laid, 0, text, laid.Length);
        return laid;
    }

    private static void Text(byte[] bytes, int at, string text, int size)
    {
        var encoded = System.Text.Encoding.Latin1.GetBytes(text);
        var n = Math.Min(encoded.Length, size - 1);
        encoded.AsSpan(0, n).CopyTo(bytes.AsSpan(at));
        bytes[at + n] = 0;
    }
}

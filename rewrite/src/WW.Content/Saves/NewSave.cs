using System.Buffers.Binary;

namespace WW.Content.Saves;

/// <summary>
/// The blocks of a save written from nothing: a game begun anew has no loaded save to write over, so each block <c>SaveCurrentGame_</c>
/// writes is made here as the original fills it at that moment: the member texts copied through its text buffer, the state block's arrays in their order
/// with the values a party out on its first adventure has, each member's block in its order. <see cref="SaveGameWriter.Lay"/> then lays the game's fields
/// over them, as over a loaded save's.
/// </summary>
// orig: SaveCurrentGame_ (segwrite.c); its fwrites as the original behaves (see SaveFile), and the values of an original's new game saved in the world
//: gPartyS 1 for each member, gPartyU 1 for each slot without one, gPCReadyTarg 1, gBallGlow and
// gBallGlowON 1 for the first ball, gPCSpellMemory -1, the creature's +0xE8 and +0xF0 -1, its mount -1
// the blocks' values SaveGameWriter.Lay writes over (the lights, the NPCs' status, the fountains' timers, the spell memories, boons and special ops among
// them) start at a new game's
// STAND-IN(-): what the product does not hold, at a new game's values: the picture of the view (black where the host gives none: the host lays its view in),
// gPartyF, gPCCombatID, gPCLatchProp, gPCExpAcc, PCFollow, gPCCamFlag, the balls' glow, the inspected traps, the members' attachment extensions (none),
// the man record's bytes LoadManToNetMan_ fills from fields the walk does not model (0); SaveGameWriter names the reason for each it keeps
// tests: SaveFileTests, NewGameSaveTests
public static class NewSave
{
    private const int Members = SaveFile.Members, SixInts = 6, BallGlows = 9, LightArrays = 7, TextBytes = SaveFile.MemberTextBytes;
    private const int SpellMemories = 5, Unset = -1;

    /// <summary>The fountains of the game (<c>gFountain</c>'s entries before its -1): their timers, six members' each, follow the state block.</summary>
    // orig: _gFountain (fountain.c); WriteFountainTimers_ (segwrite.c): the count, then 24 bytes each
    public const int Fountains = 17;

    /// <summary>The record's offsets of the name and of the life state, whose texts the summary copies.</summary>
    private const int NameAt = 8, LifeStateAt = 0x19C;

    /// <summary>
    /// A new game's blocks: the member texts of the party's records in its order, a black picture, the state block, each member's block; the archive and
    /// the adventure's archive are the caller's (the game's working files).
    /// </summary>
    /// <param name="game">The game's fields (the party, the spoke, the members' creatures).</param>
    /// <param name="world">The world data (<c>D6WORLD.DAT</c>) whose NPC status, stop time and portals the state block repeats; null: the new world's.</param>
    /// <param name="statusText">The text of a life state (<c>statusstr</c>).</param>
    public static SaveFile Blocks(SaveGame game, byte[]? world, Func<int, string> statusText)
    {
        var save = new SaveFile { State = State(game, world) };
        var records = game.PartySlots.Select(s => game.Members.FirstOrDefault(m => m.Slot == s)?.Record.ToArray() ?? []).ToList();
        save.MemberTexts = MemberTexts(records, statusText);
        foreach (var member in game.Members)
        {
            save.MemberBlocks[member.Slot] = MemberBlock(member);
        }
        return save;
    }

    /// <summary>
    /// Each member's name and state as the summary has them: <c>strcpy</c> into <c>zStr</c>, then its first 16 bytes written, so the bytes after a text's
    /// zero are what the buffer held before (the earlier texts, then what it held when the save began, here zeros).
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c); its two copy loops into _zStr and fwrite(zStr, 16) for pc[gPartyI[i]] +8 and statusstr[pc +0x19C]
    // C: the original's zStr before the save is the last of the scratch texts dozens of functions sprintf or copy into it (the party box's numbers, a reply
    // word, an item's name in a fight message, a speech file's name: a write watch on it); no rule reads the bytes
    // after a text's zero (SaveSlotReader stops at it), so the product starts from zeros (register 1.5.7)
    public static List<(byte[] Name, byte[] State)> MemberTexts(IReadOnlyList<byte[]> records, Func<int, string> statusText)
    {
        var zStr = new byte[TextBytes];
        var texts = new List<(byte[], byte[])>();
        foreach (var record in records)
        {
            var name = record.Length >= NameAt + TextBytes ? record.AsSpan(NameAt, TextBytes).ToArray() : [];
            Copy(zStr, name);
            var named = zStr.ToArray();
            var state = record.Length > LifeStateAt + 1 ? BinaryPrimitives.ReadInt16LittleEndian(record.AsSpan(LifeStateAt)) : 0;
            Copy(zStr, System.Text.Encoding.Latin1.GetBytes(statusText(state)));
            texts.Add((named, zStr.ToArray()));
        }
        return texts;
    }

    // strcpy: the text up to its zero and the zero, over the buffer's start
    private static void Copy(byte[] buffer, ReadOnlySpan<byte> text)
    {
        var n = text.IndexOf((byte)0);
        n = Math.Min(n < 0 ? text.Length : n, buffer.Length - 1);
        text[..n].CopyTo(buffer);
        buffer[n] = 0;
    }

    /// <summary>The state block of a party out on an adventure, in <c>SaveCurrentGame_</c>'s order; the fields <see cref="SaveGameWriter.Lay"/> lays are written here too.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); fwrite of gSpokeNumber .. gPortalHome, then WriteFountainTimers_
    public static byte[] State(SaveGame game, byte[]? world)
    {
        var count = game.PartySlots.Count;
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(game.Spoke);
        w.Write(count);
        Ints(w, i => i < count ? game.PartySlots[i] : 0);          // gPartyI
        Ints(w, i => i < count ? 1 : 0);                            // gPartyS: the slots in use
        Ints(w, i => i < count ? 0 : 1);                            // gPartyU: the slots unused
        Ints(w, _ => 0);                                            // gPartyF
        Ints(w, i => At(game.BannerLeaders, i));                    // gBannerLeader
        Ints(w, _ => 0);                                            // gPCCombatID
        Ints(w, _ => 0);                                            // gPCNextOrder
        Ints(w, i => At(game.ReadyModes, i));                       // gPCReadyMode
        Ints(w, i => At(game.ReadyData, i));                        // gPCReadyData
        Ints(w, i => At(game.ReadyTargets, i));                     // gPCReadyTarg
        Ints(w, _ => 0);                                            // gPCLatchProp
        Ints(w, _ => 0);                                            // gPCExpAcc
        Ints(w, _ => 0);                                            // PCFollow
        w.Write(count > 0 ? game.PartySlots[0] : 0);                // gPCidx: the party's first
        w.Write(game.Steered);                                      // gPCaop
        w.Write(game.CameraMan);                                    // gCamMan
        for (var i = 0; i < Members; i++)                           // PCCamRotation
        {
            var r = i < game.CameraRotation.Count ? game.CameraRotation[i] : default;
            w.Write(r.X);
            w.Write(r.Y);
            w.Write(r.Z);
        }
        w.Write(game.OwnCamera ? 1 : 0);                            // gPCCamFlag
        for (var glow = 0; glow < 2; glow++)                        // gBallGlow, gBallGlowON: the first ball's
        {
            for (var b = 0; b < BallGlows; b++)
            {
                w.Write((short)(b == 0 ? 1 : 0));
            }
        }
        for (var a = 0; a < LightArrays; a++)                       // the torches, the spell lights, the spirit eye, the inspected traps
        {
            Ints(w, _ => 0);
        }
        w.Write(game.WorldClockSeconds);                            // gWorldClockTime
        // gNpcStopTime, gNpcStatus, gNpcMBits, WState and the portals as the world data has them (the mind bits and the world states laid by SaveGameWriter)
        w.Write((world is { Length: WorldData.Bytes } ? world : WorldData.New()).AsSpan(sizeof(uint)));
        w.Write(Fountains);
        w.Write(new byte[Fountains * SixInts * sizeof(int)]);
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>
    /// A member's block as <c>SaveCurrentGame_</c> writes it, its creature's fields laid by <see cref="SaveGameWriter"/>: the record, no attachments, the
    /// creature's place and moving state, five spell memories of -1, the man record, its targets, no mount, no turning object.
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c); the member loop's fwrites, 10,766 bytes without attachments or a mount
    public static byte[] MemberBlock(SavedMember member)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(member.Record.Count == RecordBytes ? [.. member.Record] : new byte[RecordBytes]);
        w.Write(new byte[AttachSlots * sizeof(short) + AttachSlots]);   // the attached items and their extension flags: none
        w.Write(new byte[3 * Vector + 2 * sizeof(int)]);                // place, angles, AI flags, visible, the walk's goal (laid)
        for (var i = 0; i < SpellMemories; i++)
        {
            w.Write(Unset);                                             // gPCSpellMemory
        }
        w.Write(0);                                                     // gPCVampireBoon
        w.Write(0);                                                     // gPCSpecOpMode
        w.Write(new byte[ManRecordReader.Bytes]);                       // LoadManToNetMan_'s record (laid)
        w.Write(new byte[Vector + sizeof(float)]);                      // +0x50, +0x5C (laid)
        w.Write(0);                                                     // +0xE4 (laid)
        w.Write(Unset);                                                 // +0xE8 (laid)
        w.Write(0);                                                     // +0xEC (laid)
        w.Write(Unset);                                                 // +0xF0 (laid)
        w.Write(0);                                                     // +0xF4 (laid)
        w.Write(0);                                                     // +0xF8 (laid)
        w.Write(0);                                                     // +0xFC (laid)
        w.Write((byte)0);                                               // +0x272 (laid)
        w.Write((short)Unset);                                          // +0x274 riding (laid)
        w.Write((short)Unset);                                          // +0x276 the mount: none, no record follows
        w.Write(new byte[sizeof(short) + 1 + sizeof(float) + Vector + sizeof(float)]);   // move flags, state, fall time, impulse (laid)
        w.Write(0);                                                     // no turning object
        w.Flush();
        var block = stream.ToArray();
        return SaveGameWriter.LayMember(block, member);
    }

    private const int RecordBytes = 10232, AttachSlots = 28, Vector = 12;

    private static int At(IReadOnlyList<int> values, int i) => i < values.Count ? values[i] : 0;

    private static void Ints(BinaryWriter w, Func<int, int> value)
    {
        for (var i = 0; i < SixInts; i++)
        {
            w.Write(value(i));
        }
    }
}

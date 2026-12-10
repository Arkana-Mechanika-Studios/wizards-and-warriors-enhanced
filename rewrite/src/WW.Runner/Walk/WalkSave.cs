using WW.Content.Saves;
using WW.Core.Screens;
using WW.Core.Composition;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The save/load screen's slots over the host's save folder: a slot's header read from its file; a save of the walk as it stands.
/// The save is written whole, as <c>SaveCurrentGame_</c> writes it: the blocks of the save the game was loaded from, or a new game's made from nothing
/// (<see cref="NewSave"/>), with the game's fields laid over (<see cref="SaveGameWriter"/>), the game's working files packed as its archive with the level's
/// segment written anew, and the adventure's archive.
/// </summary>
// orig: SaveCurrentGame_ (segwrite.c), Load_GameData_, SR_MakeDateString_ (sr_game.c)
// the walk's state where they read the game's
// tests: SaveGameWriterTests, NewGameSaveTests, the requests tour's replay
internal sealed class WalkSave(ISaveFolder? folder, SaveLoadTexts texts, Func<string, string, byte[]> saveFile) : ISaveLoadSeams
{
    /// <inheritdoc/>
    public SaveSlot? Read(int slot) => folder?.Read(slot) is { } bytes ? SaveSlotReader.Read(bytes) : null;

    /// <inheritdoc/>
    /// <remarks>Without a save folder (a host that gives none) the save fails, as the original's when it cannot open the file.</remarks>
    public int Save(int slot, string description, string date)
    {
        if (folder is null)
        {
            return -1;
        }
        folder.Write(slot, InSlotFields(saveFile(description, date), folder.Read(slot), description, date));
        return 0;
    }

    /// <summary>
    /// A save's description and date fields as the original writes them: each text typed into the slot's own record (the header the screen read from the
    /// slot's file, or an empty slot's: zeros), its bytes after the text the record's.
    /// </summary>
    // orig: SR_HandleSave_ (sr_game.c); as the original behaves: SR_GetDescription_ into s_gameData[s_curSlot] + 4 (its first byte 0 for an empty slot),
    // SR_MakeDateString_ into + 0x54, SaveCurrentGame_ writes those 0x50 and 0x40 bytes
    internal static byte[] InSlotFields(byte[] save, byte[]? slotFile, string description, string date)
    {
        var file = SaveFile.Parse(save);
        var slot = slotFile is null ? null : SaveFile.Parse(slotFile);
        file.Description = SaveGameWriter.Field(slot?.Description ?? new byte[SaveFile.DescriptionBytes], description);
        file.Date = SaveGameWriter.Field(slot?.Date ?? new byte[SaveFile.DateBytes], date);
        return file.Bytes();
    }

    /// <summary>
    /// The save file of <paramref name="game"/>: over the loaded save's blocks (<paramref name="loadedBytes"/>), else a new game's; the archive the working
    /// files' (else the loaded save's) with the level's segment and world data of now, the adventure's archive the working files'.
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c)
    public static byte[] Write(SaveGame game, byte[] loadedBytes, WorkingFiles? files, Func<int, string>? statusText)
    {
        var blocks = loadedBytes.Length > 0
            ? SaveFile.Parse(loadedBytes)
            : NewSave.Blocks(game, files?.World(), statusText ?? (_ => ""));
        if (files is not null)
        {
            blocks.Warship = files.Files.Warship;
            blocks.UniqueBits = files.Files.UniqueBits;
            blocks.Archive = files.Pack(null);
            blocks.AdventureArchive = files.Adventure is { Length: > 0 } adventure ? adventure : null;
        }
        return SaveGameWriter.Lay(blocks, game).Bytes();
    }

    /// <inheritdoc/>
    public string Date()
    {
        var t = folder?.Now ?? default;
        return texts.Date(t.Year, t.Month, t.Day, t.Hour, t.Minute);
    }

    /// <summary>The walk as it stands, as the save's fields: the loaded save's, with what the walk holds laid over.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); its fwrite order, the fields SaveGameReader reads
    // the camera's man and each member's view rotation (gCamMan, PCCamRotation) the walk's
    public static SaveGame Of(WalkWorld world, int steered, SaveGame loaded, LevelSegment? segment, string description, string date) => loaded with
    {
        Description = description,
        DateText = date,
        GameRules = world.GameRules,
        Steered = steered,
        BannerLeaders = [.. world.Motion.BannerLeader],
        NextOrder = [.. world.TurnOrder.Next],
        NpcStopTime = world.Npcs.Npc.StopTime,
        CameraMan = world.CameraMan,
        CameraRotation = [.. world.Motion.CameraRotation],
        WorldClockSeconds = world.Simulation.Clock.Seconds,
        Members = [.. loaded.Members.Select(m => Member(world, m))],
        Segment = segment is null ? loaded.Segment : LevelArchive.Segment(world, segment),
        WorldStates = world.Events?.World.States.All is { } states ? [.. states] : loaded.WorldStates,
        NpcMindBits = [.. world.Npcs.Npc.MindBits],
        NpcStatus = [.. world.Fight.Book.NpcStatus],
        SpellLights = new WW.Core.Characters.TorchLights([.. world.Motion.SpellLight], [.. world.Motion.SpellBrite]),
        SpiritEye = [.. world.Motion.SpiritEye],
        CombatIds = [.. world.Motion.CombatId], LatchedProps = [.. world.Motion.LatchedProp],
        InspectLevels = [.. world.Controls.InspectLevel], InspectTraps = [.. world.Controls.InspectTrap],
        Portals = world.Portals,
        ReadyModes = [.. world.Controls.Modes],
        ReadyData = [.. world.Controls.Data],
        ReadyTargets = [.. world.Controls.Targets],
        Torches = world.Torches.Copy(),
        FountainTimers = world.Fountains.Count > 0 ? [.. world.Fountains.SelectMany(f => f.Timer)] : loaded.FountainTimers,
    };

    /// <summary>The party's whole records as the walk holds them now (<c>pc</c>), in the party's order: each saved record with the walk's fields laid over.</summary>
    // orig: ReturnParty_ (d6spoke.c); its loop over gPartyI reads pc[gPartyI[i]]
    public static IReadOnlyList<byte[]> PartyRecords(WalkWorld world, SaveGame loaded) =>
        [.. world.World.Party.Select(slot => loaded.Members.First(m => m.Slot == slot)).Select(m => Member(world, m).Record.ToArray())];

    // a member's block: its record with the walk's fields laid over, its creature's moving state and man record; the character and the fight sheet read again
    // from that record, as a load reads them, so a save carried in memory (a segment change, LoadSegment) holds what the walk holds now (a member who died
    // keeps its life state, pc +0x19C, register 8.N2; the stale sheet of the last load made a dead member alive at 0 hit points after the change)
    private static SavedMember Member(WalkWorld world, SavedMember m)
    {
        var c = world.Creatures[m.Slot];
        if (!world.World.CreatureObjects.TryGetValue(m.Slot, out var body))
        {
            return m;
        }
        var record = m.Record.ToArray();
        if (record.Length > 0)
        {
            Content.Replay.OriginalColumns.LayMember(record, c, world.Inventory.Members[m.Slot]);
        }
        return m with
        {
            Position = c.Position, Angles = c.Angles, AiFlags = c.AiFlags, Visible = body.Visible != 0, WalkGoal = c.WalkGoal, LastStep = c.LastStep, Height = c.Height,
            Target = c.Target, Riding = c.Riding, MoveFlags = (ushort)((byte)c.Flags | (byte)c.Flags2 << 8), PhysicsState = (byte)body.State, FallTime = body.FallTime,
            ImpulseDirection = c.ImpulseDirection, ImpulseSpeed = c.ImpulseSpeed, Man = LevelArchive.Man(c, body), ThrownWord = c.ThrownWord, Damagers = c.Damagers,
            WalkDistance = c.WalkDistance, LockedTarget = c.LockedTarget, TargetFlag = c.TargetFlag, CurrentSpell = c.CurrentSpell, CurrentItem = c.CurrentItem,
            Mana = world.Inventory.Members[m.Slot] is { } p ? [.. Enumerable.Range(0, p.Mana.Length).Select(s => p.Mana[s])] : m.Mana,
            Character = record.Length > 0 ? SaveGameReader.CharacterOf(record) : m.Character, Sheet = record.Length > 0 ? FightSheetReader.Parse(record) : m.Sheet,
            Record = record, Mount = c.Mount, MountRecord = LevelArchive.MountRecord(world, c.Mount), AttachedItems = LevelArchive.Hanging(body),
            SpellMemory = [.. world.Controls.SpellMemory[m.Slot]], VampireBoon = world.VampireBoon(m.Slot), SpecialOperation = world.Controls.SpecialOperations[m.Slot],
        };
    }
}

/// <summary>A host's picture of the view laid into a save the game wrote (the host draws the view; the game's save holds a black picture or the loaded save's).</summary>
// new: the host's half of SaveCurrentGame_'s picture
public static class SavePicture
{
    /// <summary>The size of a save's picture of the view.</summary>
    public const int Width = SaveFile.PictureWidth, Height = SaveFile.PictureHeight;

    /// <summary>
    /// <paramref name="save"/> with its picture of the view replaced by <paramref name="rgba"/> (136 x 111 RGBA rows, top row first), packed as the original
    /// writes its canvas; every other byte the same.
    /// </summary>
    // orig: SegWrite_WriteWorldViewPicture_ (segwrite.c)
    public static byte[] Laid(byte[] save, ReadOnlySpan<byte> rgba)
    {
        var file = SaveFile.Parse(save);
        file.Picture = SaveFile.PictureOf(rgba);
        return file.Bytes();
    }
}

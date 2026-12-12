using WW.Core;

namespace WW.Content.Saves;

/// <summary>Reads a saved game (<c>save/gameNN.sav</c>, format 320) into named types: only what the walk needs, in the original's order.</summary>
// orig: RestoreCurrentGame_ (segwrite.c), SegWrite_ReadSaveGameIHDI_ (segwrite.c); the layout, read from their C; tests: SaveGameTests
public static class SaveGameReader
{
    private const int FormatVersion = 320;
    private const int HeaderWords = 21;
    private const int DescriptionWord = 3, PartyStateWord = 4, ArchiveOffsetWord = 7, MemberPresentWord = 9, MemberOffsetWord = 15;
    private const int ArchiveSegments = 16, ArchiveSegmentPresentWord = 8, ArchiveSegmentOffsetWord = 24, ArchiveSegmentLengthWord = 40;
    private const int MemberCount = 6;
    private const int DescriptionBytes = 80, DateBytes = 64;
    private const int ArrayOfSixInts = 24;
    private const int ArraysBeforeBanner = 4, ArraysAfterBanner = 8, ArraysBeforeReady = 2;
    private const int BallGlowBytes = 18;
    private const int LightAndInspectArrays = 7;
    private const int CharacterRecordBytes = 10232;
    private const int AttachmentSlots = 28, AttachmentExtensionBytes = 168;
    private const int SpellMemoryBytes = 20, NetManBytes = ManRecordReader.Bytes;
    private const int MountRecordBytes = 18;
    private const int NpcStatusBytes = 320, NpcMessageBitBytes = 640, WorldStateBytes = 4096;

    // the character record's fields, by rewrite/semantics/pc.csv and the C that reads them
    private const int NameOffset = 8, NameBytes = 16, GenderOffset = 24, RaceOffset = 26, ClassOffset = 28, AbilitiesOffset = 30, HitPointsOffset = 246, BodySizeOffset = 254;
    // orig: _pc (d6glob.c); the mana words OpSpell_ (combat.c) spends and ManaFood_ fills (PartyMember.Mana and MaxMana)
    private const int ManaOffset = 0x1D8, MaxManaOffset = 0x1E4, Schools = 6;
    private const int ModelOffset = 304, SkillsOffset = 320, TraitsOffset = 400, LifeStateOffset = 412, WalkSpeedOffset = 10068, GroupOffset = 10072, FollowOffset = 10074, PolymorphOffset = 10082;
    private const int AbilityCount = 8, SkillCount = 33, TraitWordCount = 3;

    /// <summary>Reads a whole save file. Throws <see cref="ContentFormatException"/> if it is not of format 320 or is cut short.</summary>
    public static SaveGame Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "save");
        var header = new int[HeaderWords];
        for (var i = 0; i < header.Length; i++)
        {
            header[i] = r.ReadInt32();
        }
        if (header[0] != FormatVersion)
        {
            throw r.Fail($"format {header[0]}, this reader knows {FormatVersion}");
        }
        r.Seek(header[DescriptionWord]);
        var description = r.ReadFixedString(DescriptionBytes);
        var date = r.ReadFixedString(DateBytes);

        r.Seek(header[PartyStateWord]);
        var spoke = r.ReadInt32();
        var partyCount = r.ReadInt32();
        var slots = Ints(r, MemberCount);
        r.Skip(ArrayOfSixInts * (ArraysBeforeBanner - 1));          // gPartyS, gPartyU, gPartyF
        var leaders = Ints(r, MemberCount);
        var combatIds = Ints(r, MemberCount);                       // gPCCombatID
        r.Skip(ArrayOfSixInts);                                     // gPCNextOrder
        var readyModes = Ints(r, MemberCount);                      // gPCReadyMode (the walk started them at 0)
        var readyData = Ints(r, MemberCount);                       // gPCReadyData
        var readyTargets = Ints(r, MemberCount);                    // gPCReadyTarg
        var latched = Ints(r, MemberCount);                         // gPCLatchProp
        r.Skip(ArrayOfSixInts * (ArraysAfterBanner - ArraysBeforeReady - 4));    // gPCExpAcc, PCFollow
        r.Skip(sizeof(int));                                        // gPCidx
        var steered = r.ReadInt32();
        var cameraMan = r.ReadInt32();
        var rotation = new Vec3[MemberCount];
        for (var i = 0; i < rotation.Length; i++)
        {
            rotation[i] = Vector(r);
        }
        var ownCamera = r.ReadInt32() != 0;
        r.Skip(2 * BallGlowBytes);
        var torches = new WW.Core.Characters.TorchLights(Ints(r, MemberCount), Ints(r, MemberCount));
        var spellLights = new WW.Core.Characters.TorchLights(Ints(r, MemberCount), Ints(r, MemberCount));   // gPCSpellLight, gPCSpellBrite
        var spiritEye = Ints(r, MemberCount);                       // gPCSpiritEye
        var (inspectLevels, inspectTraps) = (Ints(r, MemberCount), Ints(r, MemberCount));  // gPCInspectBits, gPCInspectTrap
        var clock = r.ReadUInt32();
        var npcStopTime = r.ReadInt32();                            // gNpcStopTime
        var npcStatus = Shorts(r, NpcStatusBytes / sizeof(short));  // gNpcStatus
        var mindBits = new uint[NpcMessageBitBytes / sizeof(uint)];     // gNpcMBits
        for (var i = 0; i < mindBits.Length; i++)
        {
            mindBits[i] = r.ReadUInt32();
        }
        var worldStates = r.ReadBytes(WorldStateBytes);
        var portals = WorldData.PortalsIn(r.ReadBytes(WorldData.PortalBytes));
        var fountainTimers = Ints(r, r.ReadInt32() * MemberCount);  // ReadFountainTimers_: the count, then six timers each

        var members = Enumerable.Range(0, MemberCount).Where(i => header[MemberPresentWord + i] != 0)
            .Select(i => { r.Seek(header[MemberOffsetWord + i]); return Member(r, i); }).ToList();
        var (rules, modMarks, ownRecord) = SavedMods.Records(file.Span);   // the program's own records in the gap the original never reads
        return new SaveGame(description, date, spoke, slots[..Math.Clamp(partyCount, 0, MemberCount)], leaders, steered, cameraMan, rotation, ownCamera, clock, members)
        {
            Segment = Segment(file, header[ArchiveOffsetWord], spoke),
            GameRules = rules.Rules,   // without mods: the load finds the mods it names among those installed
            RulesNotices = rules.Notice is { } notice ? [notice] : [],
            KeepsOwnRecord = ownRecord, ModMarks = modMarks, FromFile = true,
            WorldStates = worldStates,
            ReadyModes = readyModes,
            ReadyData = readyData,
            ReadyTargets = readyTargets,
            Torches = torches,
            NpcMindBits = mindBits,
            NpcStatus = npcStatus,
            CombatIds = combatIds, LatchedProps = latched, InspectLevels = inspectLevels, InspectTraps = inspectTraps,
            SpellLights = spellLights, SpiritEye = spiritEye,
            NpcStopTime = npcStopTime,
            FountainTimers = fountainTimers,
            Portals = portals,
        };
    }

    // orig: RestoreArchive_ (segwrite.c); the archive's header, read from its C: the level's segment file in the save, or null if the archive has none
    private static LevelSegment? Segment(ReadOnlyMemory<byte> file, int archiveAt, int spoke)
    {
        if (spoke is < 0 or >= ArchiveSegments)
        {
            return null;
        }
        var r = new ByteReader(file, "save archive");
        r.Seek(archiveAt + (ArchiveSegmentPresentWord + spoke) * sizeof(int));
        if (r.ReadInt32() == 0)
        {
            return null;
        }
        r.Seek(archiveAt + (ArchiveSegmentOffsetWord + spoke) * sizeof(int));
        var offset = r.ReadInt32();
        r.Seek(archiveAt + (ArchiveSegmentLengthWord + spoke) * sizeof(int));
        var length = r.ReadInt32();
        return SegmentReader.Parse(file.Slice(archiveAt + offset, length));
    }

    // orig: RestoreCurrentGame_ (segwrite.c); one member's block
    private static SavedMember Member(ByteReader r, int slot)
    {
        var record = r.ReadBytes(CharacterRecordBytes);
        var character = Character(new ByteReader(record, "save character"));
        r.Skip(sizeof(short) * AttachmentSlots);
        var used = r.ReadBytes(AttachmentSlots);
        r.Skip(used.Count(u => u != 0) * AttachmentExtensionBytes);
        var position = Vector(r);
        var angles = Vector(r);
        var aiFlags = r.ReadInt32();
        var visible = r.ReadInt32() != 0;
        var goal = Vector(r);
        var spellMemory = Ints(r, SpellMemoryBytes / sizeof(int));  // gPCSpellMemory[slot]
        var (boon, specialOperation) = (r.ReadInt32(), r.ReadInt32());  // gPCVampireBoon[slot], gPCSpecOpMode[slot]
        var man = ManRecordReader.Parse(r.ReadBytes(NetManBytes), "save man record");
        var lastStep = Vector(r);
        var height = r.ReadSingle();
        var (distance, locked, targetFlag) = (r.ReadInt32(), r.ReadInt32(), r.ReadInt32());   // +0xE4, +0xE8, +0xEC
        var target = r.ReadInt32();
        var (spell, item) = (r.ReadInt32(), r.ReadInt32());          // +0xF4, +0xF8
        var thrown = r.ReadInt32();                                 // +0xFC
        var damagers = r.ReadByte();                                // +0x272
        var riding = r.ReadInt16();
        var mount = r.ReadInt16();
        // a member others ride: its mount record (gPCMount[mount], 18 bytes), read over the table's entry
        var mountRecord = mount != -1 ? r.ReadBytes(MountRecordBytes) : null;
        var moveFlags = r.ReadUInt16();
        var state = r.ReadByte();
        var fallTime = r.ReadSingle();
        var direction = Vector(r);
        var speed = r.ReadSingle();
        var turning = r.ReadInt32() != 0;
        return new SavedMember(slot, character, position, angles, aiFlags, visible, goal, lastStep, height, target, riding, mount, moveFlags, state, fallTime, direction, speed, turning)
        {
            MountRecord = mountRecord,
            Sheet = FightSheetReader.Parse(record), Man = man, ThrownWord = thrown, Damagers = damagers, Record = record,
            WalkDistance = distance, LockedTarget = locked, TargetFlag = targetFlag, CurrentSpell = spell, CurrentItem = item,
            SpellMemory = spellMemory, VampireBoon = boon, SpecialOperation = specialOperation,
            Mana = Shorts(At(new ByteReader(record, "save character"), ManaOffset), Schools),
            MaxMana = Shorts(At(new ByteReader(record, "save character"), MaxManaOffset), Schools),
        };
    }

    /// <summary>
    /// A member of a new game: its record as the roster holds it, in a slot, with its creature's moving state blank (no target, mount or ride);
    /// the walk's entry from the town places it (<c>PCMonsterEntry_</c>), as a member that comes from the town.
    /// </summary>
    // orig: PlayLocalParty_ (deep6.c): the town's records become the party's; PCMonsterEntry_ (monster.c) makes the creature afresh
    public static SavedMember MemberOf(byte[] record, int slot)
    {
        // orig: InitPCToMonster_ (monster.c); every member's creature has the height 1536
        const float MemberHeight = 1536f;
        var character = Character(new ByteReader(record, "roster character"));
        return new SavedMember(slot, character, default, default, 0, true, default, default, MemberHeight, -1, -1, -1, 0, 0, 0f, default, 0f, false)
        {
            Sheet = FightSheetReader.Parse(record), Record = record,
            Mana = Shorts(At(new ByteReader(record, "roster character"), ManaOffset), Schools),
            MaxMana = Shorts(At(new ByteReader(record, "roster character"), MaxManaOffset), Schools),
        };
    }

    /// <summary>A member's character as its record (pc, 10,232 bytes) holds it now: a record the walk laid its fields over reads as a load would read it.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the pc record read whole
    public static SavedCharacter CharacterOf(byte[] record) => Character(new ByteReader(record, "save character"));

    // orig: _pc (d6glob.c); the record's fields by rewrite/semantics/pc.csv
    private static SavedCharacter Character(ByteReader r)
    {
        var player = r.ReadInt32();
        return new SavedCharacter(
            player, At(r, NameOffset).ReadFixedString(NameBytes), At(r, GenderOffset).ReadInt16(), At(r, RaceOffset).ReadInt16(), At(r, ClassOffset).ReadInt16(),
            Shorts(At(r, AbilitiesOffset), AbilityCount), At(r, HitPointsOffset).ReadInt16(), At(r, BodySizeOffset).ReadInt16(), At(r, ModelOffset).ReadInt16(),
            Shorts(At(r, SkillsOffset), SkillCount), [.. Enumerable.Range(0, TraitWordCount).Select(i => At(r, TraitsOffset + i * sizeof(uint)).ReadUInt32())],
            At(r, LifeStateOffset).ReadInt16(), At(r, WalkSpeedOffset).ReadInt32(), At(r, GroupOffset).ReadByte(), At(r, FollowOffset).ReadByte(), At(r, PolymorphOffset).ReadUInt16());
    }

    private static ByteReader At(ByteReader r, int offset)
    {
        r.Seek(offset);
        return r;
    }

    private static int[] Ints(ByteReader r, int count)
    {
        var values = new int[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = r.ReadInt32();
        }
        return values;
    }

    private static short[] Shorts(ByteReader r, int count)
    {
        var values = new short[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = r.ReadInt16();
        }
        return values;
    }

    private static Vec3 Vector(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}

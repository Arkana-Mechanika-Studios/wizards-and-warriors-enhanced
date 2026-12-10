using System.Buffers.Binary;
using WW.Core;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Content.Saves;

/// <summary>One terrain object as a level segment keeps it.</summary>
/// <param name="Index">Its slot in the terrain object table (<c>gTerrObj</c>).</param>
/// <param name="RecordId">Its row in the prop or item table.</param>
/// <param name="IsProp">A prop; otherwise an item.</param>
/// <param name="Position">Where it is.</param>
/// <param name="Angles">Pitch, heading and roll in steps of 1/1024 of a turn.</param>
/// <param name="Frame">The model's frame (the object's +0x20).</param>
/// <param name="Visible">The object's byte +0x7D: 0 for a prop switched off.</param>
// orig: SegRead_ObjectData_ (segwrite.c); one record, as the original behaves's layout
public sealed record SegmentObject(int Index, int RecordId, bool IsProp, Vec3 Position, Vec3 Angles, int Frame, byte Visible)
{
    /// <summary>The record's extension word and its 168 bytes as read (the writer gives them back), null where none were read.</summary>
    internal (int Word, byte[] Bytes)? Extension { get; init; }

    private const int ExtensionBytes = 168, ExtensionKindAt = 4, InstanceAt = 8, InstanceExtension = 2;

    /// <summary>The item record an item's extension of kind 2 keeps (a dropped item's charges, name, enchantments and pouch key), or null.</summary>
    // orig: SegRead_ObjectData_ (segwrite.c); the extension read whole; PutItemInTheWorld_ (treasure.c) put the 86 bytes at +8
    public Core.Fight.InventoryItem? Instance
    {
        get
        {
            if (IsProp || Extension is not ({ } word, { } bytes) || word == 0 || bytes.Length < InstanceAt + MemberItemBytes.ItemBytes
                || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(ExtensionKindAt)) != InstanceExtension)
            {
                return null;
            }
            var item = new Core.Fight.InventoryItem();
            MemberItemBytes.ReadItem(bytes.AsSpan(InstanceAt, MemberItemBytes.ItemBytes), item);
            return item;
        }
    }

    /// <summary>The object with an extension of kind 2 keeping <paramref name="instance"/>, as a drop makes it: its slot, the kind, the 86 bytes at +8, zeros after.</summary>
    // orig: PutItemInTheWorld_ (treasure.c); ObjExt_Create_(obj, 2) zeroed, then the item's 86 bytes at +8
    // orig: SegWrite_ObjectData_ (segwrite.c); the 168 bytes written after hasExt
    public SegmentObject WithInstance(Core.Fight.InventoryItem instance)
    {
        var bytes = new byte[ExtensionBytes];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Index);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(ExtensionKindAt), InstanceExtension);
        MemberItemBytes.WriteItem(instance, bytes.AsSpan(InstanceAt, MemberItemBytes.ItemBytes));
        return this with { Extension = (1, bytes) };
    }
}

/// <summary>The dialogue facts of an active NPC, as far as a creature's turn reads them.</summary>
/// <param name="Creature">Its creature slot.</param>
/// <param name="TalkingTo">Whom it is in conversation with, -1 nobody (record +0x65).</param>
/// <param name="BusyTime">Above 0 it looks for no target (record +0xC0).</param>
/// <param name="Greeted">Per party member: already greeted (record +0xC4).</param>
/// <param name="BusyFor">Per party member: not to speak to it (record +0xCA).</param>
/// <param name="Wait">Per party member: how long before greeting again (record +0xD0).</param>
/// <param name="GreetRange">Its range for greeting the party, in units (record +0xE8).</param>
// orig: SegRead_NPCData_ (segwrite.c); the fields CreatureTurn reads
public sealed record SegmentNpc(int Creature, sbyte TalkingTo, int BusyTime, IReadOnlyList<byte> Greeted, IReadOnlyList<byte> BusyFor, IReadOnlyList<int> Wait, int GreetRange)
{
    // the record's script half, which SegRead_NPCData_ reads over the record NpcInitNPC_ made (it was skipped before)

    /// <summary>Its slot in the active NPCs' list (<c>ActiveNpc</c>).</summary>
    public int ActiveSlot { get; init; }
    /// <summary>Its NPC number, which the creature's must match.</summary>
    public int Number { get; init; }
    /// <summary>The purse (+32).</summary>
    public int Purse { get; init; }
    /// <summary>The stock (+108, eight kinds).</summary>
    public IReadOnlyList<short> Stock { get; init; } = [];
    /// <summary>The stock's prices (+124).</summary>
    public IReadOnlyList<int> Prices { get; init; } = [];
    /// <summary>The kinds it buys (+156).</summary>
    public IReadOnlyList<short> SellList { get; init; } = [];
    /// <summary>The run state (+100).</summary>
    public byte RunState { get; init; }
    /// <summary>It trades (+102).</summary>
    public byte Trade { get; init; }
    /// <summary>The 32 script flags (+36).</summary>
    public IReadOnlyList<short> Flags { get; init; } = [];
    /// <summary>The farewell reach (+236).</summary>
    public int ByeRange { get; init; }
    /// <summary>The idle time in seconds (+240).</summary>
    public int IdleSeconds { get; init; }
    /// <summary>The 16 event handlers (+254).</summary>
    public IReadOnlyList<short> Handlers { get; init; } = [];
    /// <summary>The dword at +288.</summary>
    public int YieldMark { get; init; }
    /// <summary>The queued acts (+516, +520).</summary>
    public IReadOnlyList<SegmentNpcAct> Acts { get; init; } = [];
    /// <summary>The waiting runs (+744, +748).</summary>
    public IReadOnlyList<SegmentNpcWait> Waits { get; init; } = [];

    /// <summary>The 224 bytes at +292 as read (no rule reads them), null where none were read.</summary>
    internal byte[]? Unread292 { get; init; }

    /// <summary>All 16 waiting entries of 18 bytes as the record holds them (the places past the count as they were left; the writer lays the waits over
    /// them), null for zeros.</summary>
    public byte[]? WaitEntries { get; init; }
}

/// <summary>One queued act of a saved NPC: its five words (by, act, resume, argument, extra) and a talk's text.</summary>
// orig: SegRead_NPCData_ (segwrite.c); the record's 14-byte entries at +0x208
public sealed record SegmentNpcAct(short By, short Act, short Resume, short Argument, short Extra, byte[]? Text);

/// <summary>One waiting run of a saved NPC: the member, the kind, where it resumes and the milliseconds left.</summary>
// orig: SegRead_NPCData_ (segwrite.c); the record's 18-byte entries at +0x2EC
public sealed record SegmentNpcWait(short Member, short Kind, short Resume, int MsLeft);

/// <summary>What the 302-byte "man" record of a saved creature holds that the walk reads.</summary>
/// <param name="HitPoints">+0x1FC.</param>
/// <param name="MaxHitPoints">+0x1FE.</param>
/// <param name="DeathState">+0x20A: 0 alive.</param>
/// <param name="Afflictions">+0x214: the fourteen afflictions.</param>
/// <param name="Action">+0x108.</param>
/// <param name="ActionArg">+0x10A.</param>
/// <param name="Gait">+0x10C.</param>
/// <param name="PhaseClock">+0x110: game time left in the action.</param>
/// <param name="ObjectFrame">The object's frame (+0x20).</param>
/// <param name="AnimSeq">+0x11C.</param>
/// <param name="AnimSeqBack">+0x11E.</param>
/// <param name="RiseLimit">+0x60.</param>
/// <param name="SinkClock">+0x64.</param>
/// <param name="FallStart">+0x68.</param>
/// <param name="MoveBudget">+0x74.</param>
/// <param name="EnchantCount">+0x138.</param>
/// <param name="EnchantTime">+0x17C: twenty words.</param>
/// <param name="FadeMode">+0x278.</param>
/// <param name="FadeLevel">+0x279.</param>
/// <param name="FadeDirection">+0x27A.</param>
/// <param name="FadeTarget">+0x27B.</param>
/// <param name="FadePeriod">+0x27C.</param>
/// <param name="FadeClock">+0x27E.</param>
/// <param name="Air">+0x284.</param>
/// <param name="AirMax">+0x288.</param>
/// <param name="AirClock">+0x28C.</param>
// orig: LoadNetManToMan_ (network.c); the offsets of its record
public sealed record SavedManRecord(
    short HitPoints, short MaxHitPoints, short DeathState, IReadOnlyList<int> Afflictions, ushort Action, short ActionArg, short Gait, uint PhaseClock, int ObjectFrame, short AnimSeq, short AnimSeqBack,
    float RiseLimit, int SinkClock, int FallStart, float MoveBudget, short EnchantCount, IReadOnlyList<int> EnchantTime, byte FadeMode, byte FadeLevel, sbyte FadeDirection, byte FadeTarget, short FadePeriod, short FadeClock,
    int Air, int AirMax, int AirClock)
{
    /// <summary>The fight's values of the record; null only where a test builds a record by hand.</summary>
    public SavedManFight? Fight { get; init; }

    /// <summary>+0x11E: the lungs' air (the creature's +0x280).</summary>
    public short Breath { get; init; }

    /// <summary>+0x120: the lungs' most (the creature's +0x282, <c>GetMaxAirSupply_</c>'s).</summary>
    public short BreathMax { get; init; }
}

/// <summary>One creature of a level segment, not of the party.</summary>
/// <param name="Slot">Its slot, 6 and up.</param>
/// <param name="RecordId">Its row in D6MONS.DAT (+0x0A).</param>
/// <param name="Position">Where it is.</param>
/// <param name="Angles">Pitch, heading and roll in steps of 1/1024 of a turn.</param>
/// <param name="AttachedItems">The item of each of its 28 attach slots, 0 none.</param>
/// <param name="AiFlags">The AI flags word.</param>
/// <param name="Visible">The object's byte +0x7D.</param>
/// <param name="WalkGoal">+0xBC.</param>
/// <param name="Man">The creature's "man" record.</param>
/// <param name="LastStep">+0x50.</param>
/// <param name="WalkDistance">+0xE4.</param>
/// <param name="LockedTarget">+0xE8.</param>
/// <param name="TargetFlag">+0xEC.</param>
/// <param name="Target">+0xF0.</param>
/// <param name="CurrentSpell">+0xF4.</param>
/// <param name="CurrentItem">+0xF8.</param>
/// <param name="Riding">+0x274, -1 none.</param>
/// <param name="Mount">+0x276, -1 none.</param>
/// <param name="MoveFlags">+0x270, low byte, and +0x271, high byte.</param>
/// <param name="PhysicsState">The object's +0x7C.</param>
/// <param name="FallTime">The object's +0x78.</param>
/// <param name="ImpulseDirection">+0x25C.</param>
/// <param name="ImpulseSpeed">+0x268.</param>
/// <param name="Offset">+0x298: the place of its object relative to its own, while AI flag is set.</param>
/// <param name="Turning">Its object's turning object as saved after the record (a ship, wreck or raft); null for any other.</param>
// orig: SegRead_MonsterData_ (segwrite.c); as the original behaves: tests: SegmentTests
public sealed record SegmentCreature(
    int Slot, int RecordId, Vec3 Position, Vec3 Angles, IReadOnlyList<short> AttachedItems, int AiFlags, byte Visible, Vec3 WalkGoal, SavedManRecord Man, Vec3 LastStep, int WalkDistance, int LockedTarget, int TargetFlag, int Target,
    int CurrentSpell, int CurrentItem, short Riding, short Mount, ushort MoveFlags, byte PhysicsState, float FallTime, Vec3 ImpulseDirection, float ImpulseSpeed, Vec3 Offset, SavedTurning? Turning)
{
    /// <summary>The fight's words the segment keeps; null only where a test builds a creature by hand.</summary>
    public SegmentFightWords? FightWords { get; init; }

    /// <summary>Its object's shadow texture (+0x7E, sign-extended): -1 none, which the load keeps.</summary>
    // orig: SegWrite_MonsterData_ (segwrite.c); as the original behaves: the object's +0x7E (sar 0x18); SegRead_MonsterData_ reads it back
    public int Shadow { get; init; } = -1;

    /// <summary>Its height over its place (+0x5C), which the load reads back over its model's.</summary>
    // orig: SegWrite_MonsterData_ (segwrite.c); as the original behaves: fwrite of gMonster +0x5C
    // orig: SegRead_MonsterData_ (segwrite.c); as the original behaves: freads it after InitMONSToMonster_ set the model's
    public float Height { get; init; }

    /// <summary>The bytes of the creature's block no rule reads, as read (the writer gives them back); null for a creature made in the world.</summary>
    internal SegmentCreatureBytes? Unread { get; init; }

    /// <summary>The mount record as the game holds it now (written in place of the read one); null: the read one, or zeros.</summary>
    public byte[]? MountRecord { get; init; }

    /// <summary>The mount record of a creature the party rides (<c>gPCMount</c> at its +0x276, 18 bytes), null where it carries no one.</summary>
    // orig: SegRead_MonsterData_ (segwrite.c); its fread of 0x12 bytes into _gPCMount when +0x276 is not -1
    public byte[]? SavedMountRecord() => Unread?.MountRecord;
}

/// <summary>
/// The parts of a saved creature's block the readers skip, kept so that the segment written again is the original's: the 28 attach flags and
/// their 168-byte extensions, the whole man record (the reader's fields are laid over it), the mount's record, +0x294.
/// </summary>
// orig: SegWrite_MonsterData_, SegRead_MonsterData_ (segwrite.c); the freads SegmentReader skips
internal sealed record SegmentCreatureBytes(byte[] AttachFlags, byte[] AttachExtensions, byte[] Man, byte[]? MountRecord, int Word294);

/// <summary>The fight's words of a saved creature outside its man record.</summary>
/// <param name="Equipment">+0x126: the weapon, the second hand's, two more, the ammunition (item kinds, -1 none).</param>
/// <param name="Inventory">+0x130: the four items it carries (negative: dropped at death only).</param>
/// <param name="ThrownWord">+0xFC.</param>
/// <param name="Damagers">+0x272: one bit per party member who hurt it.</param>
// orig: SegRead_MonsterData_ (segwrite.c); its freads into +0x126, +0x12E, +0x130, +0xFC and +0x272, as the original behaves
public sealed record SegmentFightWords(IReadOnlyList<short> Equipment, IReadOnlyList<short> Inventory, int ThrownWord, byte Damagers);

/// <summary>A creature held under ground until the party comes near.</summary>
/// <param name="Creature">Its slot.</param>
/// <param name="Radius">How near, in units.</param>
// orig: _gHoldTriggerMon, _gHoldTriggerRad (d6glob.c); MonsterEntry_ (monster.c) fills them
public readonly record struct HoldTrigger(int Creature, float Radius);

/// <summary>The saved state of one level (<c>D6SEGnn.GAM</c>, in the save's archive): its objects, creatures, active NPCs and, in <see cref="Events"/>, its doors, traps and events.</summary>
/// <param name="FirstObject">The first terrain slot the file's objects use (<c>gFirstTerrObject</c>); the ones below are the .FOL's.</param>
/// <param name="ObjectCount">The terrain object table's size (<c>gTerrObjN</c>).</param>
/// <param name="Objects">Its objects in file order.</param>
/// <param name="CreatureCount">How many creature slots are in play (<c>gCreaturesN</c>).</param>
/// <param name="HoldTriggers">The creatures held under ground.</param>
/// <param name="Creatures">Its creatures in file order.</param>
/// <param name="Npcs">Its active NPCs in file order.</param>
// orig: SegRead_Segment_ (segwrite.c); the object, monster and NPC blocks, in its order
public sealed record LevelSegment(int FirstObject, int ObjectCount, IReadOnlyList<SegmentObject> Objects, int CreatureCount, IReadOnlyList<HoldTrigger> HoldTriggers, IReadOnlyList<SegmentCreature> Creatures, IReadOnlyList<SegmentNpc> Npcs)
{
    /// <summary>Each object number's tag (<c>gOBJTag</c>, 5,360 words): the low word is its slot (a creature's for a creature), the high bits say what it is.</summary>
    // orig: SegRead_ObjectData_ (segwrite.c): the table it reads whole after gBspObjFirst
    public IReadOnlyList<int> ObjectTags { get; init; } = [];

    /// <summary>Each BSP slot's first object number (<c>gBspObjFirst</c>, 16 words): an object id n * 100000 + k is object number first[n] + k.</summary>
    // orig: SegRead_ObjectData_ (segwrite.c)
    public IReadOnlyList<int> BspObjectFirst { get; init; } = [];

    /// <summary>The level's doors, traps and events as the save left them.</summary>
    public SegmentEvents? Events { get; init; }

    /// <summary>The ids of the messages the NPCs' scripts await, as the game held them when the segment was written; null: those of the queue as read.</summary>
    public SavedMessageIds? MessageIds { get; init; }

    /// <summary>The parts of the file no rule reads, as read (the writer gives them back); null for a segment built by hand.</summary>
    internal SegmentBytes? Unread { get; init; }
}

/// <summary>
/// The parts of a segment file the readers skip: the word after the first object (<c>gBspObjNext</c>), the 32 hold slots' creatures and radii
/// whole (the original writes the stale ones past the count too), the active NPCs' table of 128 slots whole (the same), the NPC message queue's block, the spoke data's number.
/// </summary>
// orig: SegWrite_ObjectData_, SegWrite_MonsterData_, SegWrite_NPCMSGQueue_, SegWrite_EventData_ (segwrite.c)
internal sealed record SegmentBytes(int BspObjectNext, int[] HoldCreatures, float[] HoldRadii, int[] ActiveNpcs, byte[] MessageQueue, int SpokeNumber);

/// <summary>The NPCs' message ids a segment holds ahead of its message queue: the last id given and the 256 awaited ids (0 a free place) with each one's NPC.</summary>
/// <param name="Last">The last id given (<c>gMsgMDRID</c>).</param>
/// <param name="Ids">The awaited ids (<c>gMsgID</c>, 256).</param>
/// <param name="Npcs">Each place's NPC (<c>gMsgIDNPC</c>, 256): a place whose id was taken keeps its NPC.</param>
// orig: SegWrite_NPCMSGQueue_, SegRead_NPCMSGQueue_ (segwrite.c); as the original behaves: _gMsgMDRID, _gMsgID, _gMsgIDNPC (0x400 bytes each)
public sealed record SavedMessageIds(int Last, IReadOnlyList<int> Ids, IReadOnlyList<int> Npcs)
{
    /// <summary>How many ids the tables hold.</summary>
    public const int Count = 256;

    /// <summary>How many messages are queued (<c>npcMsgIDX</c>).</summary>
    public int Queued { get; init; }

    /// <summary>
    /// The queue's 129 places (<see cref="NpcMessageQueue.PlacesNow"/>), the first <see cref="Queued"/> with their texts; null: the queue's bytes as read
    /// (an empty queue writes no place).
    /// </summary>
    public IReadOnlyList<NpcMessage>? Places { get; init; }
}

/// <summary>An NPC record's 16 waiting entries between the segment's 288 bytes and the walk's entries.</summary>
// orig: SegWrite_NPCData_, SegRead_NPCData_ (segwrite.c); the 16 entries of 18 bytes at +0x2EC, whole
public static class SegmentNpcWaits
{
    private const int Entries = 16, EntryBytes = 18;

    /// <summary>The entries of the bytes as read; zeros where none were.</summary>
    public static WaitEntry[] Of(byte[]? bytes) => [.. Enumerable.Range(0, Entries).Select(i => bytes is { Length: Entries * EntryBytes } b
        ? new WaitEntry(BitConverter.ToInt16(b, i * EntryBytes), BitConverter.ToInt16(b, i * EntryBytes + 2), BitConverter.ToInt16(b, i * EntryBytes + 4),
            BitConverter.ToInt32(b, i * EntryBytes + 6), BitConverter.ToInt32(b, i * EntryBytes + 10), BitConverter.ToInt32(b, i * EntryBytes + 14))
        : default)];

    /// <summary>The bytes of the entries.</summary>
    public static byte[] Bytes(IReadOnlyList<WaitEntry> entries)
    {
        var bytes = new byte[Entries * EntryBytes];
        for (var i = 0; i < Entries && i < entries.Count; i++)
        {
            var e = entries[i];
            var at = bytes.AsSpan(i * EntryBytes);
            BitConverter.TryWriteBytes(at, e.Member);
            BitConverter.TryWriteBytes(at[2..], e.Kind);
            BitConverter.TryWriteBytes(at[4..], e.Resume);
            BitConverter.TryWriteBytes(at[6..], e.MsLeft);
            BitConverter.TryWriteBytes(at[10..], e.Word10);
            BitConverter.TryWriteBytes(at[14..], e.Word14);
        }
        return bytes;
    }
}

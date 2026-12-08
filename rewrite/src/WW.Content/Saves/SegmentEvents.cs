namespace WW.Content.Saves;

/// <summary>A trigger's run-time fields as a level segment keeps them.</summary>
/// <param name="Trigger">Its number (1-based, as in <c>D6TRIGnn.DAT</c>).</param>
/// <param name="State">The world state it watches (record +0x2E).</param>
/// <param name="Armed">+0x30: 0 off, 1 on, 0x3F a bit per party member.</param>
/// <param name="LastSeen">+0x31: the value of the watched state it last saw.</param>
/// <param name="OneShot">+0x32: it disarms itself when it fires.</param>
/// <param name="Data">+0x38, 128 bytes: the 30 parameters and the two run-time words a queued instruction uses.</param>
// orig: SegRead_EventData_ (segwrite.c); the trigger loop, as the original behaves
public sealed record SavedTrigger(int Trigger, short State, byte Armed, byte LastSeen, byte OneShot, IReadOnlyList<int> Data);

/// <summary>A bound area's run-time fields as a level segment keeps them.</summary>
/// <param name="Area">Its number (1-based).</param>
/// <param name="State">+0: the world state it sets.</param>
/// <param name="Armed">+6.</param>
/// <param name="Inside">+7: who was inside, a bit per party member.</param>
/// <param name="OneShot">+8.</param>
// orig: SegRead_EventData_ (segwrite.c); the bound-area loop, as the original behaves
public sealed record SavedBoundArea(int Area, short State, byte Armed, byte Inside, byte OneShot);

/// <summary>A special's run-time fields as a level segment keeps them.</summary>
/// <param name="Special">Its number (1-based).</param>
/// <param name="State">+0.</param>
/// <param name="Armed">+7.</param>
/// <param name="Unknown8">+8: read and written, never used by the event code.</param>
/// <param name="OneShot">+9.</param>
// orig: SegRead_EventData_ (segwrite.c); the specials' loop, as the original behaves
public sealed record SavedSpecial(int Special, short State, byte Armed, byte Unknown8, byte OneShot);

/// <summary>A switch's run-time fields as a level segment keeps them.</summary>
/// <param name="Switch">Its number (1-based).</param>
/// <param name="Target">+8: the world state it sets, or minus the trigger it runs.</param>
/// <param name="Enabled">+0x10.</param>
/// <param name="On">+0x11.</param>
/// <param name="OneShot">+0x12.</param>
/// <param name="Unlocked">+0x13.</param>
// orig: SegRead_EventData_ (segwrite.c); the switches' loop, as the original behaves
public sealed record SavedSwitch(int Switch, short Target, byte Enabled, byte On, byte OneShot, byte Unlocked);

/// <summary>A trap's run-time fields as a level segment keeps them.</summary>
/// <param name="Trap">Its slot in <c>gTrap</c> (0-based, unlike the other tables).</param>
/// <param name="Mask">+4.</param>
/// <param name="Type">+8.</param>
/// <param name="Locked">+0xC.</param>
/// <param name="Difficulty">+0x10.</param>
/// <param name="Attempts">+0x12.</param>
/// <param name="RunTime">+0x16, 6 bytes.</param>
// orig: SegRead_EventData_ (segwrite.c); the traps' loop, as the original behaves
public sealed record SavedTrap(int Trap, int Mask, int Type, short Locked, short Difficulty, short Attempts, IReadOnlyList<byte> RunTime);

/// <summary>One queued event as a level segment keeps it.</summary>
/// <param name="Slot">Its slot in the queue's table (<c>qEvent</c>, 128 slots).</param>
/// <param name="Record">Its 28 bytes as the table holds them; the pointer into the trigger's data (+4) is stale and replaced by <paramref name="Trigger"/>.</param>
/// <param name="Trigger">The trigger whose data it runs on.</param>
// orig: SegRead_EventData_ (segwrite.c); the queue's walk, as the original behaves
public sealed record SavedQueuedEvent(int Slot, IReadOnlyList<byte> Record, int Trigger)
{
    /// <summary>+0: its instruction.</summary>
    public int Code => Word(0);

    /// <summary>+8: what is left of a delay.</summary>
    public int Timer => Word(8);

    /// <summary>+0x18: in use.</summary>
    public bool Active => Record[0x18] != 0;

    /// <summary>+0x19: the delay is counting.</summary>
    public bool TimerStarted => Record[0x19] != 0;

    /// <summary>+0x1A: whom its routine runs for.</summary>
    public short Who => (short)(Record[0x1A] | Record[0x1B] << 8);

    private int Word(int at) => Record[at] | Record[at + 1] << 8 | Record[at + 2] << 16 | Record[at + 3] << 24;

    /// <summary>A queued event from its fields (the world's queue written back); the record's other bytes are 0.</summary>
    // orig: SegWrite_EventData_ (segwrite.c); the record it writes whole, laid out as the accessors above read it
    public static SavedQueuedEvent Of(int slot, int code, int timer, bool active, bool timerStarted, short who, int trigger)
    {
        var r = new byte[RecordBytes];
        Put(r, 0, code);
        Put(r, 8, timer);
        r[0x18] = (byte)(active ? 1 : 0);
        r[0x19] = (byte)(timerStarted ? 1 : 0);
        r[0x1A] = (byte)who;
        r[0x1B] = (byte)(who >> 8);
        return new SavedQueuedEvent(slot, r, trigger);
    }

    private const int RecordBytes = 28;

    private static void Put(byte[] r, int at, int value)
    {
        for (var i = 0; i < 4; i++)
        {
            r[at + i] = (byte)(value >> (8 * i));
        }
    }
}

/// <summary>A BSP entity (a door, a lift) moved away from where the level file has it.</summary>
/// <param name="Bsp">The BSP's slot in the level's list (<c>bspListBSP</c>).</param>
/// <param name="Entity">Its entity id (<c>d6entid</c>).</param>
/// <param name="Position">How far it has slid, or the angle it has turned to.</param>
/// <param name="NavPoint">A nav point it blocks or frees, 0 none.</param>
/// <param name="NavBlocked">0: the nav point's bit 0 cleared, 1 set, other values leave it.</param>
// orig: SegRead_BSPEntityData_ (segwrite.c)
public sealed record SavedEntity(int Bsp, int Entity, float Position, int NavPoint, int NavBlocked);

/// <summary>A switch's prop as a level segment keeps it.</summary>
/// <param name="ObjectId">The prop's object id.</param>
/// <param name="HidesPolygons">Its hidden polygon groups are to be applied.</param>
/// <param name="Frame">Its model's frame (the object's +0x20).</param>
/// <param name="Hidden">Per polygon group 0..3: hidden.</param>
// orig: SegRead_SwObjData_ (segwrite.c)
public sealed record SavedSwitchProp(int ObjectId, short HidesPolygons, short Frame, IReadOnlyList<byte> Hidden);

/// <summary>A trap's prop as a level segment keeps it.</summary>
/// <param name="ObjectId">The prop's object id.</param>
/// <param name="Frame">Its model's frame.</param>
/// <param name="Hidden">Its polygon group 1 is hidden.</param>
// orig: SegRead_TrObjData_ (segwrite.c)
public sealed record SavedTrapProp(int ObjectId, short Frame, int Hidden);

/// <summary>The event state of a level segment: what <c>SegRead_EventData_</c>, <c>SegRead_BSPEntityData_</c>, <c>SegRead_SwObjData_</c> and <c>SegRead_TrObjData_</c> read.</summary>
/// <param name="Triggers">The triggers' run-time fields.</param>
/// <param name="BoundAreas">The bound areas'.</param>
/// <param name="Specials">The specials'.</param>
/// <param name="Switches">The switches'.</param>
/// <param name="Traps">The traps'.</param>
/// <param name="Occupied">The level's 64 occupied slots (<c>WOccupied</c>).</param>
/// <param name="QueueHead">The first queued event, -1 none (<c>qEventHead</c>).</param>
/// <param name="QueueTail">The last (<c>qEventTail</c>).</param>
/// <param name="QueuePrevious">Each slot's previous one (<c>qPrev</c>).</param>
/// <param name="QueueNext">Each slot's next one (<c>qNext</c>).</param>
/// <param name="Queue">The queued events, in queue order.</param>
/// <param name="Entities">The BSP entities to put back.</param>
/// <param name="SwitchProps">The switches' props.</param>
/// <param name="TrapProps">The traps' props.</param>
// orig: SegRead_Segment_ (segwrite.c): its last four calls
public sealed record SegmentEvents(
    IReadOnlyList<SavedTrigger> Triggers, IReadOnlyList<SavedBoundArea> BoundAreas, IReadOnlyList<SavedSpecial> Specials, IReadOnlyList<SavedSwitch> Switches, IReadOnlyList<SavedTrap> Traps,
    IReadOnlyList<byte> Occupied, int QueueHead, int QueueTail, IReadOnlyList<short> QueuePrevious, IReadOnlyList<short> QueueNext, IReadOnlyList<SavedQueuedEvent> Queue,
    IReadOnlyList<SavedEntity> Entities, IReadOnlyList<SavedSwitchProp> SwitchProps, IReadOnlyList<SavedTrapProp> TrapProps)
{
    /// <summary>The level's sixteen occupied slots (<see cref="Occupied"/>, 64 bytes) as numbers.</summary>
    // orig: SegRead_EventData_ (segwrite.c); WOccupied is 16 ints a spoke
    public IReadOnlyList<int> OccupiedSlots() => [.. Enumerable.Range(0, OccupiedBytes / sizeof(int)).Select(i => BitConverter.ToInt32(Occupied.ToArray(), i * sizeof(int)))];

    /// <summary>The bytes of the occupied slots as the segment keeps them.</summary>
    public static IReadOnlyList<byte> OccupiedBytesOf(IEnumerable<int> slots) => [.. slots.SelectMany(BitConverter.GetBytes)];

    /// <summary>The bytes of the level's occupied slots (<c>WOccupied</c>: sixteen ints).</summary>
    public const int OccupiedBytes = 64;

    /// <summary>The level's creature slots of the random encounters, the fauna and the conjured (they were skipped); the empty ones where none were read.</summary>
    public SavedSpokeSlots Slots { get; init; } = SavedSpokeSlots.Empty;

    /// <summary>
    /// <c>gWorldItemIdx</c> and the world items (2,048 bytes) as the segment held them, kept whole: the walk's world items start from the level, so a
    /// segment written again carries them unchanged; zeros where none were read.
    /// </summary>
    // orig: SegRead_EventData_, SegWrite_EventData_ (segwrite.c); the spoke data's bytes after WOccupied (the original's empty slots are -1)
    public IReadOnlyList<byte> WorldItems { get; init; } = new byte[WorldItemBlockBytes];

    /// <summary>The bytes of <see cref="WorldItems"/>: <c>gWorldItemIdx</c> and 2,048 bytes of items.</summary>
    public const int WorldItemBlockBytes = 4 + 2048;

    /// <summary><see cref="WorldItems"/> read: <c>gWorldItemIdx</c> and the 512 object slots of <c>WorldItemList</c> (-1 free).</summary>
    public (int PurgeIndex, int[] List) WorldItemList()
    {
        var bytes = WorldItems.ToArray();
        return (BitConverter.ToInt32(bytes, 0), [.. Enumerable.Range(0, (WorldItemBlockBytes - 4) / 4).Select(i => BitConverter.ToInt32(bytes, 4 + i * 4))]);
    }

    /// <summary>The block of <see cref="WorldItems"/> for a purge's place and a list of object slots (512 at most; the rest free).</summary>
    public static byte[] WorldItemBlock(int purgeIndex, IReadOnlyList<int> list)
    {
        var bytes = new byte[WorldItemBlockBytes];
        BitConverter.TryWriteBytes(bytes.AsSpan(0), purgeIndex);
        for (var i = 0; i < (WorldItemBlockBytes - 4) / 4; i++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(4 + i * 4), i < list.Count ? list[i] : -1);
        }
        return bytes;
    }
}

/// <summary>The creature slots the level keeps for what it made: the random encounters', the fauna's and the conjured ones, each with its round's next place.</summary>
/// <param name="EncounterIndex"><c>gGenEncIdx</c>: where the encounters' purge looks next.</param>
/// <param name="Encounters"><c>gGenEncSlot</c>: 20 creature slots, -1 none.</param>
/// <param name="FaunaIndex"><c>gFaunaIdx</c>: where the fauna's purge looks next.</param>
/// <param name="Fauna"><c>gFaunaSlot</c>: 10 creature slots, -1 none.</param>
/// <param name="ConjureIndex"><c>gConjureIdx</c>.</param>
/// <param name="Conjured"><c>gConjureSlot</c>: 10 creature slots, -1 none.</param>
/// <param name="ConjureTime"><c>gConjureTime</c>: 10 words.</param>
/// <param name="ConjureTurn"><c>gConjureTurn</c>: 10 words.</param>
// orig: SegRead_EventData_ (segwrite.c)
// orig: InitGenEnc_ (genenc.c)
// the spoke data's blocks after the world items, which InitGenEnc_ empties at every load
public sealed record SavedSpokeSlots(int EncounterIndex, IReadOnlyList<short> Encounters, int FaunaIndex, IReadOnlyList<short> Fauna, int ConjureIndex, IReadOnlyList<short> Conjured,
    IReadOnlyList<int> ConjureTime, IReadOnlyList<int> ConjureTurn)
{
    /// <summary>The slots as <c>InitGenEnc_</c> leaves them: every index 0, every slot -1.</summary>
    public static SavedSpokeSlots Empty { get; } = new(0, [.. Enumerable.Repeat((short)-1, 20)], 0, [.. Enumerable.Repeat((short)-1, 10)], 0, [.. Enumerable.Repeat((short)-1, 10)],
        new int[10], new int[10]);
}

namespace WW.Content.Saves;

/// <summary>Reads the event state of a level segment (<c>D6SEGnn.GAM</c>): triggers, bound areas, specials, switches, traps, the queue, moved doors, switch and trap props.</summary>
// orig: SegRead_EventData_, SegRead_BSPEntityData_, SegRead_SwObjData_, SegRead_TrObjData_ (segwrite.c)
// the order and sizes of their freads, as the original behaves; tests: SegmentEventsTests
public static class SegmentEventsReader
{
    private const int HeaderWords = 25;
    private const int SwitchPropOffsetWord = 0, SwitchPropCountWord = 1, TrapPropOffsetWord = 2, TrapPropCountWord = 3, EntityOffsetWord = 4, EntityCountWord = 5;
    private const int SpokeDataWord = 12, TriggerOffsetWord = 14, TriggerCountWord = 15, BoundOffsetWord = 16, BoundCountWord = 17, SpecialOffsetWord = 18, SpecialCountWord = 19;
    private const int SwitchOffsetWord = 20, SwitchCountWord = 21, TrapOffsetWord = 22, TrapCountWord = 23;
    private const int TriggerDataWords = 32;
    private const int TrapRunTimeBytes = 6;
    private const int OccupiedBytes = 64, WorldItemBytes = 2048, GenEncounterBytes = 40, FaunaBytes = 20, ConjureSlotBytes = 20, ConjureTimeBytes = 40, ConjureTurnBytes = 40;
    private const int QueueSlots = 128, QueueRecordBytes = 28;
    private const int HiddenGroups = 4;

    /// <summary>Parses the event blocks of a segment file.</summary>
    public static SegmentEvents Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "level segment events");
        var h = new int[HeaderWords];
        for (var i = 0; i < h.Length; i++)
        {
            h[i] = r.ReadInt32();
        }
        var triggers = Block(r, h[TriggerOffsetWord], h[TriggerCountWord], () => new SavedTrigger(r.ReadInt32(), r.ReadInt16(), r.ReadByte(), r.ReadByte(), r.ReadByte(), Ints(r, TriggerDataWords)));
        var bounds = Block(r, h[BoundOffsetWord], h[BoundCountWord], () => new SavedBoundArea(r.ReadInt32(), r.ReadInt16(), r.ReadByte(), r.ReadByte(), r.ReadByte()));
        var specials = Block(r, h[SpecialOffsetWord], h[SpecialCountWord], () => new SavedSpecial(r.ReadInt32(), r.ReadInt16(), r.ReadByte(), r.ReadByte(), r.ReadByte()));
        var switches = Block(r, h[SwitchOffsetWord], h[SwitchCountWord], () => new SavedSwitch(r.ReadInt32(), r.ReadInt16(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()));
        var traps = Block(r, h[TrapOffsetWord], h[TrapCountWord],
            () => new SavedTrap(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadBytes(TrapRunTimeBytes)));

        r.Seek(h[SpokeDataWord]);
        r.Skip(sizeof(int));                                    // the spoke's number, checked against gSpokeNumber
        var occupied = r.ReadBytes(OccupiedBytes);
        var worldItems = r.ReadBytes(sizeof(int) + WorldItemBytes);   // gWorldItemIdx and the world items: kept whole (the walk's world items start from the level)
        var slots = new SavedSpokeSlots(r.ReadInt32(), Shorts(r, GenEncounterBytes / 2), r.ReadInt32(), Shorts(r, FaunaBytes / 2), r.ReadInt32(), Shorts(r, ConjureSlotBytes / 2),
            Ints(r, ConjureTimeBytes / 4), Ints(r, ConjureTurnBytes / 4));
        var head = r.ReadInt32();
        var tail = r.ReadInt32();
        var previous = Shorts(r, QueueSlots);
        var next = Shorts(r, QueueSlots);
        var queue = new List<SavedQueuedEvent>();
        for (int slot = head, guard = 0; slot != -1 && guard < QueueSlots; guard++)
        {
            if (slot is < 0 or >= QueueSlots)
            {
                throw r.Fail($"queued event slot {slot}");
            }
            var following = next[slot];
            var saved = r.ReadInt32();                         // the original warns when this differs and stores the record in the saved slot; the walk goes on by the links
            queue.Add(new SavedQueuedEvent(saved, r.ReadBytes(QueueRecordBytes), r.ReadInt32()));
            slot = following;
        }

        var entities = Block(r, h[EntityOffsetWord], h[EntityCountWord], () => new SavedEntity(r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32()), counted: false);
        var switchProps = Block(r, h[SwitchPropOffsetWord], h[SwitchPropCountWord], () => new SavedSwitchProp(r.ReadInt32(), r.ReadInt16(), r.ReadInt16(), r.ReadBytes(HiddenGroups)), counted: false);
        var trapProps = Block(r, h[TrapPropOffsetWord], h[TrapPropCountWord], () => new SavedTrapProp(r.ReadInt32(), r.ReadInt16(), r.ReadInt32()), counted: false);
        return new SegmentEvents(triggers, bounds, specials, switches, traps, occupied, head, tail, previous, next, queue, entities, switchProps, trapProps)
        {
            Slots = slots, WorldItems = worldItems,
        };
    }

    /// <summary>A block of records: at its offset, a count word the original only checks (when <paramref name="counted"/>), then the header's number of records.</summary>
    private static T[] Block<T>(ByteReader r, int offset, int records, Func<T> read, bool counted = true)
    {
        if (records == 0)
        {
            return [];
        }
        r.Seek(offset);
        if (counted)
        {
            r.Skip(sizeof(int));
        }
        var list = new T[records];
        for (var i = 0; i < records; i++)
        {
            list[i] = read();
        }
        return list;
    }

    private static int[] Ints(ByteReader r, int n)
    {
        var a = new int[n];
        for (var i = 0; i < n; i++)
        {
            a[i] = r.ReadInt32();
        }
        return a;
    }

    private static short[] Shorts(ByteReader r, int n)
    {
        var a = new short[n];
        for (var i = 0; i < n; i++)
        {
            a[i] = r.ReadInt16();
        }
        return a;
    }
}

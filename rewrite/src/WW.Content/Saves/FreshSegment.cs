using WW.Content.Objects;

namespace WW.Content.Saves;

/// <summary>
/// The segment of a level never visited as its load leaves it, before any creature enters: its object lists' props and items with their numbers' tags, the
/// lists' first numbers, the creature slots they fill, no creature, NPC or hold yet, and the events as their first set-up leaves them (no run-time block over
/// the level's tables, an empty queue, the trap file's records). The walk writes the level over it as the party leaves, as it does over a segment read.
/// </summary>
// orig: LoadSpokeSegment_ (d6spoke.c); InitEvents_ (events.c), InitSpokeTraps_ (traps.c), InitWorldObjects_ and the
// lists' loads (LevelObjectLoad) when SegRead_Segment_ answers -1
public static class FreshSegment
{
    private const int HoldSlots = 32, ActiveNpcWords = 128, OccupiedBytes = 64, EmptyQueue = -1;

    /// <summary>The level's segment from its object lists (<paramref name="lists"/>), its trees' count (<paramref name="firstObject"/>) and its traps' records.</summary>
    public static LevelSegment Of(int spoke, LevelObjects lists, int firstObject, IReadOnlyList<SavedTrap> traps)
    {
        var objects = lists.Entries.Where(e => e.Kind is ObjectKind.Prop or ObjectKind.Item)
            .Select(e => new SegmentObject(e.Slot, e.TypeId, e.Kind == ObjectKind.Prop, e.Position, e.Rotation, 0, (byte)(e.StartsOff ? 0 : 1))).ToList();
        var events = new SegmentEvents([], [], [], [], traps, new byte[OccupiedBytes], EmptyQueue, EmptyQueue, [], [], [], [], [], []);
        return new LevelSegment(firstObject, lists.ObjectCount, objects, lists.CreatureCount, [], [], [])
        {
            ObjectTags = lists.ObjectTags,
            BspObjectFirst = lists.BspObjectFirst,
            Events = events,
            Unread = new SegmentBytes(lists.BspObjectNext, new int[HoldSlots], new float[HoldSlots], new int[ActiveNpcWords], [], spoke),
        };
    }

    /// <summary>
    /// The segment of a level never visited with what the level left before it keeps in memory: the hold triggers' 32 slots, the active NPCs' 128 and the
    /// NPCs' message queue, which only a segment's read sets (the original writes them whole, the slots past the counts as they stand).
    /// </summary>
    // orig: SegRead_MonsterData_, SegRead_NPCData_, SegRead_NPCMSGQueue_ (segwrite.c) set them; InitMonsters_ and NpcInitSpoke_ reset
    // only the counts, and the fresh load reads no segment
    public static LevelSegment Carrying(LevelSegment fresh, LevelSegment left) => fresh.Unread is { } own && left.Unread is { } kept
        ? fresh with { Unread = own with { HoldCreatures = kept.HoldCreatures, HoldRadii = kept.HoldRadii, ActiveNpcs = kept.ActiveNpcs, MessageQueue = kept.MessageQueue } }
        : fresh;
}

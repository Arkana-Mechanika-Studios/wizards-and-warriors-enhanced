using WW.Core.Collision;
using WW.Core.Events;

namespace WW.Core.Composition;

/// <summary>A door the save left moved: put back where it was, and its nav point blocked or freed.</summary>
/// <param name="Bsp">The BSP slot.</param>
/// <param name="Entity">The entity id.</param>
/// <param name="Position">Where its track stands.</param>
/// <param name="NavPoint">A nav point index, 0 none.</param>
/// <param name="NavState">0 clears the point's closed bit, 1 sets it, other values leave it.</param>
// orig: SegRead_BSPEntityData_ (segwrite.c)
public readonly record struct StartingDoor(int Bsp, int Entity, float Position, int NavPoint, int NavState);

/// <summary>A queued event the save left under way.</summary>
/// <param name="Slot">Its queue slot.</param>
/// <param name="Code">Its instruction.</param>
/// <param name="Timer">What is left of a delay.</param>
/// <param name="Active">In use.</param>
/// <param name="TimerStarted">The delay is counting.</param>
/// <param name="Who">Whom its routine runs for.</param>
/// <param name="Trigger">The trigger whose data it runs on.</param>
// orig: SegRead_EventData_ (segwrite.c); the queue's records
public readonly record struct StartingQueuedEvent(int Slot, int Code, int Timer, bool Active, bool TimerStarted, short Who, int Trigger);

/// <summary>The level's events as a game starts them: the tables after the level's files and the save's segment, the world states, the doors.</summary>
/// <param name="Code">The event code.</param>
/// <param name="WorldStates">All 16 spokes' states (4,096 bytes).</param>
/// <param name="Triggers">The triggers, slot 0 unused.</param>
/// <param name="BoundAreas">The bound areas, slot 0 unused.</param>
/// <param name="Specials">The specials, slot 0 unused.</param>
/// <param name="Switches">The switches, slot 0 unused.</param>
/// <param name="Ids">The object ids' table.</param>
/// <param name="Doors">Each loaded BSP slot's entities and models (the same model arrays its collision holds).</param>
/// <param name="MovedDoors">The doors the save left moved.</param>
/// <param name="Holds">The held creatures: slot and radius.</param>
/// <param name="QueueHead">The queue's oldest, -1 none.</param>
/// <param name="QueueTail">Its newest.</param>
/// <param name="QueuePrevious">Its links back.</param>
/// <param name="QueueNext">Its links on.</param>
/// <param name="Queue">The queued events.</param>
// new: what InitEvents_, SetRuntimeEntities_ and SegRead_Segment_'s event blocks leave, as plain data: Core reads no file
// orig: InitEvents_ (events.c), SetRuntimeEntities_ (bspfile.c), SegRead_Segment_ (segwrite.c); what they leave
public sealed record StartingEvents(
    EventCode Code, byte[] WorldStates, EventTrigger[] Triggers, BoundArea[] BoundAreas, EventSpecial[] Specials, EventSwitch[] Switches, ObjectIds Ids,
    IReadOnlyDictionary<int, BspEntities> Doors, IReadOnlyList<StartingDoor> MovedDoors, IReadOnlyList<(int Creature, float Radius)> Holds,
    int QueueHead, int QueueTail, IReadOnlyList<short> QueuePrevious, IReadOnlyList<short> QueueNext, IReadOnlyList<StartingQueuedEvent> Queue)
{
    /// <summary>The level's occupied slots (<c>WOccupied</c>, the object slot each holds, 0 free): the sixteen of the level's spoke.</summary>
    // orig: _WOccupied (events.c); SegRead_EventData_ (segwrite.c) reads the level's sixteen
    public IReadOnlyList<int> Occupied { get; init; } = new int[EventDeedState.SlotsPerSpoke];

    /// <summary>The hull sizes a door's swept box is grown by.</summary>
    public ClipHullSizes? Hulls { get; init; }
}

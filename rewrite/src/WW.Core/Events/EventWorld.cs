using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>The object numbers of the level: an object id of the editor's lists to the slot of the object it became.</summary>
// orig: GetObjNum_ (scenload.c), _gBspObjFirst, _gOBJTag (scenload.c)
public sealed class ObjectIds(int[] bspFirst, int[] tags)
{
    private const int PerBsp = 100000, BspZeroAlias = 16;

    /// <summary>The object number of an id: below 100,000 the terrain's own; n * 100,000 + k the k-th of BSP n (16 stands for BSP 0).</summary>
    // orig: GetObjNum_ (scenload.c); as the original behaves (idiv: C division)
    public int Number(int id)
    {
        var bsp = id / PerBsp;
        if (bsp == 0)
        {
            return id;
        }
        if (bsp == BspZeroAlias)
        {
            bsp = 0;
        }
        return bspFirst[bsp] + id % PerBsp;
    }

    /// <summary>The tag of an id's object (<c>gOBJTag[GetObjNum(id)]</c>).</summary>
    public int Tag(int id) => tags[Number(id)];

    /// <summary>The tag of an id's object, 0 where the level has no such object (an id of another level: the original reads past its objects).</summary>
    public int TagOrNone(int id) => Known(id) && Number(id) is var n && n >= 0 && n < tags.Length ? tags[n] : 0;

    /// <summary>The slot the id's object holds (the tag's low word): a creature slot for a creature; slot 0 for an id the level has no object for.</summary>
    // C: an id past the level's objects (a trigger of the editor's lists that names a deleted creature) reads past gOBJTag in the original and does not stop; here it
    // C: reads as tag 0, so a RELEASEMONS of it finds no held creature and does nothing (UNCERTAIN: the byte the original reads there)
    public int Slot(int id) => ObjectRef.Of(TagOrNone(id)).Index;

    /// <summary>The creature slot the id names, -1 for an id of a prop or an item (a slot past the creature table).</summary>
    // C: the original reads past its creature table there without stopping; nothing is held, so nothing is released (UNCERTAIN: the bytes it reads)
    public int CreatureSlot(int id) => Slot(id) is var slot && (uint)slot < CreatureTable.Slots ? slot : -1;

    // the id's BSP is one the level has
    private bool Known(int id) => id / PerBsp is var bsp && (bsp == 0 || (bsp == BspZeroAlias ? 0 : bsp) < bspFirst.Length);
}

/// <summary>
/// The level's event state, one copy: the tables the event code reads and writes, the queue, the held creatures, and the frame's facts it reads. The rules are
/// <see cref="EventMachine"/>, <see cref="EventQueueRunner"/>, <see cref="EventChecks"/> and <see cref="HoldTriggers"/>.
/// </summary>
// new: gathers the globals of events.c (Trigger, BoundArea, Special, tSwitch, qEvent, evcode, WState) and the ones it reads from elsewhere into one object
public sealed class EventWorld(EventCode code, WorldStates states, CreatureTable creatures, ObjectWorld objects, ObjectIds ids, IEventSeams seams)
{
    /// <summary>The event code.</summary>
    public EventCode Code { get; } = code;

    /// <summary>The world states.</summary>
    public WorldStates States { get; } = states;

    /// <summary>The creatures.</summary>
    public CreatureTable Creatures { get; } = creatures;

    /// <summary>The objects (a creature's object carries its visibility).</summary>
    public ObjectWorld Objects { get; } = objects;

    /// <summary>The object ids.</summary>
    public ObjectIds Ids { get; } = ids;

    /// <summary>The work outside.</summary>
    public IEventSeams Seams { get; } = seams;

    /// <summary>The triggers by number; slot 0 is unused (<c>Trigger</c>, <c>gTriggerN</c> = Length - 1).</summary>
    public EventTrigger[] Triggers { get; set; } = [new()];

    /// <summary>The bound areas by number; slot 0 unused.</summary>
    public BoundArea[] BoundAreas { get; set; } = [new()];

    /// <summary>The specials by number; slot 0 unused.</summary>
    public EventSpecial[] Specials { get; set; } = [new()];

    /// <summary>The switches by number; slot 0 unused.</summary>
    public EventSwitch[] Switches { get; set; } = [new()];

    /// <summary>The queue.</summary>
    public EventQueue Queue { get; init; } = new();

    /// <summary>Detach a departing actor while preserving the player's once-only progress.</summary>
    internal void ForgetMember(int member)
    {
        Queue.ForgetMember(member);
        var player = Seams.PlayerOf(member);
        if (player >= 0)
        {
            // Mode 1 tracks who is still standing inside. A later entry is a new visit.
            foreach (var area in BoundAreas)
            {
                area.Inside = (byte)(area.Inside & ~(1 << player));
            }
        }
    }

    /// <summary>The held creatures.</summary>
    public HoldTriggers Holds { get; } = new();

    /// <summary>The party's creature slots in order (<c>gPartyI</c>, <c>gPartyN</c>).</summary>
    // orig: _gPartyI, _gPartyN (d6glob.c)
    public IReadOnlyList<int> Party { get; set; } = [];

    /// <summary>The member the player steers (<c>gPCaop</c>).</summary>
    // orig: _gPCaop (d6glob.c)
    public int Steered { get; set; }

    /// <summary>Each player's id (<c>gPlayerIds</c>); 0 no player. A single player game has only player 1.</summary>
    // orig: _gPlayerIds (deep6.c)
    public int[] PlayerIds { get; internal set; } = new int[6];

    /// <summary>Each player's steered member (<c>gPlayerPCAop</c>).</summary>
    // orig: _gPlayerPCAop (deep6.c)
    public int[] PlayerSteered { get; internal set; } = new int[6];

    /// <summary>Per member: it stands in a pool this frame (<c>PCPoolFlag</c>), set by the move code.</summary>
    // orig: _PCPoolFlag, _PCPoolTime, _PCFireFlag, _PCFireTime, _gLavaProtFlag (events.c)
    public int[] PoolFlag { get; } = new int[6];

    /// <summary>Per member: milliseconds to the pool's next effect.</summary>
    public int[] PoolTime { get; } = new int[6];

    /// <summary>Per member: it stands in fire this frame.</summary>
    public int[] FireFlag { get; } = new int[6];

    /// <summary>Per member: milliseconds to the fire's next burn.</summary>
    public int[] FireTime { get; } = new int[6];

    /// <summary>A member is protected from lava.</summary>
    public int LavaProtection { get; set; }

    /// <summary>A network game (<c>gMultiPlayer</c>), and this machine runs its world (<c>gController</c>).</summary>
    // orig: _gMultiPlayer, _gController (d6glob.c)
    public bool MultiPlayer { get; set; }

    /// <summary>This machine runs the world in a network game.</summary>
    public bool Controller { get; set; }

    /// <summary>The frame's milliseconds (<c>g_frameMS</c>).</summary>
    // orig: _g_frameMS (d6spoke.c), _gUPDFreq (monster.c), _gWorldClock (wclock.c)
    public int FrameMs { get; set; }

    /// <summary>
    /// The game's design frame in milliseconds (<c>CheckW95Msg_</c>'s time_throttle = g_frameMS / 45.0, d6win95.c): the length of every frame of the original's
    /// recordings (45 or 46 ms), and the pace the doors' steps are timed at on a shorter frame (<see cref="ShortFrame"/>).
    /// </summary>
    // new: the frame the event queue's per-frame counts are made for (D-Q14, G13: fixed in both modes; as the town's turn, original-register.md 8.20)
    public const int DesignFrameMs = 45;

    /// <summary>
    /// The frame is shorter than the design frame (a display above 22 frames a second): the event queue keeps what a frame's step falls short of, so a door
    /// moves by the time as on the design frame (<see cref="EventQueueRunner"/>, <see cref="DoorMover.KeepsFraction"/>). A frame of 0 ms (a replay's pause)
    /// and every frame of 45 ms or more run as the original's.
    /// </summary>
    public bool ShortFrame => FrameMs is > 0 and < DesignFrameMs;

    /// <summary>The update rate a speed is given in (<c>gUPDFreq</c>).</summary>
    public int UpdateRate { get; set; } = 50;

    /// <summary>The time of day as hhmm (<c>gWorldClock</c>).</summary>
    public uint TimeOfDay { get; set; }

    /// <summary>The creature the listener stands at (<c>gCamMan</c>).</summary>
    // orig: _gCamMan (d6glob.c)
    public int CameraMan { get; set; }

    /// <summary>The creatures CheckBounds_ last found inside an area (<c>bMonNum</c>, <c>bMonN</c>).</summary>
    // orig: _bMonNum, _bMonN (events.c)
    public int[] InsideBound { get; } = new int[CreatureTable.Slots];

    /// <summary>How many of <see cref="InsideBound"/> are filled.</summary>
    public int InsideBoundCount { get; set; }
}

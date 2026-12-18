namespace WW.Core.Events;

/// <summary>A segment of a dungeon spoke asked for by LOADSEGMENT: five words the loader reads at the frame's end.</summary>
/// <param name="Segment">The segment (<c>gSegLoadSeg</c>).</param>
/// <param name="Bsp">The BSP the party arrives in (<c>gSegLoadBsp</c>).</param>
/// <param name="Switch">A word for the loader (<c>gSegLoadSwitch</c>, meaning UNCERTAIN).</param>
/// <param name="Status">A word for the loader (<c>gSegLoadStatus</c>, meaning UNCERTAIN).</param>
/// <param name="Bounds">A word for the loader (<c>gSegLoadBounds</c>, meaning UNCERTAIN).</param>
// orig: _gSegLoadSeg, _gSegLoadBsp, _gSegLoadSwitch, _gSegLoadStatus
// orig: _gSegLoadBounds (d6glob.c)
public readonly record struct SegmentRequest(int Segment, int Bsp, int Switch, int Status, int Bounds);

/// <summary>One pool or fire of the level's tables: its dice or poison, what it does, and how often.</summary>
/// <param name="A">The first word (+0): a fire's dice count, a poisoned pool's power.</param>
/// <param name="B">The second word (+4): a fire's dice sides, a poisoned pool's unit.</param>
/// <param name="C">The third word (+8): a fire's dice bonus.</param>
/// <param name="Kind">What it does (+0xC): a pool 0 restores, 2 poisons, 3 restores at a cost; a fire 0 burns, 1 heals, 2 is lava.</param>
/// <param name="Period">Milliseconds between two effects on a member (+0x10).</param>
// orig: _PoolData, _FireData (events.c): 20-byte entries
public readonly record struct HazardKind(int A, int B, int C, short Kind, int Period);

/// <summary>An entry of the props' animation table: a model sequence an object plays, the object whose textures cycle, or a prop that walks to a place.</summary>
// orig: _PropAnimData (events.c), SetPropMove_, SetPropAnim_ (events.c); 28-byte entries
public sealed class PropMove
{
    /// <summary>The prop's object slot (+0).</summary>
    public int ObjectSlot;
    /// <summary>The model sequence a sequence entry plays (+4); 0 for a walk.</summary>
    public short Progress;
    /// <summary>The sequence a sequence entry goes on with, 0 none; a walk's speed (+6).</summary>
    public short Speed;
    /// <summary>What kind of entry it is (+8): 1 plays a sequence, 2 cycles <see cref="Textured"/>'s textures, 4 walks (<see cref="EventDeedState.WalkKind"/>).</summary>
    public short Kind;
    /// <summary>The object whose textures cycle (+0xC), for a textures entry.</summary>
    public Physics.WorldObject? Textured;
    /// <summary>Where it walks to (+0x10).</summary>
    public Vec3 Goal;

    /// <summary>Takes every field of <paramref name="other"/> (the original copies the 28 bytes).</summary>
    /// <param name="other">The entry copied.</param>
    public void CopyFrom(PropMove other) => (ObjectSlot, Progress, Speed, Kind, Textured, Goal) = (other.ObjectSlot, other.Progress, other.Speed, other.Kind, other.Textured, other.Goal);
}

/// <summary>
/// The game state the events' instructions write beside the event tables: the weather, the segment and the town to load, the game's end, the occupied slots,
/// the members' readied item, the pools' and fires' tables, the walking props, and the panels to draw again.
/// </summary>
// new: gathers the globals ExecuteEventCode_ (events.c) and its helpers write outside events.c's own tables
public sealed class EventDeedState
{
    /// <summary>The ready mode in which a member uses the item in its readied slot.</summary>
    public const int UseItemMode = 0x11;
    /// <summary>How many occupied slots a spoke has.</summary>
    public const int SlotsPerSpoke = 16;
    /// <summary>The game state the event code asks for to leave the level (the town, or the game's end).</summary>
    public const int LeaveLevelState = 14;
    /// <summary>How many entries the walking props' table has.</summary>
    public const int PropMoveCapacity = 0x400;
    /// <summary>The entry kind of a walk.</summary>
    public const short WalkKind = 4;
    /// <summary>The entry kind of a model sequence.</summary>
    public const short SequenceKind = 1;
    /// <summary>The entry kind of cycling textures.</summary>
    public const short TexturesKind = 2;

    /// <summary>The weather, whose kind (<c>gWeather</c>) an event writes.</summary>
    // orig: _gWeather (atmos.c)
    public Atmosphere.Weather Weather { get; init; } = new();

    /// <summary>The segment LOADSEGMENT asked for.</summary>
    public SegmentRequest Segment;

    /// <summary>The town to enter (<c>gTownNumber</c>).</summary>
    // orig: _gTownNumber (d6glob.c), _gGameState (globals.c), _gEventMovieFlag (d6spoke.c)
    public int TownNumber;

    // new: a session can receive several gate clicks before the controller finishes a frame.
    private readonly Dictionary<int, int> _towns = [];

    internal void RequestTown(int town, int player)
    {
        if (player > 0)
        {
            _towns.TryAdd(player, town);
            return;
        }
        TownNumber = town;
        GameState = LeaveLevelState;
    }

    /// <summary>Take the first town this player requested in the current frame.</summary>
    public bool TakeTown(int player, out int town) => _towns.Remove(player, out town);

    /// <summary>The game state (<c>gGameState</c>): <see cref="LeaveLevelState"/> when an event asks to leave the level.</summary>
    public int GameState;

    /// <summary>The ending's movie, 1 to 3, when ENDGAME ran (<c>gEventMovieFlag</c>).</summary>
    public int EndingMovie;

    /// <summary>The object slot in each occupied slot of every spoke, 0 free (<c>WOccupied</c>: 16 per spoke).</summary>
    // orig: _WOccupied (events.c)
    public int[] Occupied { get; } = new int[16 * SlotsPerSpoke];

    /// <summary>The level's sixteen occupied slots are set in the spoke's place (the other spokes' stay empty: one level is loaded).</summary>
    // orig: _WOccupied (events.c); SegRead_EventData_ (segwrite.c)
    public void SeedOccupied(int spoke, IReadOnlyList<int> slots)
    {
        for (var i = 0; i < SlotsPerSpoke; i++)
        {
            Occupied[(spoke * SlotsPerSpoke) + i] = slots[i];
        }
    }

    /// <summary>Each member's ready mode (<c>gPCReadyMode</c>).</summary>
    // orig: _gPCReadyMode, _gPCReadyData (d6glob.c)
    public int[] ReadyMode { get; init; } = new int[6];

    /// <summary>Each member's readied slot or target (<c>gPCReadyData</c>), -1 none.</summary>
    public int[] ReadyData { get; init; } = [-1, -1, -1, -1, -1, -1];

    /// <summary>The pools' kinds (<c>PoolData</c>), read from the EXE.</summary>
    public IReadOnlyList<HazardKind> Pools { get; set; } = [];

    /// <summary>The fires' kinds (<c>FireData</c>), read from the EXE.</summary>
    public IReadOnlyList<HazardKind> Fires { get; set; } = [];

    /// <summary>The props that walk (<c>PropAnimData</c>): the first <see cref="PropMoveCount"/> entries are in use.</summary>
    // orig: _PropAnimData, _gPropAnimN (events.c)
    public PropMove?[] PropMoves { get; } = new PropMove?[PropMoveCapacity];

    /// <summary>How many props walk (<c>gPropAnimN</c>), at most one less than the table holds.</summary>
    public int PropMoveCount;

    /// <summary>Milliseconds until the entries' next step (<c>propAnimTimer</c>).</summary>
    // orig: _propAnimTimer (events.c)
    public int PropAnimTimer;

    /// <summary>A member's panel must be drawn again (<c>gPartyU</c>): the party's flags, shared with the fight.</summary>
    // orig: _gPartyU (d6glob.c)
    public bool[] PanelDirty { get; init; } = new bool[6];
}

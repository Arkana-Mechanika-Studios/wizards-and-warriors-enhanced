namespace WW.Core.Events;

/// <summary>The world states: 256 bytes per spoke that triggers watch and the event code, bound areas, specials and switches set (<c>WState</c>).</summary>
// orig: _WState (events.c); 16 spokes of 256
public sealed class WorldStates
{
    /// <summary>States per spoke.</summary>
    public const int PerSpoke = 256;

    private readonly byte[] _states;

    /// <summary>Takes the states of all spokes (4,096 bytes, as a save holds them) and the spoke the party is on.</summary>
    public WorldStates(byte[] allSpokes, int spoke)
    {
        _states = allSpokes;
        Spoke = spoke;
    }

    /// <summary>The spoke whose states the event code reads (<c>gSpokeNumber</c>).</summary>
    public int Spoke { get; }

    /// <summary>State <paramref name="n"/> of the current spoke; the original indexes the whole array, so a state beyond 255 is a state of the next spoke.</summary>
    public byte this[int n]
    {
        get => _states[Spoke * PerSpoke + n];
        set => _states[Spoke * PerSpoke + n] = value;
    }

    /// <summary>All the bytes, for a save or a test.</summary>
    public byte[] All => _states;
}

/// <summary>A trigger: an event routine with its parameters, which a world state, a bound area, a special, a switch or the event code sets off.</summary>
// orig: _Trigger (events.c): 184-byte records read by LoadTriggerData_ (events.c)
public sealed class EventTrigger
{
    /// <summary>The words of <see cref="Data"/>: 30 parameters, then two the queued instructions use.</summary>
    public const int DataWords = 32;

    /// <summary>The routine's first instruction in the event code (+0x28, from the declaration).</summary>
    public int Code;

    /// <summary>The world state it watches (+0x2E).</summary>
    public short WatchedState;

    /// <summary>+0x30: 0 off; otherwise on (0x3F: a bit per player still to fire for).</summary>
    public byte Armed;

    /// <summary>+0x31: the watched state's value when it last looked.</summary>
    public byte LastSeen;

    /// <summary>+0x32: 0 again and again, 1 once, 2 once per player.</summary>
    public byte OneShot;

    /// <summary>+0x34: when a change of the watched state fires it: 0 any change, 1 to non-zero, 2 to zero, other never; for a bound area, 1 is once per player.</summary>
    public byte Mode;

    /// <summary>+0x38: the parameters the instructions' operands index, and at 30 and 31 the queued instructions' own words.</summary>
    public int[] Data = new int[DataWords];
}

/// <summary>Who a bound area watches.</summary>
// orig: CheckBounds_ (events.c): the switch on the record's byte +9
public enum BoundAreaWatch : byte
{
    /// <summary>Each player's steered member.</summary>
    Players = 0,

    /// <summary>The party's six slots.</summary>
    Party = 1,

    /// <summary>Every creature slot in play not marked to be left out.</summary>
    Creatures = 2,

    /// <summary>The creatures after the party.</summary>
    Others = 3,

    /// <summary>The one creature of an object id.</summary>
    OneObject = 4,

    /// <summary>Every creature slot in play.</summary>
    All = 5,
}

/// <summary>A box of the level that notes who stands in it: it sets a world state or fires a trigger.</summary>
// orig: _BoundArea (events.c): 40-byte records read by LoadBoundAreaData_ (events.c)
public sealed class BoundArea
{
    /// <summary>+0: the world state set to "someone is inside", when <see cref="Trigger"/> is not above 0.</summary>
    public short State;

    /// <summary>+4: the trigger fired for each one inside, when above 0.</summary>
    public short Trigger;

    /// <summary>+6: 0 off; otherwise on (0x3F: a bit per player).</summary>
    public byte Armed;

    /// <summary>+7: the players inside at the last look, a bit each.</summary>
    public byte Inside;

    /// <summary>+8: 0 again and again, 1 once, 2 once per player.</summary>
    public byte OneShot;

    /// <summary>+9: whom it watches.</summary>
    public BoundAreaWatch Watch;

    /// <summary>+0xC: the box's smallest corner, in the world (the loader adds the BSP's origin).</summary>
    public Vec3 Min;

    /// <summary>+0x18: the box's largest corner.</summary>
    public Vec3 Max;

    /// <summary>+0x24: the object watched by <see cref="BoundAreaWatch.OneObject"/>.</summary>
    public int ObjectId;

    /// <summary>The box test of the original: x, then y, then z, each against its smallest then its largest bound; a NaN is inside.</summary>
    // C: fcomp; jb out and fcomp; ja out: an unordered compare passes both
    public bool Contains(Vec3 p) =>
        !(p.X < Min.X) && !(p.X > Max.X) && !(p.Y < Min.Y) && !(p.Y > Max.Y) && !(p.Z < Min.Z) && !(p.Z > Max.Z);
}

/// <summary>What a special waits for.</summary>
// orig: CheckSpecials_ (events.c): the record's byte +6
public enum SpecialKind : byte
{
    /// <summary>Never true.</summary>
    None = 0,

    /// <summary>The time of day (hhmm) lies from the first argument to before the second, across midnight when the second is the smaller.</summary>
    TimeOfDay = 1,

    /// <summary>Every creature of the listed objects is dead or gone.</summary>
    ObjectsDead = 2,

    /// <summary>A member of the party carries the item.</summary>
    PartyHasItem = 3,
}

/// <summary>A condition of the level checked each frame: it sets a world state or fires a trigger.</summary>
// orig: _Special (events.c): 28-byte records read by LoadSpecials_ (events.c)
public sealed class EventSpecial
{
    /// <summary>+0: the world state set to the condition, when <see cref="Trigger"/> is not above 0.</summary>
    public short State;

    /// <summary>+4: the trigger fired while the condition holds.</summary>
    public short Trigger;

    /// <summary>+6.</summary>
    public SpecialKind Kind;

    /// <summary>+7.</summary>
    public byte Armed;

    /// <summary>+8: kept, not read by the event code.</summary>
    public byte Unknown8;

    /// <summary>+9: disarm once true.</summary>
    public byte OneShot;

    /// <summary>+0xC: the four arguments.</summary>
    public int[] Arguments = new int[4];
}

/// <summary>A lever, a gate or another thing the party switches; switches can be linked in a ring.</summary>
// orig: _tSwitch (events.c): 20-byte records read by LoadSwitches_ (events.c)
public sealed class EventSwitch
{
    /// <summary>+0: the prop's object id, or a BSP entity's key.</summary>
    public int ObjectId;

    /// <summary>The initial on bit in the level's switch table, before the saved event overlay.</summary>
    public bool InitiallyOn;

    /// <summary>+4: the next switch of its ring, 0 none.</summary>
    public int Link;

    /// <summary>+8: the world state it sets when not below 0; otherwise minus the trigger it runs.</summary>
    public short Target;

    /// <summary>+0xA: its sound record.</summary>
    public short Sound;

    /// <summary>+0xC: the item it needs.</summary>
    public short KeyItem;

    /// <summary>+0xE: 1 for a BSP entity, which has no prop to animate.</summary>
    public byte IsEntity;

    /// <summary>+0xF: 1 animates its prop, 8 hides its polygons when on, 0x10 keeps them.</summary>
    public byte Flags;

    /// <summary>+0x10.</summary>
    public byte Enabled;

    /// <summary>+0x11.</summary>
    public byte On;

    /// <summary>+0x12: disabled once used.</summary>
    public byte OneShot;

    /// <summary>+0x13.</summary>
    public byte Unlocked;
}

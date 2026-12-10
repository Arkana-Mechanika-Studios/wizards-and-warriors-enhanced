using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Composition;

/// <summary>What a started creature's object knows.</summary>
/// <param name="Position">Where the object stands.</param>
/// <param name="State">The physics state.</param>
/// <param name="FallTime">Seconds since it left the floor.</param>
/// <param name="Visible">The byte +0x7D.</param>
/// <param name="ModelLift">The model's collision lift.</param>
/// <param name="ModelRadius">The model's horizontal radius.</param>
/// <param name="OnTheGrid">It is in the object grid (AI flag 2 clear).</param>
/// <param name="ShadowGone">The save's shadow word is -1: the object loses the shadow its template gave it (<c>+0x7E</c> 0xFF).</param>
// new: what SegRead_MonsterData_ (segwrite.c) leaves in the creature's GRAPHOBJ, as plain data
public readonly record struct StartingBody(Vec3 Position, PhysicsState State, float FallTime, byte Visible, float ModelLift, float ModelRadius, bool OnTheGrid, bool ShadowGone = false);

/// <summary>A creature of the level, as a saved game has it.</summary>
/// <param name="Slot">Its slot, 6 and up.</param>
/// <param name="RecordId">Its row in D6MONS.DAT: creatures of one row share a voice record.</param>
/// <param name="Restore">Writes its saved and template fields into its slot of the table; each started game has its own table.</param>
/// <param name="Body">Its object.</param>
/// <param name="Turning">A ship's, wreck's or raft's turning object: its model, kind and saved state; null for any other creature.</param>
// new: the creature half of what SegRead_MonsterData_ (segwrite.c) and InitMONSToMonster_ (monster.c) leave in gMonster[slot], as plain data: Core reads no file
public sealed record StartingCreature(int Slot, int RecordId, Action<Creature> Restore, StartingBody Body, StartingTurning? Turning)
{
    /// <summary>Frame counts of attached animated texture sets in part order. Null means the model has no animated extension.</summary>
    public IReadOnlyList<int>? TextureFrames { get; init; }

    /// <summary>The body model's animation sets: its sequences, which the fight's animation steps through, and which are loaded; null without a model.</summary>
    public Creatures.ModelAnimations? Animations { get; init; }

    /// <summary>The object's saved frame (the man record's), where its animation stands.</summary>
    public int Frame { get; init; }

    /// <summary>The body model's attach points; null without a model.</summary>
    public Physics.ModelAttachments? Attachments { get; init; }

    /// <summary>The body model's frames' moves and turns; null without a model.</summary>
    public Physics.ModelFrameMotion? FrameMotion { get; init; }

    /// <summary>Its type's voice record's sounds by kind, empty for a type with none.</summary>
    // orig: MonRec_Load_ (monster.c); the D6MONSND record read to the type's +0x150
    public IReadOnlyList<VoiceSounds> Sounds { get; init; } = [];

    /// <summary>Its body model's polygon group count (the first part's), below which eye polygons can be shown.</summary>
    // orig: TwiddleEyes_ (monster.c); the byte its code reads through the object's model (+0x68, +0x68C, +0x88)
    public byte EyeParts { get; init; }

    /// <summary>The type record's facts a made creature's set-up reads (<see cref="Creatures.CreatureEntry"/>); null for a creature the save restores.</summary>
    public Creatures.CreatureTemplate? Template { get; init; }

    /// <summary>The item kind hanging on each of its model's 28 saved attach places, 0 none; empty for a creature made in play.</summary>
    // orig: SegRead_MonsterData_ (segwrite.c); the 28 words it hands to SegRead_SetMonAttachments_
    public IReadOnlyList<short> AttachedItems { get; init; } = [];
}

/// <summary>The turning object a creature's object is made with.</summary>
/// <param name="Model">The model its template names.</param>
/// <param name="Flags">Its kind: 2 a ship or raft, 1 a wreck.</param>
/// <param name="Saved">What the save kept of it, laid over the new one; null for a creature made in play.</param>
// orig: LoadMonsterGFX_ (monster.c); its NewRotObject_ calls; SegRead_MonsterData_ (segwrite.c); its RObj_Read_ call
public sealed record StartingTurning(TurningModel Model, uint Flags, SavedTurning? Saved);

/// <summary>One record of a level's object lists as a level never visited loads it: a prop's or item's animated textures' frame counts (each draws its first
/// frame), or a creature's entry.</summary>
/// <param name="TextureFrames">The frame counts the object's animated textures draw among, in the model's order; empty for a creature or an object without.</param>
/// <param name="Creature">The creature it makes; null for a prop or an item.</param>
// orig: LoadBspObjects_ (scenload.c); LoadPropObject_ and LoadItemObject_'s SetPropAnt_, MonsterEntry_'s call
public sealed record StartingEntry(IReadOnlyList<int> TextureFrames, StartingCreatureEntry? Creature)
{
    /// <summary>The mine groups whose items are placed after this record (the last of its building's list, level 5 only); empty for the others.</summary>
    public IReadOnlyList<StartingMineGroup> Mines { get; init; } = [];
}

/// <summary>A mine group's draws (level 5's ore piles): its props, the last added first, and the items placed on them, each on a prop drawn among those left.</summary>
/// <param name="PropSlots">The props' terrain slots, the chain's order.</param>
/// <param name="PropPlaces">The props' places as their list gives them (where a prop made no object).</param>
/// <param name="Items">The items in order: each one's slot, kind and animated textures' frame counts.</param>
// orig: MakeMineGrup_ (minegrup.c)
public sealed record StartingMineGroup(IReadOnlyList<int> PropSlots, IReadOnlyList<Vec3> PropPlaces, IReadOnlyList<(int Slot, int Kind, IReadOnlyList<int> TextureFrames)> Items);

/// <summary>A creature a level's object list makes: its slot, kind, place, angles and entry flags (the record's byte 32).</summary>
/// <param name="Slot">Its slot (<c>gCreaturesN</c> as it is made).</param>
/// <param name="Kind">Its template's record id.</param>
/// <param name="At">Its world place.</param>
/// <param name="Angles">Its angles.</param>
/// <param name="Flags"><c>MonsterEntry_</c>'s flags.</param>
// orig: LoadBspObjects_ (scenload.c); its MonsterEntry_ call (eax the slot, edx the kind, ebx the place, ecx the angles, the byte pushed)
public readonly record struct StartingCreatureEntry(int Slot, int Kind, Vec3 At, Vec3 Angles, int Flags);

/// <summary>How a terrain object finds the ground when it is placed.</summary>
/// <param name="Adjusts">It may be set on the ground at all.</param>
/// <param name="SnapsToInterior">Inside a building it goes on the floor too (prop bit 0x20).</param>
/// <param name="FollowsTerrain">It rests on four corners (prop bit 8).</param>
// orig: LoadPropObject_ (scenload.c); the stack flag and the record's bits as its code reads them
public readonly record struct GroundRule(bool Adjusts, bool SnapsToInterior, bool FollowsTerrain)
{
    /// <summary>The lift it is set on the open ground with (0 for a prop; <c>LoadItemObject_</c>'s item 128).</summary>
    // orig: LoadItemObject_ (scenload.c); its D6_AdjustBase_ with 128.0 on the open ground
    public float OutdoorLift { get; init; }
}

/// <summary>A prop or item as the level load places it.</summary>
/// <param name="Tag">The object's tag: kind and slot.</param>
/// <param name="Position">Where the record puts it.</param>
/// <param name="Angles">Pitch, heading and roll.</param>
/// <param name="ObjectFlags">Its first flag byte (+0x74).</param>
/// <param name="LightFlags">Its second flag byte (+0x75).</param>
/// <param name="Kind108">The word at +0x6C: the prop's object class.</param>
/// <param name="PropMass">A prop's mass, 0 otherwise.</param>
/// <param name="PropFloats">A prop that floats.</param>
/// <param name="ModelLift">The model's collision lift.</param>
/// <param name="ModelRadius">The model's horizontal radius.</param>
/// <param name="Visible">The byte +0x7D.</param>
/// <param name="Ground">How it finds the ground.</param>
/// <param name="Data">Its data word (<c>gTerrObjData</c>): a prop's record number, an item's kind.</param>
/// <param name="ModelHeight">Its model's height (model +0x6A0), which a box's treasure is raised by.</param>
// new: the arguments and the record bits of LoadPropObject_ and LoadItemObject_ (scenload.c), as plain data
public sealed record StartingObject(uint Tag, Vec3 Position, Vec3 Angles, byte ObjectFlags, byte LightFlags, byte Kind108, float PropMass, bool PropFloats, float ModelLift, float ModelRadius, byte Visible, GroundRule Ground,
    int Data = 0, float ModelHeight = 0f)
{
    /// <summary>The frame counts of the animated texture sets its model's parts list, in the order the load draws their first frames; empty for an object without.</summary>
    public IReadOnlyList<int> TextureFrames { get; init; } = [];
    /// <summary>The initial frame and the shared sequences of the prop model.</summary>
    public int Frame { get; init; }
    /// <summary>The model's animation ranges and loaded bits.</summary>
    public Creatures.ModelAnimations? Animations { get; init; }
    /// <summary>The number of polygon groups in the model's first linked part.</summary>
    public int Groups { get; init; }
    /// <summary>The item record a saved item's object extension of kind 2 keeps (a dropped item's), given back to its object; null none.</summary>
    public Fight.InventoryItem? Instance { get; init; }
}

/// <summary>One navigation point as the file gives it, its links made 1-based.</summary>
/// <param name="Position">Its place in the world.</param>
/// <param name="Radius">0: no limit; else the widest creature that fits.</param>
/// <param name="Links">Six links, 0 none.</param>
/// <param name="Flags">The file's flags.</param>
// orig: LoadTerrainNavPnts_ (scenload.c), ReadNavFile_ (nav_sys.c)
public readonly record struct StartingNavPoint(Vec3 Position, float Radius, IReadOnlyList<ushort> Links, NavFlags Flags);

/// <summary>An interior's navigation points and the point of each leaf.</summary>
/// <param name="Points">The points, the array's head at index 0.</param>
/// <param name="LeafToPoint">The leaf's point, 1-based; 0 none.</param>
// orig: LoadNavSystem_ (nav_sys.c)
public sealed record StartingInteriorNav(IReadOnlyList<StartingNavPoint> Points, IReadOnlyList<short> LeafToPoint)
{
    /// <summary>Each navigation id's point index (the BSP's navlookup): what an event's nav point names.</summary>
    // orig: GenerateNavLookups_ (nav_sys.c)
    public IReadOnlyDictionary<int, int> Ids { get; init; } = new Dictionary<int, int>();
}

/// <summary>The level's navigation as the files give it.</summary>
/// <param name="Terrain">The open terrain's points, the array's head at index 0.</param>
/// <param name="Interiors">Each interior's, by its number; an interior with none is left out.</param>
/// <param name="Links">The links between places.</param>
// new: what LoadTerrainNavPnts_ (scenload.c), LoadNavSystem_ (nav_sys.c) and LinkNavPoints_ (pathai.c) leave, before the level has adjusted them
public sealed record StartingNav(IReadOnlyList<StartingNavPoint> Terrain, IReadOnlyDictionary<int, StartingInteriorNav> Interiors, NavLinks Links);

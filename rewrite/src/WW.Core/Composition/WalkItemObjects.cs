using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>An item object made while the walk runs (a missile, a dropped item, a box's treasure, a dead creature's loot): its kind, its body, and its turn.</summary>
/// <param name="Slot">Its terrain object slot (the tag's low word).</param>
/// <param name="Kind">Its item kind.</param>
/// <param name="Body">Its object in the world.</param>
/// <param name="Missile">The missile's body when it was made to fly, whose orientation it is drawn with; null otherwise.</param>
// new: the walk's record of the objects CreateItemObject_ (scenload.c) makes, for the scene
public sealed record MadeItem(int Slot, int Kind, WorldObject Body, Missiles.MissileBody? Missile);

/// <summary>
/// The level's terrain objects as items part 2's rules read them (<see cref="LevelObjects"/>), kept in step with the walk's world objects: the level's own props and items
/// are filed as the load places them, and item objects are made and removed while the walk runs (missiles, drops, a box's treasure, a dead creature's loot). It answers
/// what placing items in the world asks of the objects and the level (<see cref="IWorldItemSeams"/>).
/// </summary>
// orig: _gTerrObj, _gTerrObjData, _gTerrObjN (scenload.c)
// new: the walk's single owner of them
public sealed class WalkItemObjects : IWorldItemSeams, IAttachedObjectSeams
{
    private const byte Lit = 0x80;
    private const int SnapToGround = 1, Dropped = 2, FixedItemKind = 196;
    private const byte ItemKind108 = 3;                 // LoadItemObject_: the word at +0x6C of an item's object
    private const byte LooseObjectFlags = 2;            // GraphObj_Create_: the word at +0x74 starts as 2
    private const byte Held = 1;                        // +0x74 bit 0: set while an item's object hangs on a model or flies
    private const byte NotSolidBit = 2;                 // PutItemInTheWorld_: kind 196's object loses bit 1 of +0x74
    private const float ItemRadius = 528f;              // the loaders keep 528 until a model sets its own (readable/model.c)
    private const int TagByteShift = 24;

    private readonly ObjectWorld _world;
    private readonly TerrainRegistry _registry;
    private readonly WalkLevel _level;
    private readonly WorldMover _mover;
    private readonly CreatureTable _table;
    private readonly Func<Vec3, Vec3, Vec3> _lineEnd;
    private readonly GameRandom _random;
    private readonly IReadOnlyList<ItemKind> _kindTable;
    private readonly Func<int, ModelAttachments?> _modelAttachments;    // an item model's attach points by its model number, null where it has none
    private readonly Func<int, IReadOnlyList<int>> _modelTextureFrames; // the frame counts of an item model's animated textures by its model number
    private readonly Func<int, int> _modelGroups;                       // an item model's group table length by its model number
    private readonly Dictionary<int, WorldObject> _bodies = [];
    private readonly SortedDictionary<int, MadeItem> _made = [];
    private readonly Dictionary<WorldObject, int> _kinds = [];
    private readonly HashSet<int> _removed = [];

    /// <summary>Builds the tables over the walk's world.</summary>
    /// <param name="start">The start: the item models' attach points and animated textures, the first terrain slot of the level's own objects.</param>
    /// <param name="items">The item kinds (a kind's model).</param>
    /// <param name="world">The world's objects and grid.</param>
    /// <param name="registry">The terrain's registry (the lighting and the tile lists).</param>
    /// <param name="level">The level (the interiors).</param>
    /// <param name="mover">The ground under a place.</param>
    /// <param name="table">The creature table (a creature's height).</param>
    /// <param name="lineEnd">Where a dropped item's sweep from a place toward another ends in the world.</param>
    /// <param name="random">The game's generator (a hanging object's animated textures start at frames drawn).</param>
    public WalkItemObjects(StartingGame start, IReadOnlyList<ItemKind> items, ObjectWorld world, TerrainRegistry registry, WalkLevel level, WorldMover mover,
        CreatureTable table, Func<Vec3, Vec3, Vec3> lineEnd, GameRandom random)
    {
        _random = random;
        _kindTable = items;
        _modelAttachments = start.ItemAttachments;
        _modelTextureFrames = start.ItemTextureFrames;
        _modelGroups = start.ItemPolygonGroups;
        Objects.First = start.FirstTerrainSlot;
        Attachments = new CreatureAttachments(items, this);
        _world = world;
        _registry = registry;
        _level = level;
        _mover = mover;
        _table = table;
        _lineEnd = lineEnd;
    }

    /// <summary>The rules' view of the objects.</summary>
    public LevelObjects Objects { get; } = new();

    /// <summary>The item objects that hang on the creatures' models (their weapons, shields and helmets, a thing in the hand), which fall as items.</summary>
    public CreatureAttachments Attachments { get; }

    /// <summary>A dead creature's hands are reset after its loot fell (<c>ResetMonsterWeapon_</c>, the creature rules'); null: left as they are.</summary>
    public Action<int>? WeaponsReset { get; set; }

    /// <summary>The item objects made while the walk runs that still exist, by slot (the scene draws them).</summary>
    public IReadOnlyCollection<MadeItem> Made => _made.Values;

    /// <summary>Whether a slot still holds an object (a picked-up item is gone).</summary>
    public bool Exists(int slot) => Objects[slot] is not null;

    /// <summary>The item kind of an item filed here (made in play or placed by the load), even after it left the terrain objects (an arrow stuck in a body), or -1 (the scene draws it).</summary>
    public int KindOf(WorldObject body) => _kinds.TryGetValue(body, out var kind) ? kind
        : (body.ObjectTag & ~ObjectRef.IndexMask) == CreatureAttachments.HangingTag ? (int)(body.ObjectTag & ObjectRef.IndexMask) : -1;

    /// <summary>The world object in a slot, or null.</summary>
    public WorldObject? Body(int slot) => _bodies.GetValueOrDefault(slot);

    /// <summary>
    /// Files one of the level's props or items as the load placed it, among the terrain objects (<c>gTerrObj</c>, which holds items and props): its place and turn, the tag's top byte, the prop's type bits, the data word (a prop's record,
    /// an item's kind) and its model's reach and height.
    /// </summary>
    // orig: LoadPropObject_, LoadItemObject_ (scenload.c); new: the fields of gTerrObj and gTerrObjData that traps.c and treasure.c read
    public void File(WorldObject body, Vec3 turn, int data, byte propFlags, float modelHeight)
    {
        var slot = body.Slot;
        _removed.Remove(slot);
        _bodies[slot] = body;
        _world.TerrainObjects[slot] = body;
        Objects.Data[slot] = data;
        Objects.Slots[slot] = new LevelObject(body)
        {
            Turn = turn,
            ObjectFlags = (byte)(body.ObjectTag >> TagByteShift),
            PropFlags = propFlags,
            ModelReach = body.ModelRadius,
            ModelHeight = modelHeight,
        };
        Objects.End = slot + 1 > Objects.End ? slot + 1 : Objects.End;
        // an item's data word is its kind (gTerrObjData), which KindOf answers for every item filed, not only those made in play: 1.1.2 named an item the
        // load filed (a save's dropped item) by kind -1 and crashed (issue #4)
        if (Objects.Slots[slot].IsItem)
        {
            _kinds[body] = data;
        }
    }

    /// <summary>
    /// Creates an item in the first free slot after the level's own and files it in the grid, registry and rules' tables.
    /// The loader mode controls ground placement and whether the object can fall. Kind 196 always uses mode zero.
    /// </summary>
    // orig: CreateItemObject_ (scenload.c); STAND-IN(CreateItemObject_): LevelObjects.TakeSlot supplies the slot and the scene supplies the model.
    // orig: LoadItemObject_ (scenload.c)
    public MadeItem Create(int kind, Vec3 at, Vec3 turn, bool flies, int mode = 0) => CreateIn(Objects.TakeSlot(), kind, at, turn, flies, mode);

    /// <summary>Creates an item in a given slot (one the level's load set aside: a mine group's item) and files it as <see cref="Create"/> does.</summary>
    // orig: LoadItemObject_ (scenload.c); its callers' slot (gTerrObjN)
    public MadeItem CreateIn(int slot, int kind, Vec3 at, Vec3 turn, bool flies, int mode = 0)
    {
        if (kind == FixedItemKind)
        {
            mode = 0;
        }
        if ((mode & SnapToGround) != 0)
        {
            if (_level.AreaAt(at) != -1)
            {
                var floor = _mover.AdjustBase(at, 1f);
                if ((mode & Dropped) == 0 && floor.Y < at.Y)
                {
                    at = floor;
                }
            }
            else if (at.Y == 0f)
            {
                at = _mover.AdjustBase(at, 128f);
            }
        }
        var body = new WorldObject
        {
            Position = at,
            ObjectTag = ObjectRef.Item(slot).Value,
            ObjectFlags = (byte)(LooseObjectFlags | Lit | ((mode & Dropped) == 0 ? Held : 0)),
            Flags108 = ItemKind108,
            ModelRadius = ItemRadius,
            Visible = 1,
            Heading = turn.Y,
            TileX = -1,
            Attachments = kind > 0 && kind < _kindTable.Count ? _modelAttachments(_kindTable[kind].Model) : null,
        };
        // GraphObj_Create_'s group table: group 0 shown (a book's closed cover, not every group drawn on top of each other)
        body.CreatePolygonGroups(kind > 0 && kind < _kindTable.Count ? _modelGroups(_kindTable[kind].Model) : 0, false);
        _registry.Move(body, at);
        _world.Grid.Add(body, at);
        body.SetCollisionBase(at);
        File(body, turn, kind, 0, 0f);
        var made = new MadeItem(slot, kind, body, flies ? new Missiles.MissileBody(body) : null);
        _made[slot] = made;
        return made;
    }

    /// <summary>The object in a slot leaves the world: the grid, the terrain objects and the rules' tables; an object that was there also leaves the dropped
    /// items' list. STAND-IN(Tile_RemoveObject_): it stays on its tile's list in the registry, hidden.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c)
    // its single-player path, the object's removal (Tile_RemoveObject_ is private to the registry: the object is hidden)
    // orig: DeleteTerrObject_ (treasure.c); as the original behaves: with gTerrObj[slot] set, its last loop (DelWorldItemList_ inlined) frees every
    // entry of the slot in WorldItemList
    public void Remove(int slot)
    {
        var kept = Objects[slot]?.KeptInstance;
        var existed = _world.TerrainObjects.ContainsKey(slot);
        if (existed)
        {
            _removed.Add(slot);
        }
        if (_bodies.Remove(slot, out var body))
        {
            _world.Grid.Remove(body, body.Position);
            body.Visible = 0;
        }
        _world.TerrainObjects.Remove(slot);
        Objects.Slots.Remove(slot);
        _made.Remove(slot);
        if (existed)
        {
            LeftTheWorld?.Invoke(slot);
        }
        if (kept is not null)
        {
            KeptLeft?.Invoke(kept);
        }
    }

    /// <summary>Every item of a kind made while the walk runs (a drop among them) leaves the world (<see cref="Remove"/>).</summary>
    // new: switch X4's take of a lamp lying in the world
    public void RemoveMade(int kind)
    {
        foreach (var slot in _made.Where(m => m.Value.Kind == kind).Select(m => m.Key).ToList())
        {
            Remove(slot);
        }
    }

    /// <summary>Whether the object a slot held left the world and nothing took the slot since (the level's segment no longer holds it).</summary>
    // orig: SegWrite_ObjectData_ (segwrite.c); it writes only the slots whose gTerrObj is set
    public bool WasRemoved(int slot) => _removed.Contains(slot);

    /// <summary>An object that was in the world left it (<see cref="Remove"/>): the dropped items' list frees its entries.</summary>
    public Action<int>? LeftTheWorld { get; set; }

    /// <summary>The record an object kept (a dropped item's) left the world with it (<see cref="Remove"/>): a pouch's contents may go too.</summary>
    // new: switch 2.2.4 (Inventory.Release)
    public Action<InventoryItem>? KeptLeft { get; set; }

    /// <summary>The object is set at a place and turn and put back in the lists.</summary>
    // orig: GraphObj_SetCenterRot_, Terrain_MoveObject_, AddOList_, GraphObj_CalcCollBase_; the walk's objects
    public void Settle(int slot, Vec3 place, Vec3 turn)
    {
        if (Body(slot) is not { } body || Objects[slot] is not { } o)
        {
            return;
        }
        _world.Grid.Remove(body, body.Position);
        body.Position = place;
        body.Heading = turn.Y;
        _registry.Move(body, place);
        _world.Grid.Add(body, place);
        body.SetCollisionBase(place);
        o.Turn = turn;
    }

    // ---- IWorldItemSeams ----

    /// <inheritdoc/>
    /// <remarks>Single play: this machine places items.</remarks>
    public bool MayPlace() => true;

    /// <inheritdoc/>
    public ILevelAreas Areas => _level;

    /// <inheritdoc/>
    /// <remarks>The world's clip of the item's drop (the walk's <c>ItemSweep</c>).</remarks>
    // orig: collide_seg2world_ (collide.c); C# (WorldClip.Clip)
    public Vec3 Collide(Vec3 from, Vec3 to) => _lineEnd(from, to);

    /// <inheritdoc/>
    /// <remarks>In the second liquid the place is raised to 16 above its surface and the answer is true.</remarks>
    // orig: bsp_floatlava_ (bsp.c); the leaf's contents -5, Collide_BspWaterY_ plus the float (16.0)
    public bool FloatsOnLava(int bsp, ref Vec3 at)
    {
        if (_level.LeafContents(bsp, at) != InSecondLiquid)
        {
            return false;
        }
        at = at with { Y = (float)(WaterSurface(at) + LavaFloat) };
        return true;
    }

    /// <summary>The height of the liquid's surface over a point inside an interior (<c>Collide_BspWaterY_</c>); set by the walk's composition.</summary>
    public Func<Vec3, double> WaterSurface { get; set; } = _ => 0.0;

    private const int InSecondLiquid = -5;
    private const float LavaFloat = 16f;

    /// <inheritdoc/>
    // orig: D6_AdjustBase_ (deep6.c)
    public float GroundHeight(Vec3 at, float lift) => _mover.AdjustBase(at, lift).Y;

    /// <inheritdoc/>
    public int CreateItemObject(int kind, Vec3 place, Vec3 turn, int mode) => Create(kind, place, turn, false, mode).Slot;

    /// <inheritdoc/>
    public void SettleBoxed(int slot, Vec3 place, Vec3 turn) => Settle(slot, place, turn);

    /// <inheritdoc/>
    /// <remarks>Kind 196's object loses bit 1 of +0x74; one set on lava is marked in the liquid (+0x7C bit 0x10, <see cref="PhysicsState.InLiquid"/>).</remarks>
    // orig: PutItemInTheWorld_ (treasure.c); (and byte [+0x74], 0xFE) and (or byte [+0x7C], 0x10) on the new slot's object
    public void MarkDropped(int slot, bool notSolid, bool onLava)
    {
        if (Body(slot) is not { } body)
        {
            return;
        }
        if (notSolid)
        {
            body.ObjectFlags = (byte)(body.ObjectFlags & ~NotSolidBit);
        }
        if (onLava)
        {
            body.State |= PhysicsState.InLiquid;
        }
    }

    /// <inheritdoc/>
    public void KeepInstance(int slot, InventoryItem instance)
    {
        if (Objects[slot] is { } o)
        {
            var kept = new InventoryItem();
            kept.CopyFrom(instance);
            o.ExtensionKind = LevelObject.InstanceExtension;
            o.Instance = kept;
        }
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void NewItem(int slot)
    {
    }

    /// <inheritdoc/>
    public void RemoveObject(int slot) => Remove(slot);

    /// <inheritdoc/>
    public int AttachPlaces(int mon) => CreatureBody(mon)?.Attachments?.Count ?? 0;

    /// <inheritdoc/>
    public bool Attached(int mon, int place) => CreatureBody(mon) is { } body && place < body.Parts.Length && body.Parts[place] is not null;

    /// <inheritdoc/>
    /// <remarks>
    /// The object comes off where the attach place holds it, becomes a terrain item (<see cref="LevelObjects.Adopt"/>), lies flat with the turn given, is
    /// stopped by the walls between the creature and it inside an interior, is raised to the ground where it is below it, and is filed in the world.
    /// Inside an interior it is set on the liquid's surface where it fell in lava (<see cref="FloatsOnLava"/>), and marked in the liquid (+0x7C bit 0x10).
    /// </remarks>
    // orig: AddMonTreasure_ (treasure.c); as the original behaves:
    // C: the ground is searched from a copy of the object's place (lift 128 on the open terrain, 1 inside) and only its height is taken, when above the object's
    public int DropAttached(int mon, int place, int turn)
    {
        var body = CreatureBody(mon)!;
        var fallen = body.Parts[place]!;
        body.Attachments!.TakeOff(body, place);
        var slot = Adopt(fallen, flies: false, carried: false).Slot;
        new Missiles.MissileBody(fallen).Turn(0f, turn, 0f, TrigTables.Game);     // GraphObj_UpdateMatrix_ with the pitch and the roll cleared
        var from = _table[mon].Position;
        var area = _level.AreaAt(from);
        var indoors = area != -1;
        var at = indoors ? Collide(from, fallen.Position) : fallen.Position;
        var ground = GroundHeight(at, indoors ? 1f : 128f);
        if (at.Y < ground)
        {
            at = at with { Y = ground };
        }
        if (indoors && FloatsOnLava(area, ref at))
        {
            fallen.State |= PhysicsState.InLiquid;       // the lava mark (+0x7C bit 0x10)
        }
        Settle(slot, at, new Vec3(0f, turn, 0f));
        return slot;
    }

    /// <summary>
    /// A loose object that hung on a model becomes a terrain item where it is: it takes its slot (<see cref="LevelObjects.Adopt"/>), is seen again and is
    /// filed in the world's lists; <paramref name="carried"/> keeps its flag of an object that hangs or flies (a missile's), else it is cleared.
    /// </summary>
    // orig: ATQCheck_ (atqlist.c), AddMonTreasure_ (treasure.c); what both do with an object that came off: AttachToItemObject_, the
    // flag at +0x74 and the world's lists (Terrain_MoveObject_, AddOList_, GraphObj_CalcCollBase_)
    public MadeItem Adopt(WorldObject loose, bool flies, bool carried)
    {
        var kind = (int)(loose.ObjectTag & ObjectRef.IndexMask);
        var slot = Objects.Adopt(loose);
        loose.ObjectFlags = (byte)(carried ? loose.ObjectFlags | Held : loose.ObjectFlags & ~Held);
        loose.Visible = 1;
        loose.TileX = -1;
        _registry.Move(loose, loose.Position);
        _world.Grid.Add(loose, loose.Position);
        loose.SetCollisionBase(loose.Position);
        File(loose, new Vec3(loose.Pitch, loose.Heading, loose.Roll), kind, 0, 0f);
        var made = new MadeItem(slot, kind, loose, flies ? new Missiles.MissileBody(loose) : null);
        _made[slot] = made;
        _kinds[loose] = kind;
        return made;
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void Detached(int mon, int place, int slot)
    {
    }

    /// <inheritdoc/>
    public void ResetWeapon(int mon) => WeaponsReset?.Invoke(mon);

    /// <inheritdoc/>
    /// <remarks>The model's +0x6A0 is its collision lift (half its height, Model_BoundSphere_'s collDy): the body's <see cref="WorldObject.ModelLift"/>, as
    /// <c>WalkWorld.DropPlace</c> takes it; 0 for a creature without a body. Marks 1 (mark 2): the full height it took before dropped a tall creature's loot
    /// so high that it caught on the box of a prop beside it (a tree's) and stayed in the air.</remarks>
    // orig: AddMonTreasure_, NPCGoldToBag_, DropMonReqItems_ (treasure.c); as the original behaves: fadd [model + 0x6A0]
    public float ModelHeight(int mon) => CreatureBody(mon)?.ModelLift ?? 0f;

    /// <inheritdoc/>
    /// <remarks>The purse of the NPC's record; a creature without one carries none (the original reads through its null record).</remarks>
    public int NpcGold(int mon) => _table[mon].Mind?.Purse ?? 0;

    /// <inheritdoc/>
    public void SetNpcGold(int mon, int gold)
    {
        if (_table[mon].Mind is { } mind)
        {
            mind.Purse = gold;
        }
    }

    // ---- IAttachedObjectSeams ----

    /// <inheritdoc/>
    public WorldObject? CreatureBody(int mon) => _world.CreatureObjects.GetValueOrDefault(mon);

    /// <inheritdoc/>
    /// <remarks>
    /// The loose object is not in the world's lists; the scene draws it at its parent's attach place. Each animated texture of the model starts at a frame
    /// drawn (the draws are the game's; the frames are the drawing's). UNCERTAIN: the original adds the animated textures to a model only where this path
    /// loads it first; a model another path loaded would draw none.
    /// </remarks>
    public WorldObject MakeObject(int model)
    {
        var frames = _modelTextureFrames(model);
        var body = new WorldObject { ObjectFlags = LooseObjectFlags, ModelRadius = ItemRadius, TileX = -1, Attachments = _modelAttachments(model), TextureFrames = frames, TexturePhases = LevelLoadDraws.PropTextures(frames, _random) };
        // GraphObj_Create_'s group table, group 0 shown
        body.CreatePolygonGroups(_modelGroups(model), false);
        return body;
    }

    /// <inheritdoc/>
    public WorldObject MakeBareObject(int model) =>
        new() { ObjectFlags = LooseObjectFlags, ModelRadius = ItemRadius, TileX = -1, Attachments = _modelAttachments(model) };

    /// <inheritdoc/>
    public void FreeObject(WorldObject freed) => _kinds.Remove(freed);
}

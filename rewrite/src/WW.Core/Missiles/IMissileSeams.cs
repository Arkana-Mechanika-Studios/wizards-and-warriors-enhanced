using WW.Core.Physics;

namespace WW.Core.Missiles;

/// <summary>The part of <see cref="IMissileSeams"/> the composition answers outside the ported C# (the level, the objects, the network, the effects); <c>PortedMissileSeams</c> passes these calls on.</summary>
// new: the missiles' seams the fight's C# does not answer (missile.c)
public interface IMissileWorldSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>Whether an object's model has the attach point (<paramref name="part"/> is the byte the original passes).</summary>
    // orig: GraphObj_ValidAttach_ (graphobj.c) seam: the model's attach points
    bool HasAttach(WorldObject obj, int part);

    /// <summary>Where an object's attach point is in the world.</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c) seam: the model's frame data
    Vec3 AttachPoint(WorldObject obj, int part);

    /// <summary>The object leaves the grid of objects at its position.</summary>
    // orig: RemOList_ (olist.c) seam; C#: ObjectGrid.Remove
    void Unlist(WorldObject obj);

    /// <summary>The object joins the grid of objects at its position.</summary>
    // orig: AddOList_ (olist.c) seam; C#: ObjectGrid.Add
    void List(WorldObject obj);

    /// <summary>The terrain's registry follows the object to its position.</summary>
    // orig: Terrain_MoveObject_ (terrain.c) seam; C#: TerrainRegistry.Move
    void TerrainFollows(WorldObject obj);

    /// <summary>The line from <paramref name="from"/> to <paramref name="to"/> against the level (sliding, hull 0, no rules): its flags, 4 when terrain is in the way; <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHit_ (collide.c) seam; C#: StraightLine.Hit, behind a concrete class
    int LevelHit(Vec3 from, ref Vec3 to);

    /// <summary>
    /// The swept line of an object through the level's objects and the interiors' models (the reach factors 1 and 1): the met object's tag (a creature's has the bit
    /// 0x20000000), -1 a solid hit, 0 nothing; <paramref name="to"/> may be cut short.
    /// </summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c) seam: the object lists' and the BSP's walk; its test is Missile_Model_Collide_ (smcoll.c)
    int ObjectSweep(WorldObject obj, Vec3 from, ref Vec3 to, bool outside, int shooter, int target, int how);

    /// <summary>A party slot's group: the byte two members must share to stand for each other.</summary>
    // orig: SM_Model_Collide_ (smcoll.c); its read of pc +0x2758 (SpellWorld's, until it moves onto PartyMember) seam
    int PartyGroup(int member);

    /// <summary>A new item object of a kind, at a place, turned by the angles: the object and its number among the terrain objects.</summary>
    // orig: CreateItemObject_ (scenload.c) seam: the item's object and model
    MissileBody CreateItemObject(int kind, Vec3 at, Vec3 angles, out int number);

    /// <summary>The object's drawing origin is put at an attach point (-1 none); it may move the object.</summary>
    // orig: GraphObj_SetOrigin_ (graphobj.c) seam: the model's frame data
    void SetDrawingOrigin(MissileBody body, int attach);

    /// <summary>
    /// The object stops being a terrain object: its number leaves the terrain tables, it leaves the grid, its BSP leaf and its tile, and the record number it
    /// held there is returned.
    /// </summary>
    // orig: Missile_Attach_ (missile.c);: _gTerrObj, _gTerrObjData, _gTerrObjExt (scenload.c), RemOList_ (olist.c),
    // orig: bsp_remove_object_ (bspobj.c), Tile_RemoveObject_ (terrain.c) seam: the world's item tables and the registry
    uint LeaveTerrain(MissileBody body, int number);

    /// <summary>The object is attached to another's attach point.</summary>
    // orig: GraphObj_AttachObject_ (graphobj.c) seam: the model
    void Attach(WorldObject to, int part, WorldObject obj);

    /// <summary>The item lies in the world as an item on the ground.</summary>
    // orig: AddWorldItemList_ (treasure.c) seam: the world's items
    void LieInWorld(int number);

    /// <summary>The sequence a creature falls dead with, from its model's set.</summary>
    // orig: Anim_DeadDown_ (asets.c) seam: the animation set
    int DeadDownSequence(int mon, int sequence);

    /// <summary>The hit's line is shown.</summary>
    // orig: CombatMessage_ (combat.c), OutputRDMsg_ (combat.c) seam: messages
    void ShowMessage();

    /// <summary>The thrown weapon comes back to its thrower's hand.</summary>
    // orig: OpReturnItem_ (combat.c) seam: the world's item tables and the inventory
    void ReturnItem(int mon, uint tag);

    /// <summary>The spell lands at a place.</summary>
    // orig: SpellCollide_ (combat.c) seam; C#: SpellCollide, given the place rather than a creature's
    void SpellBursts(int spell, int caster, int target, in Vec3 place);

    /// <summary>An explosion's visual at a place.</summary>
    // orig: SpellEff_CreateExplosion_ (spelleff.c) seam: presentation
    void Explode(int effect, Vec3 at);

    /// <summary>The network is told of an explosion and its sound.</summary>
    // orig: NetMsg_EFX_ (network.c), NetMsg_SFX_Ex_ (network.c) seam
    void ExplosionTold(int effect, Vec3 at, int owner, int target, int spell);

    /// <summary>The network is told a new item object exists.</summary>
    // orig: NetMsg_NEWITEM_ (network.c) seam
    void ItemCreatedTold(int number);

    /// <summary>The network is told a missile starts (on) or stops flying.</summary>
    // orig: NetMsg_NEWMISSILE_ (network.c) seam
    void MissileTold(int number, bool on);

    /// <summary>The network is told where a missile is.</summary>
    // orig: NetMsg_MSLMOVE_ (network.c) seam
    void MissileMovedTold(int number);

    /// <summary>The network is told of a missile's drawing origin.</summary>
    // orig: NetMsg_MSLORIGIN_ (network.c) seam
    void MissileOriginTold(int number, int attach);

    /// <summary>The network is told a missile sticks in a creature.</summary>
    // orig: NetMsg_MSLATTACH_ (network.c) seam
    void MissileAttachedTold(int number, int mon, int part);

    /// <summary>The network is told a terrain object is gone.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c) seam
    void ObjectDeletedTold(int number);
}

/// <summary>
/// What a missile's flight calls and does not own: the models' attach points, the object lists and the terrain's registry, the line test against the level and
/// the sweep against objects, making and placing item objects, the hit itself and the bomb's spell, messages, explosions and the network. Each call stands where the
/// original makes it, with the arguments it passes.
/// </summary>
// new: the boundary of missile.c and ExecMissileBomb_ (combat.c)
public interface IMissileSeams : IMissileWorldSeams
{
    /// <summary>A deed is queued for when the creature's animation reaches its frame.</summary>
    // orig: ATQAnimEvent_ (atqlist.c) seam; C#: AttackQueue.AddEvent
    void QueueEvent(int mon, int sequence, int target, int deed, int argument);

    /// <summary>The missile reaches a creature: 0 nothing could happen, 1 nothing happened, 2 the hit was resolved.</summary>
    // orig: ExecMissile_ (combat.c) seam; C#: BlowLanding.LandMissile
    int LandMissile(int shooter, int target, int end, in Fight.BlowLanding.MissileHit hit);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }
}

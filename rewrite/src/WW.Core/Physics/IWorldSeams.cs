namespace WW.Core.Physics;

/// <summary>The globals a world clip reads in the original, passed by name.</summary>
// orig: collide_seg2world_ (collide.c); g_SlopeCorrect, g_fakeplane, g_bSpecialHit; tests: WorldMoveOracleTests
public readonly record struct ClipOptions(bool SlopeCorrect = false, bool FakePlane = false, bool SpecialHit = false);

/// <summary>What a world clip answers; in the original most of this is left in globals.</summary>
// orig: collide_seg2world_ (collide.c); g_clipflags, g_floorType, g_floorBSP, g_floorDist, g_floorVec, g_vSpecialDir; tests: WorldMoveOracleTests
public readonly record struct ClipResult(int Returned, Vec3 End, int ClipFlags, int FloorType, int FloorBsp, float FloorDistance, Vec3 FloorNormal, Vec3 SpecialDirection)
{
    /// <summary>The segment ends inside solid space.</summary>
    public bool EndsInSolid => (Returned & 4) != 0;
}

/// <summary>What the object test answers.</summary>
// orig: ObjectCollision_f_ (obj_phys.c); its return, the object's collision base, g_ohit_top; tests: WorldMoveOracleTests
public readonly record struct ObjectHit(int Result, Vec3 CollisionBase, bool LandedOnTop, bool HitFromBelow = false);

/// <summary>
/// Everything the move chain calls outside <see cref="WorldMover"/> and the push code. the world clip, the object tests and the push are C#
/// (<see cref="WorldClip"/>, <see cref="ObjectCollider"/>, <see cref="Pusher"/>), the ground probe, the leaf and both water queries, wall climbing; the rest
/// are seams, explicit inputs the oracle answers from the recording. The calls go through here so that each can be
/// compared where it happens.
/// </summary>
// new: names what the world_move_ chain calls; replaces direct calls in the original
public interface IWorldSeams
{
    /// <summary>Clips a segment against the world.</summary>
    // orig: collide_seg2world_ (collide.c); C#: WorldClip
    ClipResult Clip(Vec3 from, Vec3 to, bool slides, float stepUp, ClipOptions options, bool forceGround = false);

    /// <summary>
    /// Tests the object against the other objects. With <paramref name="forgetLanding"/> the mark of a landing on an object is cleared before the test,
    /// as the creatures' move clears it: without a hit the test leaves the mark as it was.
    /// </summary>
    // orig: ObjectCollision_f_ (obj_phys.c); C#: ObjectCollider.Slide
    // orig: world_move_ (wcoll.c); its store of 0 to g_ohit_top, before the call on the monster path only
    ObjectHit HitObjects(WorldObject moving, Vec3 baseBefore, bool onTile, bool forgetLanding = false);

    /// <summary>Pushes what stands in the way; may change the mover's state and the push list.</summary>
    // orig: PushObjects_ (pushy.c); C#: Pusher
    void Push(WorldObject moving, Vec3 by, WorldMover mover);

    /// <summary>Tests an object against the others and stops it at the first it meets.</summary>
    // orig: ObjectCollision_nof_ (obj_phys.c); C#: ObjectCollider.Stop
    ObjectHit Stop(WorldObject moving, Vec3 baseBefore, bool onTile);

    /// <summary>The push code moves an object of a stack through the world: the move step again, from inside a move.</summary>
    // orig: world_move_ (wcoll.c) as push_MoveStackItem_ (pushy.c) calls it; C#: WorldMover.Move with the mover's frame
    void MoveFromPush(MoveRequest request, WorldMover mover);

    /// <summary>A pushed creature's mount word is passed on.</summary>
    // orig: SetMonsterMount_ (monster.c) seam
    void Mount(int slot, short mount);

    /// <summary>A party member on a turning object's ladder: the climbing speed, or null: <see cref="TurningObjects.LadderSpeed"/>.</summary>
    // orig: RotObjectLadder_ (rotobj.c); C#: TurningObjects.LadderSpeed
    float? LadderSpeed(MoveRequest request);

    /// <summary>Whether a creature at a wall can climb it: <see cref="WallClimb.CanClimb"/>.</summary>
    // orig: CanClimbWall_ (wcoll.c); C#: WallClimb
    bool CanClimbWall(MoveRequest request, float yAfterSlope);

    /// <summary>The position at a height over the floor: <see cref="WorldMover.AdjustBase"/> of the mover that asks.</summary>
    // orig: D6_AdjustBase_ (deep6.c); C#: WorldMover.AdjustBase
    Vec3 AdjustBase(Vec3 position, float height, WorldMover mover);

    /// <summary>The BSP area holding a point, or -1 outdoors.</summary>
    // orig: InBSPArea_ seam
    int AreaAt(Vec3 position);

    /// <summary>The contents of the leaf at a point in an interior: <see cref="BspArea.ContentsAt"/>.</summary>
    // orig: bsp_getleafcontents_ (bsp.c); C#: BspArea.ContentsAt
    int LeafContents(int area, Vec3 point);

    /// <summary>The water surface over a point in an interior (a float's value): <see cref="WorldClip.WaterSurface"/>.</summary>
    // orig: Collide_BspWaterY_ (collide.c); C#: WorldClip.WaterSurface
    double BspWaterY(Vec3 point);

    /// <summary>Whether a point is in the terrain's water; the surface comes back: <see cref="TerrainWater.IsUnderwater"/> at the frame's wave phase.</summary>
    // orig: Terrain_IsUnderwater_ (terrain.c); C#: TerrainWater.IsUnderwater
    bool IsUnderTerrainWater(Vec3 point, out float surface);

    /// <summary>A world point in a BSP's model space.</summary>
    // orig: World2BspTrans_; C#: BspArea.ToBsp
    Vec3 ToModel(int bsp, Vec3 point);

    /// <summary>A model-space point back in the world.</summary>
    // orig: Bsp2WorldTrans_; C#: BspArea.ToWorld
    Vec3 ToWorld(int bsp, Vec3 point);

    /// <summary>The object leaves the object grid.</summary>
    // orig: RemOList_; C#: ObjectGrid.Remove
    void LeaveGrid(WorldObject moving, Vec3 position);

    /// <summary>The object enters the object grid.</summary>
    // orig: AddOList_; C#: ObjectGrid.Add
    void EnterGrid(WorldObject moving, Vec3 position);

    /// <summary>The object is filed on its terrain tile or in its interior's leaf, and lit from there: <see cref="World.TerrainRegistry.Move"/>.</summary>
    // orig: Terrain_MoveObject_ (terrain.c); C#: TerrainRegistry
    void MoveOnTerrain(WorldObject moving, Vec3 position);

    /// <summary>A ship or a creature built as a turning object moves its own way: <see cref="TurningMover.Move"/> with the mover's frame and push list.</summary>
    // orig: move_RObj_, move_Warship_, move_NormalRot_ (wcoll.c); C#: TurningMover
    void MoveTurningBody(MoveRequest request, WorldMover mover);

    /// <summary>A creature turns towards a heading at its own rate (a ship that ran aground turns away).</summary>
    // orig: MonsterRotate_ (monster.c) seam
    // orig: WarshipRotate_ (monster.c)
    // the creature's AI turning, which may turn a ship's model and what it carries (WarshipRotate_)
    void TurnCreature(int slot, int heading);
}

using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>An interior of the level, as the world clip moves through it: its collision BSP and where it stands in the world.</summary>
/// <param name="Mover">The BSP's collision, with its models as they stand now.</param>
/// <param name="Offset">Where the BSP's origin lies in the world (BSPFILE +0x118EC); BSP units are a sixteenth of world units.</param>
// new: names what World2BspTrans_ and Bsp2WorldTrans_ read of a BSPFILE
public sealed record BspArea(BspMover Mover, Vec3 Offset)
{
    /// <summary>Each visible leaf's ambient light (leaf +24, the file's first ambient level); empty when not given. Its length is the BSP's leaf count.</summary>
    // orig: set_ambient_light_ (bspobj.c); what it reads of BSPFILE +0x24 (leafs, 28 bytes each)
    public byte[] LeafLights { get; init; } = [];

    private const float WorldToBsp = 0.0625f;
    private const float BspToWorld = 16f;

    /// <summary>A world point in the BSP's space.</summary>
    // orig: World2BspTrans_ (bspfile.c); checked against the original; tests: WorldMoveOracleTests
    public Vec3 ToBsp(Vec3 world) => VectorMath.Scale(VectorMath.Delta(Offset, world), WorldToBsp);

    /// <summary>A BSP point back in the world.</summary>
    // orig: Bsp2WorldTrans_ (bspfile.c); checked against the original; tests: WorldMoveOracleTests
    public Vec3 ToWorld(Vec3 bsp) => VectorMath.Sum(Offset, VectorMath.Scale(bsp, BspToWorld));

    /// <summary>The contents code of the visible tree's leaf that holds a world point: open air, water, lava, solid.</summary>
    // orig: bsp_getleafcontents_ (bsp.c); checked against the original; tests: WorldMoveOracleTests
    public int ContentsAt(Vec3 world) => Mover.Hull.LeafContents[HullQueries.DrawLeafAt(Mover.Hull, ToBsp(world))];

    /// <summary>Whether a world point is in open air of the level's own model (model 0, hull 1).</summary>
    // orig: ValidBSPPoint_ (collisio.c), World2BspTrans_ (bspfile.c); the pair as CanClimbWall_ calls them; tests: WorldMoveOracleTests
    public bool IsOpenAt(Vec3 world) => HullQueries.IsValidPoint(Mover.Hull, LevelModel, ToBsp(world));

    /// <summary>Whether the straight way between two world points through the level's own model meets no wall; a start outside open air sees through.</summary>
    // orig: bsp_cansee_ (nav_sys.c); checked against the original; tests: WorldMoveOracleTests
    // C: both points to the BSP's space, then StopAtBSPCollision_ on model 0; its answer is the only result, the end it moves is dropped
    public bool CanSee(Vec3 from, Vec3 to, SegmentTrace trace)
    {
        var end = ToBsp(to);
        return !HullQueries.StopAtCollision(Mover.Hull, LevelModel, ToBsp(from), ref end, trace);
    }

    private const int LevelModel = 0;
}

/// <summary>What the movement left in the floor globals: <c>g_floorType</c>, <c>g_floorVec</c>, <c>g_floorDist</c>.</summary>
/// <param name="Type">1 when a floor was hit.</param>
/// <param name="Normal">The floor plane's normal, in the space of the BSP it belongs to.</param>
/// <param name="Distance">The floor plane's distance.</param>
// new: names three globals of bsp_phys.c that a BSP move writes on a floor hit and the physics reads later
public readonly record struct FloorContact(int Type, Vec3 Normal, float Distance);

/// <summary>What a pass against the turning objects left: the end, the clip's flag byte and the floor globals.</summary>
// orig: collide_seg2world_ (collide.c); its loop over GatherRotObjects_ (rotobj.c), as the original behaves
public readonly record struct TurningPass(Vec3 End, byte Flags, FloorContact Floor);

/// <summary>
/// What the world clip reads of the level: static level data (which interior holds a point, the BSPs, the terrain) and the turning objects. The interior
/// lookups, the special move and the turning objects' pass are C#; they stay here as the places the oracle compares them.
/// </summary>
// new: names the seams of collide_seg2world_ (collide.c) that stay open (stateful-chain.md)
public interface IClipLevel
{
    /// <summary><c>g_bspmaptype</c>: the level has interiors.</summary>
    bool HasInteriors { get; }

    /// <summary><c>g_terrainmaptype</c>: the level has an outdoor map.</summary>
    bool HasTerrain { get; }

    /// <summary>The outdoor map, when <see cref="HasTerrain"/>.</summary>
    TerrainTiles? Terrain { get; }

    /// <summary>The interior holding a point, or -1.</summary>
    // orig: InBSPArea_ (collisio.c) seam
    int AreaAt(Vec3 position);

    /// <summary>The interior whose map rectangle holds a point, or -1.</summary>
    // orig: InBSPBounds_ (collisio.c) seam
    int AreaBoundsAt(Vec3 position);

    /// <summary>An interior by its number.</summary>
    // orig: collide_seg2world_ (collide.c); its bspListBSP[area]
    BspArea Area(int index);

    /// <summary>The pass against the turning objects near the segment: <see cref="TurningObjects.Pass"/>; null when none is near.</summary>
    // orig: GatherRotObjects_ (rotobj.c) and the loop after it in collide_seg2world_; C#: TurningObjects.Pass
    TurningPass? PassTurningObjects(WorldClip clip, Vec3 from, Vec3 start, Vec3 to, float stepUp, bool slides, byte flags, SlideRules rules);

    /// <summary>The special mover in an interior, which also says which way to push off a wall: <see cref="BspMover.MoveSpecial"/> on that interior.</summary>
    // orig: ep_Move_Special_ (bsp_phys.c); C#: BspMover.MoveSpecial
    SpecialMoveResult MoveSpecial(int area, Vec3 from, Vec3 to, int hullNumber, SlideRules rules);
}

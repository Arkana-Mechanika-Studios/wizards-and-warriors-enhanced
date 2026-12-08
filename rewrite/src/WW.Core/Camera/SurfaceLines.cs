using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Camera;

/// <summary>What a line that stops at a liquid's surface, or at open air, reads of the level.</summary>
// new: names the seams of CameraHitWater_, CameraHitAir_ and IsLiquid_ (collide.c) beyond CameraHit_'s
public interface ISurfaceLineLevel : IStraightLineLevel
{
    /// <summary><c>g_bspmaptype</c>: the level has interiors.</summary>
    bool HasInteriors { get; }

    /// <summary><c>g_terrainmaptype</c>: the level has an outdoor map.</summary>
    bool HasTerrain { get; }

    /// <summary>The interior whose map rectangle holds a point, or -1.</summary>
    // orig: InBSPBounds_ (collisio.c) seam
    int AreaBoundsAt(Vec3 position);

    /// <summary>A tile's kind of water (0 dry), by its tile x and z.</summary>
    // orig: Terrain_XYToTile_ (terrain.c) seam; the tile's byte +0x18
    byte TileWater(int x, int z);

    /// <summary>The still height of a kind of water (<c>gWaterTables[kind]</c>'s first word).</summary>
    // orig: _gWaterTables (terrain.c)
    int WaterBase(int kind);

    /// <summary>The contents of an interior's leaf at a world point (-3 water, -5 the second liquid, -1 open).</summary>
    // orig: bsp_getleafcontents_ (bspfile.c) seam
    int LeafContents(int area, Vec3 point);

    /// <summary>Whether a point is under the outdoor water.</summary>
    // orig: Terrain_IsUnderwater_ (terrain.c) seam
    bool IsUnderTerrainWater(Vec3 point);

    /// <summary>A move through a BSP (an interior, a turning object's model), stopping as told.</summary>
    // orig: ep_Move_ (bsp_phys.c) seam; C#: WorldClip.MoveIn, with gbsp_HitType as the stop
    MoveResult MoveThrough(BspMover mover, Vec3 start, Vec3 end, int hull, HullStop stop);

    /// <summary>The line against the outdoor ground; <paramref name="to"/> becomes where it stopped.</summary>
    // orig: CameraTerrainHit_ (collide.c) seam; C#: StraightLine.GroundHit
    bool GroundHit(Vec3 from, ref Vec3 to);
}

/// <summary>
/// The spells' lines that meet a liquid: one that stops at water (rock, a liquid's leaf, the outdoor water's surface, or at once when it starts under that
/// surface) and one that stops at open air (a bubble rising to the surface); and whether a point is in a liquid. A line runs through the interior its start is
/// in (or, from outdoors, the one whose rectangle holds its end), the turning objects, then the outdoor water and ground. The result bits are
/// <see cref="StraightLine"/>'s, but bit 2 says the end lay in an interior's rectangle.
/// </summary>
// orig: CameraHitWater_, CameraHitAir_, IsLiquid_ (collide.c); as the original behaves
// C: every caller passes slide 0 (xor ecx, ecx), so ep_Move_f_'s branch (and its numpp, ppflag reset) is never taken: only ep_Move_'s is ported
public sealed class SurfaceLines(ISurfaceLineLevel level, WorldClip clip)
{
    private const int InWater = -3, InSecondLiquid = -5, Outside = -1;
    private const int TurningObjectHull = 1, TileShift = 10, WaterKinds = 7, SharedKind = 1;
    private const byte WallFlag = 1, GroundFlag = 2, UnderSurface = 8;

    /// <summary>The line stops at rock or a liquid; <paramref name="to"/> becomes where it stopped. <paramref name="hull"/>: the interior's hull (callers give 0).</summary>
    // orig: CameraHitWater_ (collide.c); as the original behaves
    public int WaterHit(Vec3 from, ref Vec3 to, int hull) => Hit(from, ref to, hull, water: true);

    /// <summary>The line stops at rock or open air (and at the outdoor water's surface); <paramref name="to"/> becomes where it stopped.</summary>
    // orig: CameraHitAir_ (collide.c); as the original behaves
    public int AirHit(Vec3 from, ref Vec3 to, int hull) => Hit(from, ref to, hull, water: false);

    /// <summary>Whether a point is in water or the second liquid: an interior's leaf (the one it is in, or whose rectangle holds it), else the outdoor water.</summary>
    // orig: IsLiquid_ (collide.c); as the original behaves
    public bool IsLiquid(Vec3 at)
    {
        var area = level.AreaAt(at);
        if (area == Outside)
        {
            area = level.AreaBoundsAt(at);
        }
        if (area == Outside)
        {
            return level.IsUnderTerrainWater(at);
        }
        var contents = level.LeafContents(area, at);
        return contents == InWater || contents == InSecondLiquid;
    }

    /// <summary>Whether a point is in water: an interior's water leaf (-3; the second liquid is not), else the outdoor water.</summary>
    // orig: WaterStatus_ (genenc.c); as the original behaves
    // C: an area whose BSP list entry is empty is dry (the walk's areas all have one)
    public bool IsWater(Vec3 at)
    {
        var area = level.AreaAt(at);
        return area == Outside ? level.IsUnderTerrainWater(at) : level.LeafContents(area, at) == InWater;
    }

    // orig: CameraHitWater_, CameraHitAir_ (collide.c); the same code but the stop kind and the outdoor surface's test
    private int Hit(Vec3 from, ref Vec3 to, int hull, bool water)
    {
        clip.ClipFlags = 0;
        bool inArea = false, inBounds = false;
        byte flags = 0;
        if (level.HasInteriors)
        {
            var area = level.AreaAt(from);
            inArea = area != Outside;
            if (!inArea)
            {
                area = level.AreaBoundsAt(to);
                inBounds = area != Outside;
            }
            if (inArea || inBounds)
            {
                var bsp = level.Area(area);
                flags |= Trace(bsp.Mover, bsp.ToBsp(from), bsp.ToBsp(to), hull, water ? HullStop.NotOpen : HullStop.AirOrSolid, out var end);
                to = end is { } e ? bsp.ToWorld(e) : to;
            }
            // C: gbsp_HitType is back to 0 for the turning objects (hull 1, rock only); the objects are gathered around the end so far
            foreach (var turning in level.TurningNear(to))
            {
                flags |= Trace(turning.Model.Mover, turning.ToModel(from), turning.ToModel(to), TurningObjectHull, HullStop.Solid, out var end);
                to = end is { } e ? turning.ToWorld(e) : to;
            }
            clip.ClipFlags = flags;
        }
        if (level.HasTerrain && !inArea)
        {
            flags |= Surface(from, ref to, water);
        }
        return (inArea ? StraightLine.TouchedInterior : 0) | (inBounds ? StraightLine.HasGroundPart : 0) | (flags != 0 ? StraightLine.Blocked : 0)
            | ((flags & WallFlag) != 0 ? StraightLine.BlockedByWall : 0);
    }

    // a move through a BSP unless the two ends are about one place; its end is taken back whether or not it hit (the original does not test the flags)
    private byte Trace(BspMover mover, Vec3 start, Vec3 end, int hull, HullStop stop, out Vec3? moved)
    {
        moved = null;
        if (VectorMath.IsAboutZero(VectorMath.Delta(start, end)))
        {
            return 0;
        }
        var result = level.MoveThrough(mover, start, end, hull, stop);
        moved = result.End;
        return (byte)result.Flags;
    }

    // orig: CameraHitWater_ (collide.c); as the original behaves
    // C: the end is held on the map, both coordinates by its width; the tile's water is the end's, or the start's when the end's is dry; a kind past 6 is kind 1
    private byte Surface(Vec3 from, ref Vec3 to, bool water)
    {
        byte flags = 0;
        var edge = level.Terrain.Width << TileShift;
        to = to with { X = OnMap(to.X, edge), Z = OnMap(to.Z, edge) };
        var kind = level.TileWater(X87.Chop(to.X) >> TileShift, X87.Chop(to.Z) >> TileShift);
        if (kind == 0)
        {
            kind = level.TileWater(X87.Chop(from.X) >> TileShift, X87.Chop(from.Z) >> TileShift);
        }
        var height = level.WaterBase(kind < WaterKinds ? kind : SharedKind);
        var surface = new HullPlane(new Vec3(0f, 1f, 0f), height);
        if (water && X87.Above(height, from.Y))
        {
            // C: a start under the surface stops the line where it began (three fld, fstp)
            to = new Vec3(X87.LoadStore(from.X), X87.LoadStore(from.Y), X87.LoadStore(from.Z));
            flags |= UnderSurface;
            clip.ClipFlags = UnderSurface;
        }
        else if (StraightLine.CrossPlane(surface, from, to, out var crossing))
        {
            to = crossing;
            if (water)
            {
                clip.ClipFlags = GroundFlag;
                flags |= GroundFlag;
            }
        }
        if (level.GroundHit(from, ref to))
        {
            flags |= GroundFlag;
            clip.ClipFlags = GroundFlag;
        }
        return flags;
    }

    // C: fldz, fcomp, jbe: below zero becomes +0; fild, fcomp, jae: at or under the edge is kept, beyond it (or a NaN) the edge less one
    private static float OnMap(float value, int edge) =>
        X87.Above(0.0, value) ? 0f : X87.AboveOrEqual(edge, value) ? value : edge - 1;
}

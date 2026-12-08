using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Encounters;

/// <summary>What the room test reads of the level and does not own: the terrain's tiles, the interiors, their walls, the turning objects, where an object was drawn.</summary>
// new: the boundary of ObjectSpaceOK_ (genenc.c)
public interface IObjectSpaceSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>The terrain's size in tiles (<c>gTerrain</c> +0, +4).</summary>
    // orig: _gTerrain (terrain.c) seam: the level's map
    (int Width, int Depth) TerrainTiles { get; }

    /// <summary>A tile's two bytes the test reads: +0x1A (set: closed) and +0x1B (set: open ground).</summary>
    // orig: Terrain_XYToTile_ (terrain.c) seam
    (byte Closed, byte Ground) Tile(int x, int z);

    /// <summary>The interior at a place of the BSP list (<c>bspListBSP[area]</c>), 0 none.</summary>
    // orig: _bspListBSP (collisio.c) seam
    int Interior(int area);

    /// <summary>The place, taken into the interior's own frame, is open (not inside its walls).</summary>
    // orig: World2BspTrans_ (bspfile.c), ValidBSPPoint_ (collisio.c) seam (record flag 0, contents 0)
    bool OpenInInterior(int interior, Vec3 at);

    /// <summary>No turning object (a ship, a raft) takes the place.</summary>
    // orig: RObj_ValidArea_ (rotobj.c) seam
    bool TurningObjectsAllow(Vec3 at);

    /// <summary>The height an object was last drawn at (its graphic object's +0xC): what the test compares, not the creature's own place.</summary>
    // new: seam: the GRAPHOBJ's position[1] (+0xC), which the drawing writes
    float DrawnHeight(WorldObject o);
}

/// <summary>
/// Whether a body of a margin has room at a place: the ground or interior is open there, no turning object takes it, and no standing object of the nine grid cells
/// around it comes within its margin plus the object's radius across while overlapping it in height.
/// </summary>
// orig: ObjectSpaceOK_ (genenc.c); as the original behaves; tests: fq_cs_specs_replay3 (ObjectSpaceOK_)
public static class ObjectSpace
{
    private const byte ItemFlag = 0x40, CreatureFlag = 0x20;
    private const float LeastRadius = 1f;
    private const float HeightScale = 2f;              //
    private const double AboveReach = 2048.0;          //: an object this far above the place does not count
    private const double BelowReach = 32.0;            //: and one whose doubled lift ends this close under it neither

    /// <summary>
    /// The room test at <paramref name="at"/> for a body of <paramref name="margin"/> units in <paramref name="interior"/> (0 outdoors): true where it has room.
    /// </summary>
    public static bool IsFree(Vec3 at, float margin, int interior, ObjectGrid grid, CreatureTable creatures, IObjectSpaceSeams seams)
    {
        // outdoors: the place's tile must be on the map, not closed and open ground
        if (interior == 0 && !OnOpenGround(at, seams))
        {
            return false;
        }
        var area = seams.Areas.AreaAt(at);
        if (area != -1)
        {
            // inside an interior: it must be the one asked for, and the place open in it
            var inside = seams.Interior(area);
            if (interior != inside || !seams.OpenInInterior(interior, at))
            {
                return false;
            }
        }
        else
        {
            if (interior != 0)
            {
                return false;
            }
            // outdoors within an interior's bounds: open in it; bounds with no interior loaded leave room at once
            var bounds = seams.Areas.AreaBoundsAt(at);
            if (bounds != -1)
            {
                var near = seams.Interior(bounds);
                if (near == 0)
                {
                    return true;
                }
                if (!seams.OpenInInterior(near, at))
                {
                    return false;
                }
            }
        }
        if (!seams.TurningObjectsAllow(at))
        {
            return false;
        }
        return !ObjectInTheWay(at, margin, grid, creatures, seams);
    }

    // the tile under the place: x and z chopped to whole units, then to tiles (rounding toward 0)
    private static bool OnOpenGround(Vec3 at, IObjectSpaceSeams seams)
    {
        var x = X87.Chop(at.X) / TerrainTiles.TileSize;
        var z = X87.Chop(at.Z) / TerrainTiles.TileSize;
        var (width, depth) = seams.TerrainTiles;
        if (x < 0 || x >= width || z < 0 || z >= depth)
        {
            return false;
        }
        var (closed, ground) = seams.Tile(x, z);
        return closed == 0 && ground != 0;
    }

    // the nine cells around the place's, rows by z then cells by x, each cell's objects in list order
    private static bool ObjectInTheWay(Vec3 at, float margin, ObjectGrid grid, CreatureTable creatures, IObjectSpaceSeams seams)
    {
        var (cx, cz) = ObjectGrid.CellOf(at);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            if ((uint)z >= ObjectGrid.Size)
            {
                continue;
            }
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if ((uint)x >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if (Blocks(o, at, margin, creatures, seams))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // an object blocks when it stands (not an item, a model of a radius of at least 1, not a creature out of play or dead), comes across within the margin plus its
    // radius (the distance on the level of its collision base), and overlaps the place in height: drawn below 2,048 above the place, and its doubled lift (chopped)
    // plus 32 reaching above it
    private static bool Blocks(WorldObject o, Vec3 at, float margin, CreatureTable creatures, IObjectSpaceSeams seams)
    {
        if ((o.ObjectFlags & ItemFlag) != 0)
        {
            return false;
        }
        // C: the radius is compared as the float's bits with 1.0's (a signed int compare): as a float compare, but a NaN is below when its sign is set
        if (float.IsNaN(o.ModelRadius) ? float.IsNegative(o.ModelRadius) : o.ModelRadius < LeastRadius)
        {
            return false;
        }
        if ((o.ObjectFlags & CreatureFlag) != 0)
        {
            var c = creatures[new ObjectRef(o.ObjectTag).Index];
            if (c.InUse == 0 || c.DeathState >= DeathStates.Dead)
            {
                return false;
            }
        }
        var reach = X87.Chop((double)margin + o.ModelRadius);
        // DeltaVec_: from the place, lifted to the base's height, to the object's collision base
        var level = at with { Y = o.CollisionBase.Y };
        var d = VectorMath.Delta(level, o.CollisionBase);
        var distance = (float)X87.Sqrt(VectorMath.Dot(d, d));
        if (reach <= distance)
        {
            return false;
        }
        var lift = X87.Chop((double)o.ModelLift * HeightScale);
        double drawn = seams.DrawnHeight(o), y = at.Y;
        if (drawn >= y + AboveReach)
        {
            return false;
        }
        return lift + drawn + BelowReach > y;
    }
}

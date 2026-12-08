using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Camera;

/// <summary>What a straight line through the world reads of the level.</summary>
// new: names the seams of CameraHit_ (collide.c)
public interface IStraightLineLevel
{
    /// <summary>The interior holding a point, or -1.</summary>
    // orig: InBSPArea_ (collisio.c) seam
    int AreaAt(Vec3 position);

    /// <summary>An interior by its number.</summary>
    // orig: CameraHit_ (collide.c); its bspListBSP[area]
    BspArea Area(int index);

    /// <summary>The far end of a line cut at the map rectangle of an interior: <see cref="Walking.InteriorSight.ClipToBounds"/> on that interior's rectangle.</summary>
    // orig: ClipBSPBound_ (collide.c); C#: InteriorSight.ClipToBounds, reached here through the level
    Vec3 ClipToBounds(int area, Vec3 inside, Vec3 outside);

    /// <summary>The turning objects near a point, in the grid's order.</summary>
    // orig: GatherRotObjects_ (rotobj.c); C#: TurningObjects.Gather, reached here through the level
    IReadOnlyList<TurningObject> TurningNear(Vec3 point);

    /// <summary>The outdoor map.</summary>
    // orig: CameraHit_ (collide.c); its first argument, gTerrain at every caller
    TerrainTiles Terrain { get; }
}

/// <summary>
/// "How far does a straight line get?": the original's <c>CameraHit_</c>, used by the walking AI, the orders, missiles, spells and particles. It walks the line through
/// an interior, the turning objects and the outdoor ground and stops at the first thing in the way.
/// </summary>
// new: holds CameraHit_ and the terrain trace under it; tests: WorldMoveOracleTests
public sealed class StraightLine(IStraightLineLevel level, WorldClip clip)
{
    /// <summary>Result bit: the line touched an interior.</summary>
    public const int TouchedInterior = 1;
    /// <summary>Result bit: the line also has a part on the outdoor ground.</summary>
    public const int HasGroundPart = 2;
    /// <summary>Result bit: something stopped the line.</summary>
    public const int Blocked = 4;
    /// <summary>Result bit: a wall stopped the line.</summary>
    public const int BlockedByWall = 8;

    private const int Outdoors = -1;
    private const int TurningObjectHull = 1;
    private const byte GroundFlag = 2;
    private const byte WallFlag = 1;
    private const int PlanesPerTile = 2;
    private const int FloatsPerTile = 10;
    private const int FloatsPerPlane = 5;
    // orig: CameraTerrainHit_ (collide.c); the float bits 0x497423F0
    private const float FarthestCrossing = 999999f;
    // orig: CameraTerrainHit_ (collide.c); the comparison with 0x200 after the two local coordinates are added
    private const int FirstTriangleReach = 512;
    // orig: PlaneHit_ (collide.c); the doubles
    private const double PlaneThickness = 0.001;

    /// <summary>
    /// Follows the line from <paramref name="from"/> to <paramref name="to"/>; <paramref name="to"/> becomes the place it stopped. <paramref name="slides"/> traces
    /// with the sliding move. 0 when the two ends are in two different interiors: not tested at all.
    /// </summary>
    // orig: CameraHit_ (collide.c); as the original behaves; tests: WorldMoveOracleTests
    // DIVERGENCE(not-ported): ep_Move_f_'s contact list (numpp, ppflag), which this function resets, is not kept, as in WorldClip
    // C: each mover's low byte is OR-ed into one byte, and the test after each is on that byte: once anything has hit, every later leg's end is taken
    public int Hit(Vec3 from, ref Vec3 to, bool slides, int hull, SlideRules rules)
    {
        clip.ClipFlags = 0;
        var line = new Line { Slides = slides, Hull = hull, Rules = rules, Start = from, End = to };
        var areaFrom = level.AreaAt(line.Start);
        var areaTo = level.AreaAt(line.End);
        if (!Plan(ref line, areaFrom, areaTo))
        {
            return 0;
        }
        if (line.GroundFirst)
        {
            GroundPart(ref line);
            if (!line.Stopped)
            {
                InteriorPart(ref line);
            }
        }
        else
        {
            if (line.InInterior || line.GroundToo)
            {
                InteriorPart(ref line);
            }
            if (!line.Stopped && (!line.InInterior || line.GroundToo))
            {
                GroundPart(ref line);
            }
        }
        to = line.End;
        return (line.InInterior ? TouchedInterior : 0) | (line.GroundToo ? HasGroundPart : 0) | (line.Flags != 0 ? Blocked : 0) | ((line.Flags & WallFlag) != 0 ? BlockedByWall : 0);
    }

    // new: names the locals of CameraHit_ that its two legs share
    private struct Line
    {
        public bool Slides, InInterior, GroundToo, GroundFirst, Stopped;
        public int Hull, Area;
        public SlideRules Rules;
        public Vec3 Start, End, GroundStart, GroundEnd;
        public byte Flags;
    }

    // orig: CameraHit_ (collide.c); how the two ends divide the line into an interior part and a ground part, as the original behaves
    // C: both ends outdoors leaves the "ground first" local unset, and every value of it gives the same result
    private bool Plan(ref Line line, int areaFrom, int areaTo)
    {
        line.InInterior = true;
        if (areaFrom == Outdoors && areaTo == Outdoors)
        {
            line.GroundStart = line.Start;
            line.GroundEnd = line.End;
            line.InInterior = false;
            return true;
        }
        if (areaFrom == Outdoors)
        {
            // from outdoors in: the ground part up to the interior's rectangle comes first, the interior part starts there
            var entry = level.ClipToBounds(areaTo, line.End, line.Start);
            line.GroundStart = line.Start;
            line.GroundEnd = entry;
            line.Start = entry;
            line.Area = areaTo;
            line.GroundFirst = true;
            line.GroundToo = true;
            return true;
        }
        line.Area = areaFrom;
        if (areaTo == Outdoors)
        {
            // from inside out: the interior part ends at the rectangle's edge, the ground part goes on to the old end
            var exit = level.ClipToBounds(areaFrom, line.Start, line.End);
            line.GroundEnd = line.End;
            line.GroundStart = exit;
            line.End = exit;
            line.GroundToo = true;
            return true;
        }
        return areaTo == areaFrom;
    }

    // orig: CameraHit_ (collide.c); its interior leg, as the original behaves
    private void InteriorPart(ref Line line)
    {
        var bsp = level.Area(line.Area);
        var bspStart = bsp.ToBsp(line.Start);
        var bspEnd = bsp.ToBsp(line.End);
        if (!VectorMath.IsAboutZero(VectorMath.Delta(bspStart, bspEnd)) && Trace(ref line, bsp.Mover, bspStart, ref bspEnd, line.Hull))
        {
            line.End = bsp.ToWorld(bspEnd);
            Stop(ref line);
        }
        PassTurning(ref line, line.Start, line.End);
    }

    // orig: CameraHit_ (collide.c); its ground leg, as the original behaves
    // C: a line with no hit gets the end of the ground part back, except when the ground part came first
    private void GroundPart(ref Line line)
    {
        var groundEnd = line.GroundEnd;
        if (GroundHit(level.Terrain, line.GroundStart, ref groundEnd, clip))
        {
            line.End = groundEnd;
            line.Flags |= GroundFlag;
            line.Stopped = true;
            clip.ClipFlags = GroundFlag;
        }
        else if (!line.GroundFirst)
        {
            line.End = groundEnd;
        }
        line.GroundEnd = groundEnd;
        PassTurning(ref line, line.GroundStart, line.GroundEnd);
    }

    // orig: CameraHit_ (collide.c); the loop over GatherRotObjects_ (rotobj.c), as the original behaves
    // C: the objects are gathered around the end so far, whichever part of the line is being traced; hull 1 always
    private void PassTurning(ref Line line, Vec3 start, Vec3 end)
    {
        foreach (var turning in level.TurningNear(line.End))
        {
            var modelStart = turning.ToModel(start);
            var modelEnd = turning.ToModel(end);
            if (!VectorMath.IsAboutZero(VectorMath.Delta(modelStart, modelEnd)) && Trace(ref line, turning.Model.Mover, modelStart, ref modelEnd, TurningObjectHull))
            {
                line.End = turning.ToWorld(modelEnd);
                Stop(ref line);
            }
        }
    }

    private void Stop(ref Line line)
    {
        line.Stopped = true;
        clip.ClipFlags = line.Flags;
    }

    // orig: ep_Move_, ep_Move_f_ (bsp_phys.c); as CameraHit_ calls them; true once any part of this line has hit
    private bool Trace(ref Line line, BspMover mover, Vec3 start, ref Vec3 end, int hull)
    {
        if (line.Slides)
        {
            var slid = clip.SlideIn(mover, start, end, line.Rules, hull);
            line.Flags |= (byte)slid.Flags;
            end = slid.To;
        }
        else
        {
            var moved = clip.MoveIn(mover, start, end, hull);
            line.Flags |= (byte)moved.Flags;
            end = moved.End;
        }
        return line.Flags != 0;
    }

    /// <summary>The line against the outdoor ground, two planes per tile; an end off the map is pulled back to its edge and counts as a hit, without tracing.</summary>
    // orig: CameraTerrainHit_ (collide.c); as the original behaves; tests: WorldMoveOracleTests
    // C: each nearer crossing's plane normal goes to g_collNorm while g_collRecord is set (clip's Met), before the next tile is tried
    // UNCERTAIN: a start off the map reads outside the plane table in the original; the callers keep the start on the map
    internal static bool GroundHit(TerrainTiles terrain, Vec3 from, ref Vec3 to, WorldClip? clip = null)
    {
        var edge = terrain.Width << TerrainTiles.TileShift;
        var offMap = false;
        to = to with { X = KeepOnMap(to.X, edge, ref offMap), Z = KeepOnMap(to.Z, edge, ref offMap) };
        if (offMap)
        {
            return true;
        }
        var (westmost, eastmost) = Ordered(X87.Chop(from.X) >> TerrainTiles.TileShift, X87.Chop(to.X) >> TerrainTiles.TileShift);
        var (northmost, southmost) = Ordered(X87.Chop(from.Z) >> TerrainTiles.TileShift, X87.Chop(to.Z) >> TerrainTiles.TileShift);
        var best = FarthestCrossing;
        var end = to;
        var hit = false;
        for (var z = northmost; z <= southmost; z++)
        {
            for (var x = westmost; x <= eastmost; x++)
            {
                for (var triangle = 0; triangle < PlanesPerTile; triangle++)
                {
                    var plane = GroundPlane(terrain, x, z, triangle);
                    if (X87.Above(0.0, VectorMath.PlaneSide(from, plane)) || !CrossPlane(plane, from, to, out var crossing) || !CrossesTriangle(crossing, x, z, triangle))
                    {
                        continue;
                    }
                    var distance = VectorMath.Magnitude(VectorMath.Delta(from, crossing));
                    // C: fst, fcomp, jae: the unrounded length against the stored float; the stored float becomes the new best
                    if (X87.Below(distance, best))
                    {
                        clip?.Met(plane.Normal);
                        best = (float)distance;
                        end = crossing;
                        hit = true;
                    }
                }
            }
        }
        to = end;
        return hit;
    }

    // orig: CameraTerrainHit_ (collide.c); as the original behaves
    // C: fldz, fcomp, jbe, then fild, fcomp, ja: a NaN passes the first test and fails the second, so it goes to the far edge
    private static float KeepOnMap(float value, int edge, ref bool offMap)
    {
        if (X87.Above(0.0, value))
        {
            offMap = true;
            return 0f;
        }
        if (X87.Above(edge, value))
        {
            return value;
        }
        offMap = true;
        return edge - 1;
    }

    private static (int Low, int High) Ordered(int a, int b) => b < a ? (b, a) : (a, b);

    // orig: Terrain_XYToPlane_ (terrain.c); as the original behaves; plane = tile z * width + x, 20 bytes each of two
    private static HullPlane GroundPlane(TerrainTiles terrain, int x, int z, int triangle)
    {
        var at = (z * terrain.Width + x) * FloatsPerTile + triangle * FloatsPerPlane;
        return new HullPlane(new Vec3(terrain.Planes[at], terrain.Planes[at + 1], terrain.Planes[at + 2]), terrain.Planes[at + 3]);
    }

    // orig: CameraTerrainHit_ (collide.c); as the original behaves
    // C: the crossing must be in this tile, and in this triangle's half: the two local coordinates, each cut after an unrounded subtraction, added and compared with 512
    private static bool CrossesTriangle(Vec3 crossing, int x, int z, int triangle)
    {
        if (X87.Chop(crossing.X) >> TerrainTiles.TileShift != x || X87.Chop(crossing.Z) >> TerrainTiles.TileShift != z)
        {
            return false;
        }
        var localX = X87.Chop((double)crossing.X - (x << TerrainTiles.TileShift));
        var localZ = X87.Chop((double)crossing.Z - (z << TerrainTiles.TileShift));
        return (unchecked(localX + localZ) > FirstTriangleReach ? 1 : 0) == triangle;
    }

    // orig: PlaneHit_ (collide.c); as the original behaves; tests: WorldMoveOracleTests
    // C: each side is classified unrounded and kept as a float; the fraction divides the two floats; only a line with one end clearly on each side crosses
    internal static bool CrossPlane(HullPlane plane, Vec3 from, Vec3 to, out Vec3 crossing)
    {
        crossing = default;
        var fromSide = VectorMath.PlaneSide(from, plane);
        var toSide = VectorMath.PlaneSide(to, plane);
        if (!((IsInFront(fromSide) || IsInFront(toSide)) && (IsBehind(fromSide) || IsBehind(toSide))))
        {
            return false;
        }
        var fromStored = (float)fromSide;
        var fraction = (float)((double)fromStored / ((double)fromStored - (float)toSide));
        crossing = VectorMath.Sum(from, VectorMath.Scale(VectorMath.Delta(from, to), fraction));
        return true;
    }

    private static bool IsInFront(double side) => X87.Above(side, PlaneThickness);

    private static bool IsBehind(double side) => !X87.Above(side, PlaneThickness) && X87.Below(side, -PlaneThickness);
}

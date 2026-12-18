using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>
/// The object tests: a mover's collision box against the other objects in the grid cells around it and against the wall tiles of the outdoor map. The globals the
/// original leaves (which face was hit, the nearest distance) are fields, because callers read them after the call.
/// </summary>
// new: holds ObjectCollision_f_, ObjectCollision_nof_ and their helpers (obj_phys.c), and the globals g_ohit_top, g_ohit_bottom, g_ohit_mindist, obj_clippad;
// tests: WorldMoveOracleTests
public sealed class ObjectCollider(ObjectGrid grid, Func<TerrainTiles?> terrain)
{
    /// <summary>No movement at all (the sliding test only).</summary>
    public const int NoMove = -2;

    /// <summary>A wall tile stopped it.</summary>
    public const int HitWall = -1;

    private const double SmallestStep = 0.5;
    private const double BoxShare = 0.7071067812;
    private const double PushOutside = 0.5;
    private const float Unbounded = 999999f;

    /// <summary>Horizontal separation of two touching object boxes along either world axis.</summary>
    public static float Separation(WorldObject mover, WorldObject obstacle) =>
        (float)((mover.ModelRadius + obstacle.ModelRadius) * BoxShare);

    private readonly ObjectHull _hull = new();

    /// <summary><c>g_ohit_top</c>: the last object hit was hit on its top face.</summary>
    public bool LandedOnTop { get; set; }

    /// <summary><c>g_ohit_bottom</c>: the last object hit was hit on its bottom face.</summary>
    public bool HitFromBelow { get; set; }

    /// <summary><c>g_ohit_mindist</c>: the squared distance to the nearest hit of the last sliding test.</summary>
    public float NearestHit { get; set; }

    /// <summary><c>obj_clippad</c>: how far a move's box reaches beyond its ends; the original starts with 128 each way.</summary>
    public HullBox ClipPad { get; set; } = new(new Vec3(-128, -128, -128), new Vec3(128, 128, 128));

    /// <summary>
    /// Moves <paramref name="moving"/>'s collision base from <paramref name="oldBase"/> to where it stands now, sliding along what it hits: the base is pushed out of
    /// the face it hit, and the slid move is tested again with <see cref="Stop"/>. Returns the hit object's tag, <see cref="HitWall"/>, 0, or <see cref="NoMove"/>.
    /// </summary>
    // orig: ObjectCollision_f_ (obj_phys.c); checked against the original; tests: WorldMoveOracleTests
    public int Slide(WorldObject moving, Vec3 oldBase, bool walls)
    {
        if (!Begin(moving, oldBase, out var length))
        {
            return NoMove;
        }
        NearestHit = length;
        // C: fcomp, jae: a NaN length goes on
        if (X87.AboveOrEqual(0.0, length))
        {
            return 0;
        }
        var nearest = length;
        var search = Search(moving, oldBase, walls, ref nearest);
        NearestHit = nearest;
        if (search.Object is { } hit)
        {
            _hull.FromObject(hit, Pads(moving));
            if (SideInstead(moving, hit, search.Plane) is var side and not NoSide)
            {
                // Fixed (KD-1): out by the side and no pull back (the line from above would meet the top again); it falls on beside the object
                NoteFace(side);
                PushOut(moving, side);
                return (int)hit.ObjectTag;
            }
            NoteFace(search.Plane);
            PushOut(moving, search.Plane);
            Stop(moving, oldBase, walls);
            return (int)hit.ObjectTag;
        }
        if (search.Wall is not { } wall)
        {
            return 0;
        }
        var diagonal = _hull.FromWall(wall.Corner, wall.Flags, Pads(moving));
        PushOut(moving, search.Plane);
        if (diagonal)
        {
            _hull.UseBoxNormals();
        }
        Stop(moving, oldBase, walls);
        return HitWall;
    }

    /// <summary>
    /// Moves <paramref name="moving"/>'s collision base from <paramref name="oldBase"/> to where it stands now and stops it at the first thing it meets, pulled back along
    /// the move. Returns the hit object's tag, <see cref="HitWall"/> or 0.
    /// </summary>
    // orig: ObjectCollision_nof_ (obj_phys.c); checked against the original; tests: WorldMoveOracleTests
    public int Stop(WorldObject moving, Vec3 oldBase, bool walls)
    {
        if (!Begin(moving, oldBase, out var nearest))
        {
            return 0;
        }
        // C: fcomp, jb: a length above zero goes on, and so does a NaN
        if (!X87.Below(0.0, nearest))
        {
            return 0;
        }
        var search = Search(moving, oldBase, walls, ref nearest);
        if (search.Object is { } hit)
        {
            _hull.FromObject(hit, Pads(moving));
            NoteFace(search.Plane);
            PullBack(moving, oldBase, search.Plane);
            return (int)hit.ObjectTag;
        }
        if (search.Wall is not { } wall)
        {
            return 0;
        }
        var diagonal = _hull.FromWall(wall.Corner, wall.Flags, Pads(moving));
        var fraction = Fraction(moving, oldBase, search.Plane);
        if (diagonal)
        {
            _hull.UseBoxNormals();
        }
        MoveAlong(moving, oldBase, fraction);
        return HitWall;
    }

    // orig: ObjectCollision_f_, ObjectCollision_nof_ (obj_phys.c); their common start, as the original behaves
    // C: steps of at most 0.5 per axis do not count; the test is on the bits without the sign. The length is summed in the register and stored as a float
    private static bool Begin(WorldObject moving, Vec3 oldBase, out float length)
    {
        var step = VectorMath.Delta(oldBase, moving.CollisionBase);
        step = new Vec3(Count(step.X), Count(step.Y), Count(step.Z));
        length = 0f;
        if (IsZero(step.X) && IsZero(step.Y) && IsZero(step.Z))
        {
            return false;
        }
        moving.CollisionBase = VectorMath.Sum(oldBase, step);
        length = (float)VectorMath.LengthSquared(step);
        return true;
    }

    // C: fabs, fcomp qword, ja: not above the limit, NaN included, becomes +0
    private static float Count(float value) => X87.Above(X87.Abs(value), SmallestStep) ? value : 0f;

    // C: the test is on the bits without the sign: plus and minus zero
    private static bool IsZero(float value) => value == 0f;

    /// <summary>The mover's half sizes, which widen every box it is tested against: <c>obj_localpad</c>.</summary>
    // orig: ObjectCollision_f_ (obj_phys.c); its pads, as the original behaves
    // C: the half width is the radius times 0.7071 in the register, rounded once for each side
    private static HullBox Pads(WorldObject moving)
    {
        var half = moving.ModelRadius * BoxShare;
        return new HullBox(new Vec3((float)-half, -moving.ModelLift, (float)-half), new Vec3((float)half, moving.ModelLift, (float)half));
    }

    /// <summary>The wall tile found nearest: its corner and flags.</summary>
    // new: wallPosTile and the wall byte in the original's frame
    internal readonly record struct WallHit(Vec3 Corner, byte Flags);

    // new: what the search found: the object or the wall, and the plane hit (hitObj, hitPlane and wallPlane in the original's frame)
    private readonly record struct Found(WorldObject? Object, WallHit? Wall, int Plane);

    // orig: ObjectCollision_f_, ObjectCollision_nof_ (obj_phys.c); their search of wall tiles, then of objects, as the original behaves
    // C: an object hit after a wall replaces it; distances below zero are no hit, and a NaN distance counts as nearer (fcomp, jae)
    private Found Search(WorldObject moving, Vec3 oldBase, bool walls, ref float nearest)
    {
        var to = moving.CollisionBase;
        var pads = Pads(moving);
        var box = MoveBox(oldBase, to, pads);
        var wallPlane = 0;
        var wall = walls ? NearestWall(oldBase, to, box, pads, ref nearest, out wallPlane) : null;
        var (cx, cz) = ObjectGrid.CellOf(oldBase);
        var selfUntargetable = moving.Creature is { } self && new ObjectRef(moving.ObjectTag).IsCreature && self.CannotBeTargeted;
        WorldObject? hit = null;
        var hitPlane = -1;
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
                    if (o == moving || new ObjectRef(o.ObjectTag).IsItem || !Blocks(o, selfUntargetable) || !InBox(box, o, pads))
                    {
                        continue;
                    }
                    _hull.FromObject(o, pads);
                    var d = _hull.HitDistance(oldBase, to, out var plane);
                    if (!X87.Above(0.0, d) && X87.Below(d, nearest))
                    {
                        nearest = d;
                        hit = o;
                        hitPlane = plane;
                    }
                }
            }
        }
        return hit is not null ? new Found(hit, null, hitPlane) : new Found(null, wall, wallPlane);
    }

    /// <summary>The nearest wall tile a move from <paramref name="from"/> to <paramref name="to"/> meets within the move's box, nearer than <paramref name="nearest"/>; its plane.</summary>
    // orig: ObjectCollision_f_, ObjectCollision_nof_, SM_ObjectCollision_nof_ (obj_phys.c)
    // their search of wall tiles, as the original behaves
    // C: distances below zero are no hit, and a NaN distance counts as nearer (fcomp, jae); no map, no wall
    internal WallHit? NearestWall(Vec3 from, Vec3 to, HullBox box, HullBox pads, ref float nearest, out int plane)
    {
        WallHit? wall = null;
        plane = 0;
        if (terrain() is not { } map)
        {
            return null;
        }
        var x0 = (X87.Chop(box.Mins.X) >> TerrainTiles.TileShift) - 1;
        var x1 = (X87.Chop(box.Maxs.X) >> TerrainTiles.TileShift) + 1;
        var z0 = (X87.Chop(box.Mins.Z) >> TerrainTiles.TileShift) - 1;
        var z1 = (X87.Chop(box.Maxs.Z) >> TerrainTiles.TileShift) + 1;
        for (var x = x0; x <= x1; x++)
        {
            for (var z = z0; z <= z1; z++)
            {
                if (x < 0 || z < 0 || x >= map.Width || z >= map.Height)
                {
                    continue;
                }
                var tile = z * map.Width + x;
                var flags = map.WallFlags[tile];
                if (flags == 0)
                {
                    continue;
                }
                var corner = new Vec3(x << TerrainTiles.TileShift, map.Heights[tile], z << TerrainTiles.TileShift);
                var diagonal = _hull.FromWall(corner, flags, pads);
                var d = _hull.HitDistance(from, to, out var hitPlane);
                if (diagonal)
                {
                    _hull.UseBoxNormals();
                }
                if (!X87.Above(0.0, d) && X87.Below(d, nearest))
                {
                    nearest = d;
                    plane = hitPlane;
                    wall = new WallHit(corner, flags);
                }
            }
        }
        return wall;
    }

    /// <summary>Whether another object stops the mover: not turning, at least one unit wide, and not a creature the rules let through.</summary>
    // orig: ObjectCollision_f_, ObjectCollision_nof_ (obj_phys.c); their object filter, as the original behaves
    // C: the radius is compared as an integer against 1.0's bits, so a negative radius is too small and a NaN is wide enough
    private static bool Blocks(WorldObject o, bool selfUntargetable)
    {
        if (o.HasTurningObject || X87.BitsBelow(o.ModelRadius, 1f))
        {
            return false;
        }
        if (!new ObjectRef(o.ObjectTag).IsCreature)
        {
            return true;
        }
        var c = o.Creature!;
        if (c.InUse == 0)
        {
            return false;
        }
        if (selfUntargetable)
        {
            return c.CannotBeTargeted;
        }
        return c.DeathState < DeathStates.Dead && !c.CannotBeTargeted && (c.AiFlags & CreatureFlags.GhostLike) == 0 && c.Riding == -1;
    }

    /// <summary>The box a move sweeps, widened by <see cref="ClipPad"/> and the mover's pads.</summary>
    // orig: obj_SetMoveBounds_ (obj_phys.c); checked against the original; and the pads added after it in ObjectCollision_f_
    internal HullBox MoveBox(Vec3 from, Vec3 to, HullBox pads)
    {
        var (minX, maxX) = Range(from.X, to.X);
        var (minY, maxY) = Range(from.Y, to.Y);
        var (minZ, maxZ) = Range(from.Z, to.Z);
        var swept = new HullBox(VectorMath.Sum(ClipPad.Mins, new Vec3(minX, minY, minZ)), VectorMath.Sum(ClipPad.Maxs, new Vec3(maxX, maxY, maxZ)));
        return new HullBox(VectorMath.Sum(swept.Mins, pads.Mins), VectorMath.Sum(swept.Maxs, pads.Maxs));
    }

    // C: jae then jbe, each end in turn: a NaN replaces the smallest and leaves the largest alone
    private static (float Min, float Max) Range(float a, float b)
    {
        var min = Unbounded;
        var max = -Unbounded;
        Widen(a, ref min, ref max);
        Widen(b, ref min, ref max);
        return (min, max);
    }

    // orig: obj_SetMoveBounds_ (obj_phys.c); the two tests for one end, as the original behaves
    private static void Widen(float value, ref float min, ref float max)
    {
        if (X87.Below(value, min))
        {
            min = value;
        }
        if (X87.Above(value, max))
        {
            max = value;
        }
    }

    /// <summary>Can the move's box reach the object's, widened by the mover's pads?</summary>
    // orig: obj_ObjInBounds_ (obj_phys.c); checked against the original
    // C: jae, then jbe: a NaN top rules the object out, a NaN bottom does not
    private static bool InBox(HullBox box, WorldObject o, HullBox pads)
    {
        var b = o.CollisionBase;
        var half = o.ModelRadius * BoxShare;
        var low = new Vec3((float)(b.X - half), (float)((double)b.Y - o.ModelLift), (float)(b.Z - half));
        var high = new Vec3((float)(b.X + half), (float)((double)b.Y + o.ModelLift), (float)(b.Z + half));
        low = VectorMath.Sum(low, pads.Mins);
        high = VectorMath.Sum(high, pads.Maxs);
        return Reaches(low.X, high.X, box.Mins.X, box.Maxs.X) && Reaches(low.Y, high.Y, box.Mins.Y, box.Maxs.Y) && Reaches(low.Z, high.Z, box.Mins.Z, box.Maxs.Z);
    }

    private static bool Reaches(float low, float high, float boxMin, float boxMax) => !X87.Below(high, boxMin) && !X87.Above(low, boxMax);

    private const int TopPlane = 0, FirstSide = 2, Sides = 6, NoSide = -1;

    // new: switch KD-1 (Fixed): a marked item (WorldObject.SlidesOffTops) that meets the top of an object that is no creature leaves by the side its place is
    // nearest to, instead of resting on the top; anything else keeps the plane it met (NoSide)
    private int SideInstead(WorldObject moving, WorldObject hit, int plane)
    {
        if (plane != TopPlane || !moving.SlidesOffTops || new ObjectRef(hit.ObjectTag).IsCreature)
        {
            return NoSide;
        }
        var b = moving.CollisionBase;
        var (side, least) = (NoSide, double.MaxValue);
        for (var p = FirstSide; p < Sides; p++)
        {
            var n = _hull.Normals[p];
            var depth = _hull.Distance(p) - ((double)b.Y * n.Y + (double)b.X * n.X + (double)b.Z * n.Z);
            if (depth < least)
            {
                (side, least) = (p, depth);
            }
        }
        return side;
    }

    private void NoteFace(int plane)
    {
        LandedOnTop = plane == 0;
        HitFromBelow = plane == 1;
    }

    // orig: ObjectCollision_f_ (obj_phys.c); its push out of the face, as the original behaves
    // C: how far behind the face, negated and rounded; then half a unit more outward (fcomp, jbe: a NaN takes +0.5) and rounded again
    private void PushOut(WorldObject moving, int plane)
    {
        var n = _hull.Normals[plane];
        var b = moving.CollisionBase;
        var behind = (float)-((double)b.Y * n.Y + (double)b.X * n.X + (double)b.Z * n.Z - _hull.Distance(plane));
        behind = (float)(behind + (X87.Above(0.0, behind) ? -PushOutside : PushOutside));
        moving.CollisionBase = VectorMath.Sum(VectorMath.Scale(n, behind), b);
    }

    // orig: ObjectCollision_nof_ (obj_phys.c); its pull back to the face, as the original behaves
    private void PullBack(WorldObject moving, Vec3 oldBase, int plane) => MoveAlong(moving, oldBase, Fraction(moving, oldBase, plane));

    // orig: ObjectCollision_nof_ (obj_phys.c); how far along the move the face lies, half a unit short, as the original behaves
    // C: both dots are rounded to floats; the side is tested on the rounded start dot (fcompp, jb: a NaN takes +0.5); the fraction is rounded when pushed
    private float Fraction(WorldObject moving, Vec3 oldBase, int plane) => Fraction(_hull, oldBase, moving.CollisionBase, plane);

    /// <summary>How far along the move from <paramref name="from"/> to <paramref name="to"/> the hull's plane lies, half a unit short of it.</summary>
    // orig: ObjectCollision_nof_, SM_ObjectCollision_nof_ (obj_phys.c); how far along the move the face lies, as the original behaves
    // C: both dots are rounded to floats; the side is tested on the rounded start dot (fcompp, jb: a NaN takes +0.5); the fraction is rounded when pushed
    internal static float Fraction(ObjectHull hull, Vec3 from, Vec3 to, int plane)
    {
        var n = hull.Normals[plane];
        var start = (float)((double)from.Y * n.Y + (double)from.X * n.X + (double)from.Z * n.Z);
        var end = (float)((double)to.Y * n.Y + (double)to.X * n.X + (double)to.Z * n.Z);
        var distance = hull.Distance(plane);
        var off = X87.Below(0.0, (double)start - distance) ? PushOutside : -PushOutside;
        return (float)((distance + off - start) / ((double)end - start));
    }

    private static void MoveAlong(WorldObject moving, Vec3 oldBase, float fraction) => moving.CollisionBase = Along(oldBase, moving.CollisionBase, fraction);

    /// <summary>The place a fraction of the way from <paramref name="from"/> to <paramref name="to"/>: the step scaled, then added back.</summary>
    // orig: ObjectCollision_nof_, SM_ObjectCollision_nof_ (obj_phys.c); VectorScale_ of the step, then the sum, as the original behaves
    internal static Vec3 Along(Vec3 from, Vec3 to, float fraction) => VectorMath.Sum(from, VectorMath.Scale(VectorMath.Delta(from, to), fraction));
}

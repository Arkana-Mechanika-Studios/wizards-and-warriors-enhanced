using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Missiles;

/// <summary>
/// A missile's swept line against the level's objects and, outside the interiors, the outdoor map's wall tiles: the first thing met stops the line half a unit
/// short of its face. The sweep's own target is met when the line starts inside its box, and is aimed at three quarters of its height when the line meets it.
/// Near its shooter a missile cannot meet anything until it has gone a third of the way to its target.
/// </summary>
// orig: SM_ObjectCollision_nof_, SM_obj_ObjInBounds_, InObjSpace_ (obj_phys.c)
// as the original behaves; tests: WW.FunctionTests MissileAdapters
public sealed class LevelObjectSweep(CreatureTable table, ObjectWorld world, ObjectCollider collider)
{
    /// <summary>The bit of <c>how</c> that lets the line pass through props.</summary>
    public const int PassProps = 0x10;

    private const double BoxShare = 0.7071067812;
    private const float FarShot = 2048f;
    private const double ShooterShare = 0.33;
    private const double SmallestStep = 0.5;
    private const double AimHeight = 0.75;
    private const float OtherCreature = 0.33f, OwnTarget = 1.7f, AnyObject = 1f;

    private readonly ObjectHull _hull = new();

    /// <summary>
    /// The line from <paramref name="from"/> to <paramref name="to"/>, with pads of <paramref name="reach"/> × 0.7071 across and <paramref name="lift"/> up and down,
    /// through the level's objects and (when <paramref name="walls"/>) the wall tiles: the met object's tag, -1 a wall, 0 nothing. <paramref name="to"/> is cut short at
    /// what it met, or moved to the target's chest when that is what it met.
    /// </summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    // C: eax (the moving object) is not read; the shooter and the target count only while their slots are in use; the steps of at most 0.5 per axis do not count
    public int Sweep(Vec3 from, ref Vec3 to, float reach, float lift, bool walls, int shooter, int target, int how)
    {
        if (shooter >= 0 && table[shooter].InUse == 0)
        {
            shooter = -1;
        }
        if (target != -1)
        {
            if (table[target].InUse == 0)
            {
                target = -1;
            }
            else if (InsideBox(from, world.CreatureObjects[target]))
            {
                return (int)world.CreatureObjects[target].ObjectTag;
            }
        }
        if (target != -1 && shooter >= 0 && !ClearOfShooter(ref from, to, shooter, target))
        {
            return 0;
        }
        var step = VectorMath.Delta(from, to);
        step = new Vec3(Count(step.X), Count(step.Y), Count(step.Z));
        if (step.X == 0f && step.Y == 0f && step.Z == 0f)
        {
            return 0;
        }
        to = VectorMath.Sum(from, step);
        var nearest = (float)VectorMath.LengthSquared(step);
        // C: fldz, fcomp, jb: a length above zero goes on, and so does a NaN
        if (!X87.Below(0.0, nearest))
        {
            return 0;
        }
        var half = (float)(reach * BoxShare);
        var pads = new HullBox(new Vec3(-half, -lift, -half), new Vec3(half, lift, half));
        var box = collider.MoveBox(from, to, pads);
        var wallPlane = 0;
        var wall = walls ? collider.NearestWall(from, to, box, pads, ref nearest, out wallPlane) : null;
        var (hit, plane) = NearestObject(from, to, box, pads, shooter, target, how, ref nearest);
        if (hit is not null)
        {
            return Met(hit, plane, from, ref to, target, pads);
        }
        if (wall is not { } w)
        {
            return 0;
        }
        var diagonal = _hull.FromWall(w.Corner, w.Flags, pads);
        var fraction = ObjectCollider.Fraction(_hull, from, to, wallPlane);
        if (diagonal)
        {
            _hull.UseBoxNormals();
        }
        to = ObjectCollider.Along(from, to, fraction);
        return ObjectCollider.HitWall;
    }

    // C: fabs, fcomp qword, ja: not above 0.5, NaN included, becomes +0
    private static float Count(float value) => X87.Above(X87.Abs(value), SmallestStep) ? value : 0f;

    /// <summary>
    /// A shot over 2,048 units does not meet anything near its shooter: within a third of the way, a line that stays within it meets nothing, and one that leaves
    /// it starts at that third, along the line from the shooter to the target.
    /// </summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    // C: the distance is stored as a float and compared unrounded; the third is a double; jae skips, so a NaN distance from the shooter counts as within
    private bool ClearOfShooter(ref Vec3 from, Vec3 to, int shooter, int target)
    {
        var shooterAt = table[shooter].Position;
        var targetAt = table[target].Position;
        var apart = VectorMath.Magnitude(VectorMath.Delta(shooterAt, targetAt));
        if (!X87.Above(apart, FarShot))
        {
            return true;
        }
        var third = (float)apart * ShooterShare;
        if (X87.AboveOrEqual(VectorMath.Magnitude(VectorMath.Delta(from, shooterAt)), third))
        {
            return true;
        }
        if (!X87.AboveOrEqual(VectorMath.Magnitude(VectorMath.Delta(from, to)), third))
        {
            return false;
        }
        var way = VectorMath.Normalized(VectorMath.Delta(shooterAt, targetAt));
        from = VectorMath.Sum(from, VectorMath.Scale(way, (float)third));
        return true;
    }

    /// <summary>The object of the level the line meets first, nearer than <paramref name="nearest"/>, and the plane of its box it meets; the grid cells walked are those the line's ends lie in and their neighbours.</summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    // C: the cells are walked z outer, x inner; distances below zero are no hit, and a NaN distance counts as nearer (fcomp, jae)
    private (WorldObject? Hit, int Plane) NearestObject(Vec3 from, Vec3 to, HullBox box, HullBox pads, int shooter, int target, int how, ref float nearest)
    {
        var (fx, fz) = ObjectGrid.CellOf(from);
        var (tx, tz) = ObjectGrid.CellOf(to);
        WorldObject? hit = null;
        var plane = -1;
        var (z0, z1) = fz < tz ? (fz, tz) : (tz, fz);
        var (x0, x1) = fx < tx ? (fx, tx) : (tx, fx);
        for (var z = z0 - 1; z <= z1 + 1; z++)
        {
            if ((uint)z >= ObjectGrid.Size)
            {
                continue;
            }
            for (var x = x0 - 1; x <= x1 + 1; x++)
            {
                if ((uint)x >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = world.Grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if (new ObjectRef(o.ObjectTag).IsItem || PassesThrough(o, shooter, target, how) || !InBox(box, o, pads, Reach(o, target)))
                    {
                        continue;
                    }
                    _hull.FromObject(o, pads);
                    var d = _hull.HitDistance(from, to, out var p);
                    if (!X87.Above(0.0, d) && X87.Below(d, nearest))
                    {
                        nearest = d;
                        hit = o;
                        plane = p;
                    }
                }
            }
        }
        return (hit, plane);
    }

    /// <summary>
    /// Whether the line passes through an object: props when <c>how</c> says so, turning objects, objects under a unit wide, and creatures out of use, dying,
    /// let through, riding, or the shooter itself. The target is never passed through but by the props' rule.
    /// </summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    // C: the radius is compared as an integer against 1.0's bits, so a negative radius is too small and a NaN is wide enough
    private bool PassesThrough(WorldObject o, int shooter, int target, int how)
    {
        var through = (how & PassProps) != 0 && new ObjectRef(o.ObjectTag).IsProp;
        if (o.HasTurningObject || X87.BitsBelow(o.ModelRadius, 1f))
        {
            return true;
        }
        if (!new ObjectRef(o.ObjectTag).IsCreature)
        {
            return through;
        }
        var mon = o.Slot;
        if (mon == target)
        {
            return through;
        }
        var c = table[mon];
        return through || c.InUse == 0 || c.DeathState >= DeathStates.Dead || (c.AiFlags & CreatureFlags.GhostLike) != 0 || c.Riding != -1 || mon == shooter;
    }

    // the box's share: another creature's box is a third as wide when the line has a target, the target's 1.7 times; any other object's as it is
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    private static float Reach(WorldObject o, int target)
    {
        if (!new ObjectRef(o.ObjectTag).IsCreature || target == -1)
        {
            return AnyObject;
        }
        return o.Slot == target ? OwnTarget : OtherCreature;
    }

    /// <summary>Can the move's box reach the object's, its width scaled by <paramref name="reach"/> and widened by the pads?</summary>
    // orig: SM_obj_ObjInBounds_ (obj_phys.c); as the original behaves
    // C: jae, then jbe: a NaN top rules the object out, a NaN bottom does not; each corner is rounded, then the pad added and rounded again
    private static bool InBox(HullBox box, WorldObject o, HullBox pads, float reach)
    {
        var b = o.CollisionBase;
        var across = (double)reach * o.ModelRadius * BoxShare;
        var low = new Vec3((float)(b.X - across), (float)((double)b.Y - o.ModelLift), (float)(b.Z - across));
        var high = new Vec3((float)(b.X + across), (float)((double)b.Y + o.ModelLift), (float)(b.Z + across));
        low = VectorMath.Sum(low, pads.Mins);
        high = VectorMath.Sum(high, pads.Maxs);
        return Reaches(low.X, high.X, box.Mins.X, box.Maxs.X) && Reaches(low.Y, high.Y, box.Mins.Y, box.Maxs.Y) && Reaches(low.Z, high.Z, box.Mins.Z, box.Maxs.Z);
    }

    private static bool Reaches(float low, float high, float boxMin, float boxMax) => X87.AboveOrEqual(high, boxMin) && X87.BelowOrEqual(low, boxMax);

    /// <summary>Whether a place lies inside an object's box (no pads).</summary>
    // orig: InObjSpace_ (obj_phys.c); as the original behaves
    // C: jbe, then jae: a NaN coordinate is past no top but below every bottom, so it is outside
    private static bool InsideBox(Vec3 at, WorldObject o)
    {
        var b = o.CollisionBase;
        var across = (double)o.ModelRadius * BoxShare;
        var low = new Vec3((float)(b.X - across), (float)((double)b.Y - o.ModelLift), (float)(b.Z - across));
        var high = new Vec3((float)(b.X + across), (float)((double)b.Y + o.ModelLift), (float)(b.Z + across));
        return Within(at.X, low.X, high.X) && Within(at.Y, low.Y, high.Y) && Within(at.Z, low.Z, high.Z);
    }

    private static bool Within(float v, float low, float high) => X87.BelowOrEqual(v, high) && X87.AboveOrEqual(v, low);

    /// <summary>What the line met: its own target takes it to three quarters of the target's height at its place; anything else stops it half a unit short of the face.</summary>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); as the original behaves
    // C: the face's flags g_ohit_top and g_ohit_bottom are set for any other object (the walk's collider keeps them)
    private int Met(WorldObject hit, int plane, Vec3 from, ref Vec3 to, int target, HullBox pads)
    {
        if (new ObjectRef(hit.ObjectTag).IsCreature && hit.Slot == target)
        {
            var c = table[target];
            to = c.Position with { Y = (float)(c.Height * AimHeight + c.Position.Y) };
            return (int)hit.ObjectTag;
        }
        _hull.FromObject(hit, pads);
        var fraction = ObjectCollider.Fraction(_hull, from, to, plane);
        collider.LandedOnTop = plane == 0;
        collider.HitFromBelow = plane == 1;
        to = ObjectCollider.Along(from, to, fraction);
        return (int)hit.ObjectTag;
    }
}

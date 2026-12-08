using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The line a spellcasting monster checks for an intervening model.</summary>
// new: the ordered spell sight tests in smcoll.c
public static class SpellSight
{
    /// <summary>Clips the endpoint against the level, then returns the tag of the first model sample that hits.</summary>
    // orig: AI_SM_Line_Collide_ (smcoll.c)
    public static int Trace(ObjectGrid grid, WorldObject? caster, Vec3 from, ref Vec3 to, LevelLine clip)
    {
        clip(from, ref to);
        return Segment(grid, caster, from, ref to);
    }

    /// <summary>Samples at 64-unit intervals. The termination test uses the distance before the sample's advance.</summary>
    // orig: AI_SM_Model_Seg_Collide_ (smcoll.c); loop
    public static int Segment(ObjectGrid grid, WorldObject? caster, Vec3 from, ref Vec3 to)
    {
        var delta = VectorMath.Delta(from, to);
        var step = VectorMath.Scale(VectorMath.Normalized(delta), 64f);
        var length = (float)VectorMath.Magnitude(delta);
        var point = from;
        float distance;
        do
        {
            distance = (float)VectorMath.Magnitude(VectorMath.Delta(from, point));
            var next = VectorMath.Sum(point, step);
            var tag = At(grid, caster, next);
            if (tag != 0)
            {
                to = next;
                return tag;
            }
            if (next == point)
            {
                // The original repeats an empty stationary sample forever on a zero-length line.
                return 0;
            }
            point = next;
        } while (distance <= length);
        return 0;
    }

    /// <summary>Scans the nine neighbouring cell lists and retains the last matching object.</summary>
    // orig: AI_SM_Model_Collide_ (smcoll.c); outer Z loop and inner X loop
    public static int At(ObjectGrid grid, WorldObject? caster, Vec3 point)
    {
        var (cx, cz) = ObjectGrid.CellOf(point);
        var hit = 0;
        for (var z = int.Max(cz - 1, 0); z <= int.Min(cz + 1, ObjectGrid.Size); z++)
        {
            for (var x = int.Max(cx - 1, 0); x <= int.Min(cx + 1, ObjectGrid.Size); x++)
            {
                for (var body = grid.Head(x, z); body is not null; body = body.GridNext)
                {
                    var tag = Target(caster, body);
                    if (tag != 0 && Intersects(Bounds(body, 1f), point, 1f))
                    {
                        hit = tag;
                    }
                }
            }
        }
        return hit;
    }

    /// <summary>Returns the candidate's tag. A rider, ghost, dead creature, loose item or the caster is skipped.</summary>
    // orig: AI_SM_GObj_Collide_Valid_ (smcoll.c)
    public static int Target(WorldObject? caster, WorldObject candidate)
    {
        var tag = new ObjectRef(candidate.ObjectTag);
        if (ReferenceEquals(caster, candidate) || tag.IsItem)
        {
            return 0;
        }
        if (tag.IsCreature && (candidate.Creature is not { InUse: not 0, DeathState: < 3, Riding: -1 } c || (c.AiFlags & CreatureFlags.GhostLike) != 0))
        {
            return 0;
        }
        return tag.Word;
    }

    /// <summary>Builds the box from the object's origin and its model's radius and half-height.</summary>
    // orig: Effect_Build_Bounding_Box_ (smcoll.c); six single-precision stores
    public static HullBox Bounds(WorldObject body, float scale)
    {
        var p = body.Position;
        var radius = (double)scale * body.ModelRadius;
        return new(new((float)(p.X - radius), p.Y, (float)(p.Z - radius)),
            new((float)(p.X + radius), (float)(p.Y + 2.0 * body.ModelLift), (float)(p.Z + radius)));
    }

    /// <summary>Checks the squared distance from the point to the box, allowing the two corners in either order.</summary>
    // orig: Box_Sphere_Intersect_ (smcoll.c); the running sum is stored after each outside coordinate
    public static bool Intersects(HullBox box, Vec3 p, float radius)
    {
        static float Add(float sum, float p, float a, float b)
        {
            var separation = (double)p - float.Clamp(p, float.Min(a, b), float.Max(a, b));
            return (float)(sum + separation * separation);
        }
        var (lo, hi) = box;
        var sum = Add(0f, p.X, lo.X, hi.X);
        sum = Add(sum, p.Y, lo.Y, hi.Y);
        sum = Add(sum, p.Z, lo.Z, hi.Z);
        return (double)radius * radius >= sum;
    }
}

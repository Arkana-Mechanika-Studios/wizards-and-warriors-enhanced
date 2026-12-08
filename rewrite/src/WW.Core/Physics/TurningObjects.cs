using WW.Core.Collision;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>
/// The turning objects as the world meets them: which are near a point (through the object grid), the world clip's pass against their models, and a party member
/// climbing a ladder that is part of one. <see cref="Skip"/> is the one whose own move is under way.
/// </summary>
// new: holds g_RotObjSkip and the functions of rotobj.c that the clip and the physics call; tests: WorldMoveOracleTests
public sealed class TurningObjects(ObjectGrid grid)
{
    private const int MostGathered = 32;
    private const int ClippingHull = 1;
    private const int LevelModel = 0;
    private const int LadderContents = -5;
    private const byte GaveUp = 1;
    // orig: collide_seg2world_ (collide.c); the double 0.0625
    private const double LiftToModel = 0.0625;
    // orig: RotObjectLadder_ (rotobj.c); the floats (0.33), (16,000) and the immediates 64, 1.0 and 4,000
    private const float LadderReach = 64f;
    private const float LadderLift = 0.33f;
    private const float LadderSpeedScale = 16000f;
    private const float MostLadderSpeed = 4000f;
    private const float MostLadderSlope = 1f;

    /// <summary><c>g_RotObjSkip</c>: the turning object being moved, which the others do not meet; null otherwise.</summary>
    public TurningObject? Skip { get; set; }

    /// <summary>Whether a place is clear of the turning objects: false only when the first one gathered around it holds it in its model's rock.</summary>
    // orig: RObj_ValidArea_ (rotobj.c); as the original behaves: only the first gathered is tested, RotObjContents_r_ from node 0 in hull 1, its word -2 rock
    public bool Allows(Vec3 at)
    {
        var near = Gather(at);
        if (near.Count == 0)
        {
            return true;
        }
        var r = near[0];
        return (short)r.Model.ContentsAt(r.ToModel(at), 1) != CollisionHull.Solid;
    }

    /// <summary>The distinct turning objects of the 3 x 3 grid cells around a point, in the grid's order, at most 32, <see cref="Skip"/> left out.</summary>
    // orig: GatherRotObjects_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: z is the outer loop, x the inner; cells off the grid are passed over; past 32 the rest are dropped
    public List<TurningObject> Gather(Vec3 at)
    {
        var found = new List<TurningObject>();
        var (cx, cz) = ObjectGrid.CellOf(at);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if (z is < 0 or >= ObjectGrid.Size || x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if (o.Turning is { } t && t != Skip && !found.Contains(t) && found.Count < MostGathered)
                    {
                        found.Add(t);
                    }
                }
            }
        }
        return found;
    }

    /// <summary>
    /// The world clip's pass against the turning objects near the end so far: the segment again in each model's space, lifted by the step-up, moved or slid; an
    /// end in the model's solid goes to a free place nearby or back to the start. Null when none is near.
    /// </summary>
    // orig: collide_seg2world_ (collide.c); L_004EB77B to L_004EBA0D, as the original behaves; tests: WorldMoveOracleTests
    // C: the lift is tested on the step-up's bits without the sign; each move ORs its low byte into the flags, a stop in solid sets them to 1
    public TurningPass? Pass(WorldClip clip, Vec3 from, Vec3 start, Vec3 to, float stepUp, bool slides, byte flags, SlideRules rules)
    {
        var near = Gather(to);
        if (near.Count == 0)
        {
            return null;
        }
        foreach (var turning in near)
        {
            var mover = turning.Model.Mover;
            var modelStart = turning.ToModel(start);
            var modelEnd = turning.ToModel(to);
            // C: the step-up is tested on its bits without the sign (a minus zero does not lift, a NaN does)
            if (stepUp != 0f)
            {
                var modelFrom = turning.ToModel(from);
                modelStart = modelStart with { Y = (float)((double)stepUp * LiftToModel + modelStart.Y) };
                modelStart = clip.MoveIn(mover, modelFrom, modelStart).End;
            }
            if (VectorMath.IsAboutZero(VectorMath.Delta(modelStart, modelEnd)))
            {
                continue;
            }
            if (slides)
            {
                var slid = clip.SlideIn(mover, modelStart, modelEnd, rules);
                flags |= (byte)slid.Flags;
                modelEnd = slid.To;
            }
            else
            {
                var moved = clip.MoveIn(mover, modelStart, modelEnd);
                flags |= (byte)moved.Flags;
                modelEnd = moved.End;
            }
            if (HullQueries.IsValidPoint(mover.Hull, LevelModel, modelEnd))
            {
                to = turning.ToWorld(modelEnd);
                continue;
            }
            flags = GaveUp;
            to = turning.FindFreeSpace(turning.ToWorld(modelEnd)) ?? WorldClip.BackToStart(from);
        }
        return new TurningPass(to, flags, clip.Floor);
    }

    /// <summary>
    /// A party member at a ladder of a turning object: the old place in a ladder volume of its model (contents -5), the way 64 units ahead blocked. The climbing
    /// speed then follows the step just made, steeper is faster, at most 4,000; 0 when the step does not reach the ladder. Null when no turning object has one.
    /// </summary>
    // orig: RotObjectLadder_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the limits compare the floats' bits as signed integers (cmp, jle), so a negative NaN passes them; the speed's zero test is fcomp, jae
    public float? LadderSpeed(WorldClip clip, Creature climber, Vec3 oldPosition)
    {
        foreach (var turning in Gather(climber.Position))
        {
            var mover = turning.Model.Mover;
            var modelOld = turning.ToModel(oldPosition);
            if (mover.Hull.LeafContents[turning.Model.ContentsAt(modelOld, 0)] != LadderContents)
            {
                continue;
            }
            var ahead = turning.ToModel(VectorMath.Sum(VectorMath.Scale(climber.Facing, LadderReach), oldPosition));
            if (clip.MoveIn(mover, modelOld, ahead).Flags == 0)
            {
                continue;
            }
            if (clip.MoveIn(mover, modelOld, turning.ToModel(climber.Position)).Flags == 0)
            {
                return 0f;
            }
            var step = VectorMath.Normalized(VectorMath.Delta(oldPosition, climber.Position));
            var slope = (float)((double)step.Y + LadderLift);
            if (X87.BitsAbove(slope, MostLadderSlope))
            {
                slope = MostLadderSlope;
            }
            if (X87.AboveOrEqual(0.0, slope))
            {
                return 0f;
            }
            var speed = (float)((double)slope * LadderSpeedScale);
            return X87.BitsAbove(speed, MostLadderSpeed) ? MostLadderSpeed : speed;
        }
        return null;
    }
}

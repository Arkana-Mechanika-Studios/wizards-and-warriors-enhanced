using WW.Core.Characters;
using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>What the climbing test found: the way out it took.</summary>
// orig: CanClimbWall_ (wcoll.c); its ways out, as the original behaves
public enum ClimbCheck
{
    /// <summary>The wanted place is level with the old one: no direction to climb in.</summary>
    NoDirection,
    /// <summary>The old place is in no interior.</summary>
    Outdoors,
    /// <summary>On the ground, the point at holding height is not in open air.</summary>
    HoldNotOpen,
    /// <summary>On the ground, nothing is in the way at holding height: no wall to hold on to.</summary>
    HoldClear,
    /// <summary>The point at the top of the reach is not in open air.</summary>
    TopNotOpen,
    /// <summary>Something is in the way at the top of the reach.</summary>
    TopBlocked,
    /// <summary>The creature can climb.</summary>
    Climbs,
}

/// <summary>
/// Whether a creature at a wall can climb it: it looks along its way, from its old place, as high as it can reach. On the ground it also needs a wall at
/// holding height. How high it reaches comes from its body, and for a party member from its climbing skill, strength, body size and race.
/// </summary>
// orig: CanClimbWall_ (wcoll.c); checked against the original; tests: WorldMoveOracleTests
public static class WallClimb
{
    private const double ReachPastRadius = 256.0;
    private const int SkillReachPerLevel = 64;
    private const int MostSkillReach = 512;
    private const double ReachPerStrength = 20.0;
    private const short ShortReachRace = 5;
    private const double ShortReachShare = 0.6;
    private const short ShorterReachRace = 7;
    private const double ShorterReachShare = 0.75;
    private const double MostReachOverHeight = 256.0;
    private const float LeastReach = 768f;
    private const float MostReach = 1750f;
    private const double HoldHeight = 128.0;

    /// <summary>Whether the creature of the request can climb the wall it is at.</summary>
    public static bool CanClimb(MoveRequest request, float slopeY, Party party, IClipLevel level) => Check(request, slopeY, party, level) == ClimbCheck.Climbs;

    /// <summary>The climbing test, with the way out it took.</summary>
    /// <param name="request">The move: its old place and its object, whose creature (<c>s_pmonster</c> in the original) is the climber.</param>
    /// <param name="slopeY">The height after the slope step, which the sights start origin.</param>
    /// <param name="party">The party's records, read for a climber in a party slot.</param>
    /// <param name="level">Which interior holds the old place, and its BSP.</param>
    // C: the y of the direction is computed and then overwritten with the integer 0 before VectorNormalize_
    public static ClimbCheck Check(MoveRequest request, float slopeY, Party party, IClipLevel level)
    {
        var body = request.Object;
        var climber = body.Creature ?? throw new InvalidOperationException("the climbing test needs a creature");
        var origin = request.OldPosition;
        var direction = VectorMath.Normalized(VectorMath.Delta(origin, climber.Position) with { Y = 0f });
        if (VectorMath.IsAboutZero(direction))
        {
            return ClimbCheck.NoDirection;
        }
        direction = VectorMath.Scale(direction, (float)((double)body.ModelRadius + ReachPastRadius));
        var reach = Reach(body, climber, party);
        var area = level.AreaAt(origin);
        if (area == -1)
        {
            return ClimbCheck.Outdoors;
        }
        var bsp = level.Area(area);
        var trace = new SegmentTrace();
        if ((body.State & PhysicsState.OnGround) != 0)
        {
            var hold = Look(bsp, origin, direction, (float)(slopeY + HoldHeight), trace);
            if (hold != SightResult.Blocked)
            {
                return hold == SightResult.NotOpen ? ClimbCheck.HoldNotOpen : ClimbCheck.HoldClear;
            }
        }
        return Look(bsp, origin, direction, (float)((double)reach + slopeY), trace) switch
        {
            SightResult.NotOpen => ClimbCheck.TopNotOpen,
            SightResult.Blocked => ClimbCheck.TopBlocked,
            _ => ClimbCheck.Climbs,
        };
    }

    // new: what one sight found
    private enum SightResult { NotOpen, Blocked, Clear }

    // orig: CanClimbWall_ (wcoll.c); one of its two sights, as the original behaves
    // C: both ends stand at the same height; the end's x and z are the direction plus the old place, each rounded; the y sum is computed and dropped
    private static SightResult Look(BspArea bsp, Vec3 origin, Vec3 direction, float y, SegmentTrace trace)
    {
        var start = origin with { Y = y };
        var end = new Vec3((float)((double)direction.X + origin.X), y, (float)((double)direction.Z + origin.Z));
        if (!bsp.IsOpenAt(start))
        {
            return SightResult.NotOpen;
        }
        return bsp.CanSee(start, end, trace) ? SightResult.Clear : SightResult.Blocked;
    }

    // orig: CanClimbWall_ (wcoll.c); the reach, as the original behaves
    // C: a party member's skill, height and strength are summed in a register and stored once; the body size comes off after that store, the race's
    // share after the next. The limits: below the lift or NaN gives the lift, else above height + 256 (a double) gives that; below 768 or NaN gives 768
    /// <summary>How high the creature reaches: from its height, and for a party member from its climbing skill, strength, body size and race; within 768 and 1750.</summary>
    public static float Reach(WorldObject body, Creature climber, Party party)
    {
        float reach;
        if (body.Slot < Party.Size)
        {
            var member = party[body.Slot] ?? throw new InvalidOperationException("the climbing test reached a party slot with no record");
            var skill = member.SkillLevel(Skill.Athletics) * SkillReachPerLevel;
            if (skill > MostSkillReach)
            {
                skill = MostSkillReach;
            }
            reach = (float)((double)member.Score(Ability.Strength) * ReachPerStrength + ((double)skill + climber.Height));
            reach = (float)((double)reach - member.BodySize);
            if (member.Race == ShortReachRace)
            {
                reach = (float)(reach * ShortReachShare);
            }
            else if (member.Race == ShorterReachRace)
            {
                reach = (float)(reach * ShorterReachShare);
            }
        }
        else
        {
            var type = climber.Type ?? throw new InvalidOperationException("the climbing test reached a creature with no template");
            reach = (float)((double)climber.Height - type.Mass);
        }
        if (!X87.AboveOrEqual(reach, body.ModelLift))
        {
            reach = body.ModelLift;
        }
        else
        {
            var most = (double)climber.Height + MostReachOverHeight;
            if (X87.Above(reach, most))
            {
                reach = (float)most;
            }
        }
        if (!X87.AboveOrEqual(reach, LeastReach))
        {
            reach = LeastReach;
        }
        return X87.Above(reach, MostReach) ? MostReach : reach;
    }
}

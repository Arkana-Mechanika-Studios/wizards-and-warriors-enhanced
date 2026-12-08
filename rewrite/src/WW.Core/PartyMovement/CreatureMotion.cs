using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>Small rules about a creature's orientation and what it rides, shared by the party's steering, its body and its marching order.</summary>
// new: gathers the small helpers of monster.c, rotobj.c and deep6.c that the party's movement calls
public static class CreatureMotion
{
    private const int TurnSteps = 1024;
    private const int QuarterTurn = 256;
    private const int StepMask = 0x3FF;
    private const int AtanScale = 64;
    // orig: VecAngle_ (deep6.c); the radians-to-steps factor 65536 / (2 pi), as the original behaves
    private const double RadiansToSteps = 10430.37835047045;
    private const byte TurningObjectIsBoat = 0x02;

    /// <summary>Rebuilds the orientation from the three angles: the identity turned by the heading, then the roll, then the pitch, each cut to whole steps.</summary>
    // orig: Monster_UpdateMatrix_ (monster.c); tests: WorldMoveOracleTests
    public static void UpdateMatrix(Creature c)
    {
        var trig = TrigTables.Game;
        var m = trig.TurnY(Mat3.Identity, X87.Chop(c.Angles.Y));
        m = trig.TurnZ(m, X87.Chop(c.Angles.Z));
        c.Orientation = trig.TurnX(m, X87.Chop(c.Angles.X));
    }

    /// <summary>Whether a creature rides a turning object that is a boat (its flag 2).</summary>
    // orig: MountedOnBoat_ (rotobj.c); tests: WorldMoveOracleTests
    public static bool MountedOnBoat(Creature c, ObjectWorld world) =>
        c.Riding != -1 && world.CreatureObjects.TryGetValue(c.Riding, out var mount) && (mount.TurningMode & TurningObjectIsBoat) != 0;

    /// <summary>The signed difference of two headings, in -512 .. 512.</summary>
    // orig: VecAngleDif_ (deep6.c); as the original behaves; tests: WorldMoveOracleTests
    public static int AngleDifference(int a, int b)
    {
        var d = (a & StepMask) - (b & StepMask);
        return d > QuarterTurn * 2 ? d - TurnSteps : d < -QuarterTurn * 2 ? d + TurnSteps : d;
    }

    /// <summary>The heading from (x1, z1) to (x2, z2) in steps of 1/1024 of a turn; 0 when the two are the same point.</summary>
    // orig: VecAngle_ (deep6.c); tests: WorldMoveOracleTests
    // C: the differences are integers, the atan2 is cut with __CHP before the division by 64, which truncates
    public static int Heading(int x1, int z1, int x2, int z2)
    {
        var dx = (double)unchecked(x2 - x1);
        var dz = (double)unchecked(z2 - z1);
        if (dx == 0.0 && dz == 0.0)
        {
            return 0;
        }
        return (TurnSteps - X87.Chop(X87.Atan2(dz, dx) * RadiansToSteps) / AtanScale + QuarterTurn) & StepMask;
    }
}

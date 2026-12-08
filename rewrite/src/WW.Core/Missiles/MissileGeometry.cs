using WW.Core.Collision;

namespace WW.Core.Missiles;

/// <summary>The angle and matrix helpers a missile's flight builds its course with.</summary>
// new: gathers deep6.c's VecVAngle_ and VecBaseToDestDirMat_, which only the flight and the spells' effects use
public static class MissileGeometry
{
    private const int TurnSteps = 1024;
    private const int QuarterTurn = 256;
    private const int StepMask = 0x3FF;
    private const int AtanScale = 64;
    // orig: VecVAngle_ (deep6.c); the radians-to-steps factor, 65536 / (2 pi)
    private const double RadiansToSteps = 10430.37835047045;

    /// <summary>
    /// The pitch of the line from <paramref name="from"/> to <paramref name="to"/>, in steps of 1/1024 of a turn: 256 less the angle of the line from the vertical;
    /// a vertical line gives 256 going down (or level), -256 going up.
    /// </summary>
    // orig: VecVAngle_ (deep6.c); as the original behaves
    // C: the differences are doubles of the floats; the vertical test is on their bits (a minus zero is zero); atan2 of the horizontal length over the rise, cut, then
    // C: divided by 64 truncating; a NaN rise counts as going up
    public static int Pitch(Vec3 from, Vec3 to)
    {
        var dx = (double)to.X - from.X;
        var dz = (double)to.Z - from.Z;
        var dy = (double)to.Y - from.Y;
        if (dx == 0.0 && dz == 0.0)
        {
            return X87.AboveOrEqual(0.0, dy) ? QuarterTurn : -QuarterTurn;
        }
        var across = X87.Sqrt(dx * dx + dz * dz);
        return (TurnSteps - X87.Chop(X87.Atan2(across, dy) * RadiansToSteps) / AtanScale + QuarterTurn) & StepMask;
    }

    /// <summary>
    /// The matrix that looks from <paramref name="from"/> to <paramref name="to"/>: row 2 the unit direction, row 0 square to it in the level plane (not of unit
    /// length), row 1 their cross product made unit.
    /// </summary>
    // orig: VecBaseToDestDirMat_ (deep6.c); as the original behaves; VectorNormalize_ (mathlib.c), CrossProduct_ (mathlib.c) are C#
    // C: row 0 is (-z, +0, x) of the normalised direction; the fourth argument is never read
    public static Mat3 Facing(Vec3 from, Vec3 to)
    {
        var d = VectorMath.Normalized(VectorMath.Delta(from, to));
        var right = new Vec3(-d.Z, 0f, d.X);
        var up = VectorMath.Normalized(VectorMath.Cross(d, right));
        return new Mat3(right.X, right.Y, right.Z, up.X, up.Y, up.Z, d.X, d.Y, d.Z);
    }

    /// <summary>Row 2 of a matrix.</summary>
    // new: the original reads it as the vector at +0x18 of a MAT3
    public static Vec3 Back(Mat3 m) => new(m.M20, m.M21, m.M22);
}

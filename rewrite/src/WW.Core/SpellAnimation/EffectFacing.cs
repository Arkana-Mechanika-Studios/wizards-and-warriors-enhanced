using WW.Core.Collision;

namespace WW.Core.SpellAnimation;

/// <summary>The matrix an effect's body or polygon model is turned by when it is made: it looks from one point to another.</summary>
// new: holds spelleff.c's matrixFromVectors_, which only Effect_Create_ calls
public static class EffectFacing
{
    /// <summary>
    /// Row 2 the unit direction from <paramref name="from"/> to <paramref name="to"/>, row 0 square to it in the level plane (z, 0, -x of the direction, not
    /// made unit), row 1 their cross product made unit. Two equal points give a direction of no length, which stays as it is: every row is then zero.
    /// </summary>
    // orig: matrixFromVectors_ (spelleff.c); as the original behaves; VectorNormalize_, CrossProduct_ (mathlib.c) are C#
    // C: row 0 is (+z, 0, -x) (fchs of x): the opposite of VecBaseToDestDirMat_'s (-z, 0, +x), so rows 0 and 1 are those of MissileGeometry.Facing negated
    public static Mat3 FromVectors(Vec3 from, Vec3 to)
    {
        var d = VectorMath.Normalized(VectorMath.Delta(from, to));
        var across = new Vec3(d.Z, 0f, -d.X);
        var up = VectorMath.Normalized(VectorMath.Cross(d, across));
        return new Mat3(across.X, across.Y, across.Z, up.X, up.Y, up.Z, d.X, d.Y, d.Z);
    }
}

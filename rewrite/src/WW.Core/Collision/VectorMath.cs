namespace WW.Core.Collision;

/// <summary>
/// The vector steps collision uses, computed as the x87 did under the game's word: in <see cref="double"/>, rounded to <see cref="float"/> only where the
/// original stores (float-policy.md).
/// </summary>
// new: names the arithmetic shared by the collide.c and mathlib.c functions cited on each method
public static class VectorMath
{
    /// <summary><c>p · n - d</c>, unrounded: the side of a plane.</summary>
    // orig: nClassifyPoint_ (collide.c), SplitSegment_ (collide.c); their inline sequence, as the original behaves
    // C: the distance comes off last, after the sum: the sum rounds at each step, so this grouping is part of the result
    public static double PlaneSide(Vec3 p, HullPlane plane) => Dot(p, plane.Normal) - plane.Distance;

    /// <summary><c>p · n</c>, unrounded, in the order the original adds.</summary>
    // orig: StopAtBSPCollision_ (collide.c); its inline sequence, as the original behaves
    // C: z is added last: the first sum rounds, so the grouping is part of the result (the original adds y and x, which commute, first)
    public static double Dot(Vec3 p, Vec3 n) => (double)p.Y * n.Y + (double)p.X * n.X + (double)p.Z * n.Z;

    /// <summary><c>b - a</c>, each component rounded to a float.</summary>
    // orig: SplitSegment_ (collide.c); its inline sequence, as the original behaves
    public static Vec3 Delta(Vec3 a, Vec3 b) =>
        new((float)((double)b.X - a.X), (float)((double)b.Y - a.Y), (float)((double)b.Z - a.Z));

    /// <summary><c>a + b</c>, each component rounded to a float.</summary>
    // orig: SplitSegment_ (collide.c); its inline sequence, as the original behaves
    public static Vec3 Sum(Vec3 a, Vec3 b) =>
        new((float)((double)a.X + b.X), (float)((double)a.Y + b.Y), (float)((double)a.Z + b.Z));

    /// <summary>v scaled by a float, each component rounded to a float.</summary>
    // orig: VectorScale_ (mathlib.c); checked against the original; tests: CollisionOracleTests
    // C: the scale arrives as a float: the caller's unrounded value is rounded when pushed
    public static Vec3 Scale(Vec3 v, float scale) =>
        new((float)((double)v.X * scale), (float)((double)v.Y * scale), (float)((double)v.Z * scale));

    /// <summary>The squared length of v, unrounded, adding from zero in the original's order.</summary>
    // orig: ep_vecdist_ (bsp_phys.c); its loop, which ep_HitWorld_ repeats inline, as the original behaves; tests: MoveOracleTests
    // C: each square and sum stays in the register: only the caller's store rounds
    public static double LengthSquared(Vec3 v) => 0.0 + (double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z;

    /// <summary>The length of v: the sum of squares is not rounded before the root.</summary>
    // orig: VectorMagnitude_ (mathlib.c); checked against the original; tests: CollisionOracleTests
    // C: the original stores the sum in a float on the way (fst) but takes the root of the unrounded register
    public static double Magnitude(Vec3 v) => X87.Sqrt(LengthSquared(v));

    /// <summary>v turned by a matrix: each result is the row-times-column sum, rounded to a float only at the end.</summary>
    // orig: asm_rotate_vec_ (_math.ASM); checked against the original; tests: MoveOracleTests
    // C: x comes first, then y, then z: the first sum rounds, so the grouping is part of the result
    public static Vec3 Rotate(Vec3 v, Mat3 m) => new(
        (float)((double)v.X * m.M00 + (double)v.Y * m.M10 + (double)v.Z * m.M20),
        (float)((double)v.X * m.M01 + (double)v.Y * m.M11 + (double)v.Z * m.M21),
        (float)((double)v.X * m.M02 + (double)v.Y * m.M12 + (double)v.Z * m.M22));

    /// <summary><c>a x b</c>, each component rounded to a float.</summary>
    // orig: CrossProduct_ (mathlib.c); checked against the original; tests: MoveOracleTests
    // orig: Vec3_CrossProduct_ (vector.c); the same products, checked against the original; tests: WorldMoveOracleTests
    public static Vec3 Cross(Vec3 a, Vec3 b) => new(
        (float)((double)a.Y * b.Z - (double)a.Z * b.Y),
        (float)((double)a.Z * b.X - (double)a.X * b.Z),
        (float)((double)a.X * b.Y - (double)a.Y * b.X));

    /// <summary>v at length one; a v of no length stays as it is.</summary>
    // orig: VectorNormalize_ (mathlib.c); checked against the original; tests: MoveOracleTests
    // C: the length is rounded to a float before it divides; what rounds to zero leaves v alone, and a NaN length does not
    public static Vec3 Normalized(Vec3 v)
    {
        var length = (float)Magnitude(v);
        return length == 0f ? v : new Vec3((float)((double)v.X / length), (float)((double)v.Y / length), (float)((double)v.Z / length));
    }

    /// <summary>v at length one, the other way the original has: the length is not rounded and each component is multiplied by its inverse; a v of no length gives NaN or infinities.</summary>
    // orig: Vec3_Normalize_ (vector.c); checked against the original; tests: WorldMoveOracleTests
    // C: the squares are added y, x, z; fsqrt, then fld1 and fdivrp keep 1 / length in a register; no zero test
    public static Vec3 NormalizedByInverse(Vec3 v)
    {
        var inverse = 1.0 / X87.Sqrt((double)v.Y * v.Y + (double)v.X * v.X + (double)v.Z * v.Z);
        return new Vec3((float)(v.X * inverse), (float)(v.Y * inverse), (float)(v.Z * inverse));
    }

    /// <summary>v pointing the other way: each sign flips, zero included.</summary>
    // orig: VectorInverse_ (mathlib.c); checked against the original; tests: MoveOracleTests
    public static Vec3 Negated(Vec3 v) => new(-v.X, -v.Y, -v.Z);

    /// <summary>Whether v is the zero vector as the original's vector test sees it: no component further than 0.001 from zero; a NaN component counts as zero.</summary>
    // orig: VectorCompare_ (mathlib.c) against the zero vector; its limit, the double, checked against the original; tests: WorldMoveOracleTests
    // C: fabs, fcomp qword, jbe; the limit is 0.001, not 0.0001 (stateful-chain.md)
    public static bool IsAboutZero(Vec3 v) =>
        X87.BelowOrEqual(X87.Abs(v.X), NearZero) && X87.BelowOrEqual(X87.Abs(v.Y), NearZero) && X87.BelowOrEqual(X87.Abs(v.Z), NearZero);

    private const double NearZero = 0.001;
}

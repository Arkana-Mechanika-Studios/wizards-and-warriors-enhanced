using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// Four planes around a turning object's footprint, as a tiny hull: in front of any plane is open (contents -1), behind all four is solid (-2). The original
/// keeps them in the globals rhull_norms and rhull_dists, rebuilt for each test.
/// </summary>
/// <param name="planes">The planes, in the order the hull tests them.</param>
// orig: rhull_norms, rhull_dists, rhull_nodes (rotobj.c); the hull RotObj_MakeCollideBSP_ (rotobj.c) fills
public sealed class Footprint(HullPlane[] planes)
{
    private const double Thickness = 0.0001;
    private const int Open = -1;
    private const int Solid = -2;
    private const int StartPlane = -1;
    private const int InFront = 0, Behind = 1, OnPlane = 2;

    /// <summary>The planes, in the order the hull tests them.</summary>
    public HullPlane[] Planes { get; } = planes;

    /// <summary>Whether the segment from <paramref name="a"/> to <paramref name="b"/> enters the solid through one of the planes; a start inside does not count.</summary>
    // orig: RotObj_Hit_ (rotobj.c); tests: WorldMoveOracleTests
    public bool Stops(Vec3 a, Vec3 b)
    {
        var hit = (Found: false, Plane: StartPlane);
        Clip(a, b, StartPlane, 0, ref hit);
        return hit.Found && hit.Plane >= 0;
    }

    // orig: RotObj_ClipToHull_r_ (rotobj.c); tests: WorldMoveOracleTests
    // C: node n's children are rhull_nodes[2n] (in front) and [2n + 1]: -1 for every front child, the next plane behind, solid behind the last
    private void Clip(Vec3 a, Vec3 b, int plane, int node, ref (bool Found, int Plane) hit)
    {
        if (hit.Found)
        {
            return;
        }
        if (node < 0)
        {
            if (node == Solid)
            {
                hit = (true, plane);
            }
            return;
        }
        var front = Open;
        var back = node == Planes.Length - 1 ? Solid : node + 1;
        switch (Split(Planes[node], a, b, out var cut))
        {
            case SegmentSplit.InFront:
                Clip(a, b, plane, front, ref hit);
                break;
            case SegmentSplit.Behind:
                Clip(a, b, plane, back, ref hit);
                break;
            case SegmentSplit.CrossesFromFront:
                Clip(a, cut, plane, front, ref hit);
                Clip(cut, b, node, back, ref hit);
                break;
            case SegmentSplit.CrossesFromBehind:
                Clip(a, cut, plane, back, ref hit);
                Clip(cut, b, node, front, ref hit);
                break;
        }
    }

    // orig: RotObj_SplitSegment_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: each side is stored as a float and as a double; the double is tested against +-0.0001 (jbe, then jae: a NaN is behind), the floats make the
    // fraction. A segment with no end behind is in front, even when both ends lie on the plane
    private static SegmentSplit Split(HullPlane plane, Vec3 a, Vec3 b, out Vec3 cut)
    {
        cut = default;
        var sideA = VectorMath.PlaneSide(a, plane);
        var sideB = VectorMath.PlaneSide(b, plane);
        int whereA = Where(sideA), whereB = Where(sideB);
        if (whereA != Behind && whereB != Behind)
        {
            return SegmentSplit.InFront;
        }
        if (whereA != InFront && whereB != InFront)
        {
            return SegmentSplit.Behind;
        }
        var storedA = (float)sideA;
        var fraction = (float)(storedA / ((double)storedA - (float)sideB));
        cut = VectorMath.Sum(a, VectorMath.Scale(VectorMath.Delta(a, b), fraction));
        return whereA != Behind ? SegmentSplit.CrossesFromFront : SegmentSplit.CrossesFromBehind;
    }

    private static int Where(double side) => X87.Above(side, Thickness) ? InFront : X87.AboveOrEqual(side, -Thickness) ? OnPlane : Behind;
}

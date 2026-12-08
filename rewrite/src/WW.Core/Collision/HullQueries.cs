namespace WW.Core.Collision;

/// <summary>How a segment lies against a plane.</summary>
// orig: SplitSegment_ (collide.c); its return value
public enum SegmentSplit
{
    /// <summary>No end behind the plane.</summary>
    InFront = 0,

    /// <summary>No end in front of the plane.</summary>
    Behind = 1,

    /// <summary>The segment crosses, starting in front or on the plane.</summary>
    CrossesFromFront = 2,

    /// <summary>The segment crosses, starting behind.</summary>
    CrossesFromBehind = 3,
}

/// <summary>A piece of a cut segment, with the planes that bound its two ends (-1: the segment's own end).</summary>
// new: one entry of temp_points and temp_planes (collide.c)
public readonly record struct SegmentPiece(Vec3 Start, Vec3 End, int StartPlane, int EndPlane);

/// <summary>What a trace found, and every piece it cut on the way. Reused between traces.</summary>
// new: replaces the globals wascollide, collideplane, num_temp_points, temp_points and temp_planes (collide.c), which passed these results by side effect
public sealed class SegmentTrace
{
    private SegmentPiece[] _pieces = new SegmentPiece[64];

    /// <summary>The trace reached solid.</summary>
    public bool Hit { get; internal set; }

    /// <summary>The plane through which the segment entered solid; -1 when it started there.</summary>
    public int HitPlane { get; internal set; }

    /// <summary>How many pieces the trace cut.</summary>
    public int PieceCount { get; private set; }

    /// <summary>The pieces in the order cut; only the first <see cref="PieceCount"/> count.</summary>
    public ReadOnlySpan<SegmentPiece> Pieces => _pieces.AsSpan(0, PieceCount);

    /// <summary>Clears the trace.</summary>
    // orig: StopAtBSPCollision_ (collide.c); its start, as the original behaves
    // DIVERGENCE(undefined-memory): the original leaves the previous collideplane in place when nothing is hit; nothing reads it then
    internal void Reset()
    {
        Hit = false;
        HitPlane = -1;
        PieceCount = 0;
    }

    /// <summary>Adds two pieces to the stack.</summary>
    // orig: FindBSPCollision_r_ (collide.c); its piece allocation, as the original behaves
    // DIVERGENCE(undefined-memory): the original's stack holds 1024 pieces with no check, and goes on over the globals behind it; this one grows
    internal void AddPair(SegmentPiece first, SegmentPiece second)
    {
        if (PieceCount + 2 > _pieces.Length)
        {
            Array.Resize(ref _pieces, _pieces.Length * 2);
        }
        _pieces[PieceCount] = first;
        _pieces[PieceCount + 1] = second;
        PieceCount += 2;
    }
}

/// <summary>
/// "Can I get from A to B inside this indoor model?": hull queries of the original's collide.c. Rules get results returned, not left in globals; the
/// arithmetic follows the assembly step by step, because where it rounds decides the bits (float-policy.md).
/// </summary>
// new: holds the collide.c and collisio.c functions cited on each method; tests: CollisionOracleTests (bit by bit against the original on real BSP data)
public static class HullQueries
{
    /// <summary>Distance from a wall plane where a stopped segment ends: <c>0x3C23D70A</c> in the original, the float nearest 0.01.</summary>
    private const float StopOffset = 0.01f;

    /// <summary>Half the thickness of a plane for <see cref="Split"/>: closer than this is "on it". A double in the original.</summary>
    private const double PlaneThickness = 0.001;

    /// <summary>What <see cref="ModelCollisionDistance"/> gives when the way is free.</summary>
    public const float NoCollisionDistance = 999999f;

    /// <summary>Is the point strictly in front of the plane? A NaN side counts as in front.</summary>
    // orig: nClassifyPoint_ (collide.c); stub, as the original behaves; tests: CollisionOracleTests
    // C: fldz; fcompp; setb: 0 below the side, or unordered
    public static bool IsInFront(Vec3 point, HullPlane plane) => X87.Below(0.0, VectorMath.PlaneSide(point, plane));

    /// <summary>The contents code of the leaf of a hull tree that holds the point.</summary>
    // orig: collide_BSPvalidpoint_r_ (collide.c); stub, as the original behaves; tests: CollisionOracleTests
    // orig: ValidBSPPoint_ (collisio.c); the loop it calls, with its record flag off; tests: CollisionOracleTests
    // orig: TravHull_r_ (collisio.c); that loop (its node and plane record kept only under the flag), as the original behaves
    // DIVERGENCE(not-ported): ValidBSPPoint_'s record flag (it logs the path through the tree) is not in this chain: the callers ported here pass 0
    public static short ContentsAt(CollisionHull hull, int headNode, Vec3 point)
    {
        // C: the original keeps node numbers in 16 bits, from the head node on
        var node = (short)headNode;
        while (node >= 0)
        {
            var clip = hull.Nodes[node];
            node = IsInFront(point, hull.Planes[clip.Plane]) ? clip.Front : clip.Back;
        }
        return node;
    }

    /// <summary>The leaf of the visible tree (hull 0) that holds the point.</summary>
    // orig: bsp_getleaf_r_ (bsp.c); checked against the original; tests: WorldMoveOracleTests
    // C: from node 0 whatever the model, in 16-bit node numbers; front when the side is above zero or NaN (fcompp, jb); a child -n is leaf n - 1
    public static int DrawLeafAt(CollisionHull hull, Vec3 point)
    {
        short node = 0;
        while (node >= 0)
        {
            var clip = hull.DrawNodes[node];
            node = IsInFront(point, hull.Planes[clip.Plane]) ? clip.Front : clip.Back;
        }
        return ~node;
    }

    /// <summary>Is the point in open air of hull 1 of the model?</summary>
    // orig: ValidBSPPoint_ (collisio.c); test, checked against the original; tests: CollisionOracleTests
    // C: the third argument is the model number (the original calls it a hull): the hull is always 1
    public static bool IsValidPoint(CollisionHull hull, int model, Vec3 point) =>
        ContentsAt(hull, hull.HeadNodes[model][1], point) == CollisionHull.Empty;

    /// <summary>Is the point in open air of the given hull of the model? Hulls are clamped into 1..2; a model that does not exist is never open.</summary>
    // orig: collide_BSPvalidpoint_ (collide.c); stub, as the original behaves; tests: CollisionOracleTests
    public static bool IsValidPointInHull(CollisionHull hull, int model, int hullNumber, Vec3 point) =>
        model < hull.ModelCount && ContentsAt(hull, hull.HeadNodes[model][hullNumber < 1 ? 1 : hullNumber > 2 ? 2 : hullNumber], point) == CollisionHull.Empty;

    /// <summary>Sorts a segment against a plane and, when it crosses, gives the cut point. Closer than <paramref name="thickness"/> counts as on the plane.</summary>
    // orig: SplitSegment_ (collide.c); tests: CollisionOracleTests
    // orig: ep_SplitSegment_ (bsp_phys.c); the same steps with a limit of 0.0001, as the original behaves; tests: MoveOracleTests
    // C: the original's "d1 = f1" reads as a double of the rounded float, but the double holds the unrounded register (fst dword, fst qword): the limits
    // test the unrounded side, and the cut uses the rounded floats
    public static SegmentSplit Split(Vec3 start, Vec3 end, HullPlane plane, out Vec3 cut, double thickness = PlaneThickness)
    {
        var startSide = VectorMath.PlaneSide(start, plane);
        var endSide = VectorMath.PlaneSide(end, plane);
        var startPlace = Place(startSide, thickness);
        var endPlace = Place(endSide, thickness);
        cut = default;
        if (startPlace != PlaneFront && endPlace != PlaneFront)
        {
            return SegmentSplit.Behind;
        }
        if (startPlace != PlaneBehind && endPlace != PlaneBehind)
        {
            return SegmentSplit.InFront;
        }
        double near = (float)startSide;
        double far = (float)endSide;
        var fraction = (float)(near / (near - far));
        cut = VectorMath.Sum(start, VectorMath.Scale(VectorMath.Delta(start, end), fraction));
        return startPlace == PlaneBehind ? SegmentSplit.CrossesFromBehind : SegmentSplit.CrossesFromFront;
    }

    /// <summary>The drawing hull's split: like <see cref="Split"/>, but with no point behind the plane the whole segment counts as in front, tested first (a segment lying on the plane goes in front).</summary>
    // orig: dh_splitseg_ (drawhull.c); as the original behaves; tests: WorldMoveOracleTests
    public static SegmentSplit SplitForSight(Vec3 start, Vec3 end, HullPlane plane, out Vec3 cut, double thickness)
    {
        var startSide = VectorMath.PlaneSide(start, plane);
        var endSide = VectorMath.PlaneSide(end, plane);
        var startPlace = Place(startSide, thickness);
        var endPlace = Place(endSide, thickness);
        cut = default;
        if (startPlace != PlaneBehind && endPlace != PlaneBehind)
        {
            return SegmentSplit.InFront;
        }
        if (startPlace != PlaneFront && endPlace != PlaneFront)
        {
            return SegmentSplit.Behind;
        }
        double near = (float)startSide;
        double far = (float)endSide;
        var fraction = (float)(near / (near - far));
        cut = VectorMath.Sum(start, VectorMath.Scale(VectorMath.Delta(start, end), fraction));
        return startPlace == PlaneBehind ? SegmentSplit.CrossesFromBehind : SegmentSplit.CrossesFromFront;
    }

    private const int PlaneFront = 0;
    private const int PlaneBehind = 1;
    private const int PlaneOn = 2;

    // C: a NaN side falls through both tests of the original's branches (ja, then jae) to "behind", which C# comparisons would not
    private static int Place(double side, double thickness) =>
        X87.Above(side, thickness) ? PlaneFront : X87.Below(side, -thickness) ? PlaneBehind : PlaneOn;

    /// <summary>
    /// Walks the segment from <paramref name="start"/> toward <paramref name="end"/> through hull 1 of the model. On a wall returns true and moves
    /// <paramref name="end"/> to just short of it; a start outside open air gives false and an untouched trace.
    /// </summary>
    // orig: StopAtBSPCollision_ (collide.c); checked against the original; tests: CollisionOracleTests
    public static bool StopAtCollision(CollisionHull hull, int model, Vec3 start, ref Vec3 end, SegmentTrace trace)
    {
        trace.Reset();
        if (!IsValidPoint(hull, model, start))
        {
            return false;
        }
        // C: the original reads the head node as 16 bits
        Trace(hull, (short)hull.HeadNodes[model][1], start, end, -1, -1, start, trace);
        if (!trace.Hit || trace.HitPlane < 0)
        {
            return false;
        }
        var wall = hull.Planes[trace.HitPlane];
        // C: the side of the start is stored rounded, and only the test beside it sees it unrounded
        var startDot = VectorMath.Dot(start, wall.Normal);
        var offset = X87.Below(0.0, startDot - wall.Distance) ? StopOffset : -StopOffset;
        double startDotStored = (float)startDot;
        // C: the target distance is the sum of two floats, in a double, and the fraction reaches VectorScale_ rounded
        var fraction = (float)(((double)wall.Distance + offset - startDotStored) / (VectorMath.Dot(end, wall.Normal) - startDotStored));
        end = VectorMath.Sum(VectorMath.Scale(VectorMath.Delta(start, end), fraction), start);
        return true;
    }

    /// <summary>How far from the start a segment gets before hitting a wall of the model, or <see cref="NoCollisionDistance"/>; whether it hit comes back too.</summary>
    // orig: ModelCollisionDist_ (collide.c); checked against the original; tests: CollisionOracleTests
    // C: the global s_mcoll becomes the out parameter; the result is rounded to a float before it is returned
    public static float ModelCollisionDistance(CollisionHull hull, int model, Vec3 start, Vec3 end, SegmentTrace trace, out bool hit)
    {
        hit = StopAtCollision(hull, model, start, ref end, trace);
        return hit ? (float)VectorMath.Magnitude(VectorMath.Delta(start, end)) : NoCollisionDistance;
    }

    /// <summary>The recursion: cuts the piece at each node's plane and visits the part nearer the whole segment's start first, up to the first solid leaf.</summary>
    // orig: FindBSPCollision_r_ (collide.c); stub, as the original behaves; tests: CollisionOracleTests
    private static void Trace(CollisionHull hull, short node, Vec3 start, Vec3 end, int startPlane, int endPlane, Vec3 wholeStart, SegmentTrace trace)
    {
        if (trace.Hit)
        {
            return;
        }
        if (node < 0)
        {
            if (node == CollisionHull.Solid)
            {
                trace.HitPlane = startPlane;
                trace.Hit = true;
            }
            return;
        }
        var clip = hull.Nodes[node];
        var plane = hull.Planes[clip.Plane];
        var split = Split(start, end, plane, out var cut);
        if (split == SegmentSplit.InFront)
        {
            Trace(hull, clip.Front, start, end, startPlane, endPlane, wholeStart, trace);
            return;
        }
        if (split == SegmentSplit.Behind)
        {
            Trace(hull, clip.Back, start, end, startPlane, endPlane, wholeStart, trace);
            return;
        }
        var (front, back) = split == SegmentSplit.CrossesFromFront
            ? (new SegmentPiece(start, cut, startPlane, clip.Plane), new SegmentPiece(cut, end, clip.Plane, endPlane))
            : (new SegmentPiece(cut, end, clip.Plane, endPlane), new SegmentPiece(start, cut, startPlane, clip.Plane));
        trace.AddPair(front, back);
        // C: the order goes by the whole segment's start, not this piece's
        if (IsInFront(wholeStart, plane))
        {
            Trace(hull, clip.Front, front.Start, front.End, front.StartPlane, front.EndPlane, wholeStart, trace);
            Trace(hull, clip.Back, back.Start, back.End, back.StartPlane, back.EndPlane, wholeStart, trace);
        }
        else
        {
            Trace(hull, clip.Back, back.Start, back.End, back.StartPlane, back.EndPlane, wholeStart, trace);
            Trace(hull, clip.Front, front.Start, front.End, front.StartPlane, front.EndPlane, wholeStart, trace);
        }
    }
}

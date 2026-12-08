using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// The six planes the object tests clip a segment against: an object's box, or a wall tile's (axis-aligned, or turned 45 degrees when the wall is diagonal).
/// Plane i's back side leads to plane i + 1, the back of the last is solid: inside all six is a hit.
/// </summary>
// new: replaces ohull_norms, ohull_dists, ohull_nodes and obj_hitfound, obj_hitplane, obj_hitpoint (obj_phys.c), which passed these by side effect
internal sealed class ObjectHull
{
    private const int Planes = 6;
    private const int Empty = -1;
    private const int Solid = -2;
    private const double OnPlane = 0.0001;
    private const double BoxShare = 0.7071067812;
    private const double ReachDown = -4096.0;
    private const double WallHalfHeight = 4096.0;
    private const float TileSize = TerrainTiles.TileSize;
    private const double WallBelow = -512.0;
    private const double WallBeyond = 512.0;

    private readonly Vec3[] _boxNormals = [new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1), new(1, 0, 0), new(-1, 0, 0)];

    private readonly Vec3[] _diagonalNormals = Diagonal((float)X87.Sqrt(0.5));

    // orig: fwall_SetNormals_ (obj_phys.c); the turned normals, from the float of the root of 0.5
    private static Vec3[] Diagonal(float s) => [new(0, 1, 0), new(0, -1, 0), new(s, 0, s), new(-s, 0, -s), new(s, 0, -s), new(-s, 0, s)];

    public ObjectHull() => Normals = _boxNormals;

    private readonly float[] _distances = new float[Planes];

    /// <summary>The normals now in use: the box's, or the diagonal wall's.</summary>
    // orig: fwall_SetNormals_ (obj_phys.c); what it leaves in ohull_norms
    public Vec3[] Normals { get; private set; }

    /// <summary>A plane's distance.</summary>
    public float Distance(int plane) => _distances[plane];

    /// <summary>The hull of an object's box, widened by the mover's pads.</summary>
    // orig: obj_MakeHullDists_ (obj_phys.c); checked against the original; tests: WorldMoveOracleTests
    // C: each sum stays in the register and is rounded once; the lower planes are negated before they are stored
    public void FromObject(WorldObject o, HullBox pads)
    {
        var b = o.CollisionBase;
        _distances[0] = (float)((double)b.Y + o.ModelLift + pads.Maxs.Y);
        var bottom = (double)b.Y - o.ModelLift;
        if (o.ReachesDown)
        {
            bottom += ReachDown;
        }
        _distances[1] = (float)-(bottom + pads.Mins.Y);
        var half = o.ModelRadius * BoxShare;
        _distances[2] = (float)((double)b.Z + half + pads.Maxs.Z);
        _distances[3] = (float)-((double)b.Z - half + pads.Mins.Z);
        _distances[4] = (float)((double)b.X + half + pads.Maxs.X);
        _distances[5] = (float)-((double)b.X - half + pads.Mins.X);
    }

    /// <summary>The hull of a wall tile at <paramref name="corner"/> (its x and z corner, its ground height); true when the wall is diagonal and the normals turned.</summary>
    // orig: fwall_MakeHullDists_ (obj_phys.c); checked against the original; tests: WorldMoveOracleTests
    // C: the sides are not widened by the pads, only top and bottom; the corners of the diagonal walls are rounded to floats one step after another
    public bool FromWall(Vec3 corner, byte wall, HullBox pads)
    {
        _distances[0] = (float)((double)corner.Y + WallHalfHeight + pads.Maxs.Y);
        _distances[1] = (float)-((double)corner.Y - WallHalfHeight + pads.Mins.Y);
        var sides = wall & 0xF;
        if (sides is 0xF or 0)
        {
            _distances[3] = (float)-((double)corner.Z + WallBelow);
            _distances[5] = (float)-((double)corner.X + WallBelow);
            _distances[2] = (float)((double)corner.Z + TileSize + WallBeyond);
            _distances[4] = (float)((double)corner.X + TileSize + WallBeyond);
            return false;
        }
        Normals = _diagonalNormals;
        var n = Normals;
        var x1 = (float)((double)corner.X + TileSize);
        var x2 = (float)((double)x1 - TileSize);
        var z1 = (float)((double)corner.Z + TileSize);
        _distances[3] = Dot(n[3], corner.X, corner.Y, corner.Z);
        _distances[4] = Dot(n[4], x1, corner.Y, corner.Z);
        _distances[2] = Dot(n[2], x1, corner.Y, z1);
        _distances[5] = Dot(n[5], x2, corner.Y, z1);
        return true;
    }

    // C: y first, then x, then z, in the register
    private static float Dot(Vec3 n, float x, float y, float z) => (float)((double)n.Y * y + (double)n.X * x + (double)n.Z * z);

    /// <summary>Back to the box's normals.</summary>
    // orig: fwall_SetNormals_ (obj_phys.c) with 0; checked against the original
    public void UseBoxNormals() => Normals = _boxNormals;

    /// <summary>The squared distance from <paramref name="from"/> to where the segment enters the hull, rounded to a float; -1 when it does not.</summary>
    // orig: obj_HitDist_ (obj_phys.c), fwall_HitDist_ (obj_phys.c); their clip and distance, checked against the original; tests: WorldMoveOracleTests
    public float HitDistance(Vec3 from, Vec3 to, out int plane)
    {
        var hit = new Hit { Plane = -1 };
        Clip(from, to, -1, 0, ref hit);
        plane = hit.Plane;
        if (!hit.Found || hit.Plane < 0)
        {
            return -1f;
        }
        return (float)VectorMath.LengthSquared(VectorMath.Delta(from, hit.Point));
    }

    // new: the clip's result, passed down the recursion: replaces obj_hitfound, obj_hitplane, obj_hitpoint
    private struct Hit
    {
        public bool Found;
        public int Plane;
        public Vec3 Point;
    }

    // orig: obj_ClipToHull_r_ (obj_phys.c); checked against the original
    // C: the hit point's x goes through fld and fstp, y and z are copied as integers
    private void Clip(Vec3 start, Vec3 end, int lastPlane, int node, ref Hit hit)
    {
        if (hit.Found)
        {
            return;
        }
        if (node < 0)
        {
            if (node == Solid)
            {
                hit = new Hit { Found = true, Plane = lastPlane, Point = start with { X = X87.LoadStore(start.X) } };
            }
            return;
        }
        var front = Empty;
        var back = node == Planes - 1 ? Solid : node + 1;
        switch (Split(node, start, end, out var middle))
        {
            case SegmentSplit.InFront:
                Clip(start, end, lastPlane, front, ref hit);
                break;
            case SegmentSplit.Behind:
                Clip(start, end, lastPlane, back, ref hit);
                break;
            case SegmentSplit.CrossesFromFront:
                Clip(start, middle, lastPlane, front, ref hit);
                Clip(middle, end, node, back, ref hit);
                break;
            case SegmentSplit.CrossesFromBehind:
                Clip(start, middle, lastPlane, back, ref hit);
                Clip(middle, end, node, front, ref hit);
                break;
        }
    }

    // orig: obj_SplitSegment_ (obj_phys.c); checked against the original
    // C: each side is tested on its unrounded value, but the fraction uses both rounded to floats; a NaN side counts as behind
    private SegmentSplit Split(int plane, Vec3 start, Vec3 end, out Vec3 middle)
    {
        middle = default;
        var n = Normals[plane];
        var d1 = (double)start.Y * n.Y + (double)start.X * n.X + (double)start.Z * n.Z - _distances[plane];
        var d2 = (double)end.Y * n.Y + (double)end.X * n.X + (double)end.Z * n.Z - _distances[plane];
        var side1 = Side(d1);
        var side2 = Side(d2);
        if (side1 != 1 && side2 != 1)
        {
            return SegmentSplit.InFront;
        }
        if (side1 != 0 && side2 != 0)
        {
            return SegmentSplit.Behind;
        }
        var f1 = (double)(float)d1;
        var fraction = (float)(f1 / (f1 - (float)d2));
        middle = VectorMath.Sum(start, VectorMath.Scale(VectorMath.Delta(start, end), fraction));
        return side1 == 1 ? SegmentSplit.CrossesFromBehind : SegmentSplit.CrossesFromFront;
    }

    // orig: obj_SplitSegment_ (obj_phys.c); its side test: 0 in front, 1 behind, 2 on the plane
    private static int Side(double d) => X87.Above(d, OnPlane) ? 0 : X87.AboveOrEqual(d, -OnPlane) ? 2 : 1;
}

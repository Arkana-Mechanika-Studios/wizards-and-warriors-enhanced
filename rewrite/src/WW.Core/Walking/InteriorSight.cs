using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Walking;

/// <summary>Line of sight through an interior's drawing hulls, and the cut of a line to an interior's map rectangle.</summary>
// new: the original's drawhull.c and the bound helpers of collide.c, as functions over the interior's data; the file's globals (bsp_p, s_cansee) are arguments and a result here
public static class InteriorSight
{
    private const double SplitThickness = 0.001;
    private const double BoundThickness = 0.0001;
    private const float BoundPadMin = -8f;
    private const float BoundPadMax = 8f;
    private const float EmptyBoundMin = 100000f;
    private const float EmptyBoundMax = -100000f;
    private const int PlaneCount = 4;

    // new: the box dh_setbounds_ fills, as a value
    private readonly record struct Bounds(Vec3 Mins, Vec3 Maxs);

    /// <summary>Whether no solid of the interior's models lies on the straight way between two world points.</summary>
    // orig: dh_cansee_ (drawhull.c); as the original behaves; tests: WorldMoveOracleTests
    public static bool CanSeeOpen(BspArea area, Vec3 from, Vec3 to)
    {
        var bspFrom = area.ToBsp(from);
        var bspTo = area.ToBsp(to);
        var bounds = SegmentBounds(bspFrom, bspTo);
        var models = area.Mover.Models;
        for (var i = 0; i < models.Length; i++)
        {
            if (ModelInBounds(models[i], bounds) && ModelBlocks(area.Mover, i, bspFrom, bspTo))
            {
                return false;
            }
        }
        return true;
    }

    // orig: dh_setbounds_ (drawhull.c); as the original behaves
    // C: starts from an empty box (+-100000), takes each end's axis with fcomp and a plain copy, then adds the pad (bound_pad: -8 to the small side, 8 to the large)
    private static Bounds SegmentBounds(Vec3 from, Vec3 to)
    {
        static (float Min, float Max) Axis(float a, float b)
        {
            var min = EmptyBoundMin;
            var max = EmptyBoundMax;
            if (X87.Below(a, min)) { min = a; }
            if (X87.Above(a, max)) { max = a; }
            if (X87.Below(b, min)) { min = b; }
            if (X87.Above(b, max)) { max = b; }
            return (min + BoundPadMin, max + BoundPadMax);
        }

        var (minX, maxX) = Axis(from.X, to.X);
        var (minY, maxY) = Axis(from.Y, to.Y);
        var (minZ, maxZ) = Axis(from.Z, to.Z);
        return new Bounds(new Vec3(minX, minY, minZ), new Vec3(maxX, maxY, maxZ));
    }

    // orig: dh_modelinbounds_ (drawhull.c); as the original behaves
    // C: the box is the model's mins and maxs plus its origin, each stored as a float; large side jae the bound's small side, small side jbe its large side
    private static bool ModelInBounds(PlacedModel model, Bounds bounds) =>
        Reaches(model.Mins.X + model.Origin.X, model.Maxs.X + model.Origin.X, bounds.Mins.X, bounds.Maxs.X)
        && Reaches(model.Mins.Y + model.Origin.Y, model.Maxs.Y + model.Origin.Y, bounds.Mins.Y, bounds.Maxs.Y)
        && Reaches(model.Mins.Z + model.Origin.Z, model.Maxs.Z + model.Origin.Z, bounds.Mins.Z, bounds.Maxs.Z);

    private static bool Reaches(float min, float max, float boundMin, float boundMax) => X87.AboveOrEqual(max, boundMin) && X87.BelowOrEqual(min, boundMax);

    // orig: dh_collide_ (drawhull.c); as the original behaves: the two ends in model space as ep_HitBSPModel_ makes them, then the walk of the visible tree
    private static bool ModelBlocks(BspMover mover, int model, Vec3 from, Vec3 to)
    {
        var placed = mover.Models[model];
        return HitsSolid(mover.Hull, (short)mover.Hull.HeadNodes[model][0], BspMover.ToModelSpace(placed, from), BspMover.ToModelSpace(placed, to));
    }

    // orig: dh_find_collision_r_ (drawhull.c); as the original behaves
    // C: s_cansee stops the walk at the first solid leaf; only the answer matters, so the order of the two halves does not
    private static bool HitsSolid(CollisionHull hull, short node, Vec3 start, Vec3 end)
    {
        if (node < 0)
        {
            return hull.LeafContents[~node] == CollisionHull.Solid;
        }
        var clip = hull.DrawNodes[node];
        switch (HullQueries.SplitForSight(start, end, hull.Planes[clip.Plane], out var cut, SplitThickness))
        {
            case SegmentSplit.InFront:
                return HitsSolid(hull, clip.Front, start, end);
            case SegmentSplit.Behind:
                return HitsSolid(hull, clip.Back, start, end);
            case SegmentSplit.CrossesFromFront:
                return HitsSolid(hull, clip.Front, start, cut) || HitsSolid(hull, clip.Back, cut, end);
            default:
                return HitsSolid(hull, clip.Back, start, cut) || HitsSolid(hull, clip.Front, cut, end);
        }
    }

    /// <summary>The far end of a line, cut to where it leaves an interior's map rectangle when the near end is inside it and the far end outside.</summary>
    // orig: ClipBSPBound_ (collide.c); as the original behaves; tests: WorldMoveOracleTests
    // C: four upright planes facing out, each distance the tile bound shifted by 10, fild then fstp (exact); the second side test runs only when the first said inside
    public static Vec3 ClipToBounds(TileRect tiles, Vec3 inside, Vec3 outside)
    {
        var planes = new[]
        {
            new HullPlane(new Vec3(-1f, 0f, 0f), -tiles.West << TerrainTiles.TileShift),
            new HullPlane(new Vec3(0f, 0f, -1f), -tiles.North << TerrainTiles.TileShift),
            new HullPlane(new Vec3(1f, 0f, 0f), tiles.East << TerrainTiles.TileShift),
            new HullPlane(new Vec3(0f, 0f, 1f), tiles.South << TerrainTiles.TileShift),
        };
        if (BoundSide(inside, planes) != 0 || BoundSide(outside, planes) != 1)
        {
            return outside;
        }
        var end = Cut(inside, outside, planes, out var changed);
        return changed ? end : outside;
    }

    // orig: BSPBoundGetSide_ (collide.c); as the original behaves
    // C: for each plane the unrounded side against +0.0001 (ja gives 1), the side stored as a double against -0.0001 (ja gives 2); 0 when no plane says otherwise
    private static int BoundSide(Vec3 point, HullPlane[] planes)
    {
        for (var i = 0; i < PlaneCount; i++)
        {
            var side = VectorMath.PlaneSide(point, planes[i]);
            if (X87.Above(side, BoundThickness))
            {
                return 1;
            }
            if (X87.Above(side, -BoundThickness))
            {
                return 2;
            }
        }
        return 0;
    }

    // orig: BSPBoundGetMidPoint_ (collide.c)
    // as the original behaves; each plane through ep_SplitSegment_ (Split), its cut becoming the far end for the next plane
    private static Vec3 Cut(Vec3 inside, Vec3 outside, HullPlane[] planes, out bool changed)
    {
        var end = outside;
        changed = false;
        for (var i = 0; i < PlaneCount; i++)
        {
            var split = HullQueries.Split(inside, end, planes[i], out var cut, BoundThickness);
            if (split is SegmentSplit.CrossesFromFront or SegmentSplit.CrossesFromBehind)
            {
                end = cut;
                changed = true;
            }
        }
        return end;
    }
}

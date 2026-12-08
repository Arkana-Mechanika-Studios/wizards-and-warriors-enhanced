using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Walking;

/// <summary>
/// The step when something is in the way: which objects and wall blocks stand between a creature and its goal, and the free heading around them.
/// The obstacle list, the groups and the heading map last for one search: their links are <see cref="WorldObject.PathNext"/> and its neighbours.
/// </summary>
// new: holds the obstacle half of pathai.c; PathOHEAD, g_wallblocks, cbm and cdm are fields here; tests: WorldMoveOracleTests
public sealed class PathAvoidance(ObjectWorld world, Func<TerrainTiles?> map, IWalkSeams seams)
{
    private const float ObstacleRange = 4096f;
    private const double Margin = 2.0;
    private const float WallRadius = 1750.0774f;
    private const double WallGap = -1750.077343744;
    private const double WallTangentRadius = 1748.077343744;
    private const int Sectors = 64;
    private const int SectorMask = Sectors - 1;
    private const double TwoPi = 6.283185307179586;
    private const double InverseTwoPi = 0.15915494309189535;
    private const double SectorFraction = 0.015625;
    private const float NoObstacle = 1.0e10f;
    private const int HalfTile = 512;
    private const float PerTile = 1f / TerrainTiles.TileSize;
    private const int WallBlockReach = 2;
    private const int WallBlockSpan = 5;
    private const int MaxWallBlocks = 24;

    private WorldObject? _obstacles;
    private readonly Vec3[] _wallBlocks = new Vec3[MaxWallBlocks];
    private int _wallBlockCount;
    private readonly bool[] _blocked = new bool[Sectors];
    private readonly float[] _blockDistance = new float[Sectors];

    /// <summary>The wall block <see cref="FindNearest(WorldObject, Vec3, out WorldObject?)"/> last found in the way, or -1 (<c>g_wallblocker</c>).</summary>
    // orig: _g_wallblocker (pathai.c)
    public int WallBlocker { get; set; } = -1;

    /// <summary>The objects that could get in the way towards a goal: the objects of the 3 x 3 cells round the creature, chained newest cell scan first, each pushed on the front.</summary>
    // orig: CreatePathOList_ (pathai.c); as the original behaves and the float constants of the original; tests: WorldMoveOracleTests
    // C: an object already inside the goal's radius is left out, as is one that overlaps the creature; both are measured at float precision
    public void CollectObstacles(WorldObject mover, Vec3 goal)
    {
        var moverCreature = mover.Creature!;
        var moverFlagged = (moverCreature.AiFlags & CreatureFlags.Untargetable) != 0;
        _obstacles = null;
        var from = mover.CollisionBase;
        var t = goal.Y - Margin;
        var low = X87.Chop(-Margin + from.Y - mover.ModelLift);
        var high = X87.Chop(from.Y + (double)mover.ModelLift + Margin);
        if (low > t)
        {
            low = X87.Chop(t);
        }
        t = goal.Y + Margin;
        if (high < t)
        {
            high = X87.Chop(t);
        }
        var (cx, cz) = ObjectGrid.CellOf(from);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            if ((uint)z >= ObjectGrid.Size)
            {
                continue;
            }
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if ((uint)x >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var k = world.Grid.Head(x, z); k is not null; k = k.GridNext)
                {
                    if (k != mover && !NotAnObstacle(k) && !SkipCreature(k, moverFlagged) && Near(mover, k) && InBand(k, low, high) && !ContainsGoal(k, goal))
                    {
                        k.PathNext = _obstacles;
                        _obstacles = k;
                    }
                }
            }
        }
    }

    private bool SkipCreature(WorldObject k, bool moverFlagged)
    {
        if (k.ModelRadius < 1.0f)
        {
            return true;
        }
        if (!new ObjectRef(k.ObjectTag).IsCreature)
        {
            return false;
        }
        var c = world.CreatureObjects[new ObjectRef(k.ObjectTag).Index].Creature!;
        return c.InUse == 0 || c.DeathState >= 3 || (!moverFlagged && (c.AiFlags & CreatureFlags.Untargetable) != 0) || (c.AiFlags & CreatureFlags.GhostLike) != 0 || c.Riding != -1;
    }

    private static bool NotAnObstacle(WorldObject k) => new ObjectRef(k.ObjectTag).IsItem;

    private static bool Near(WorldObject mover, WorldObject k)
    {
        var gap = (float)(PartyOrders.Distance(mover.CollisionBase, k.CollisionBase) - (double)k.ModelRadius);
        return !(gap >= ObstacleRange) && !(gap < 0.0);
    }

    private static bool InBand(WorldObject k, int low, int high) =>
        !((double)high < k.CollisionBase.Y - (double)k.ModelLift + -Margin) && !((double)low > k.CollisionBase.Y + (double)k.ModelLift + Margin);

    private static bool ContainsGoal(WorldObject k, Vec3 goal) =>
        PartyOrders.Distance(k.CollisionBase, goal with { Y = k.CollisionBase.Y }) <= (double)k.ModelRadius;

    /// <summary>The wall tiles of the 5 x 5 around the creature on the open spokes, the creature's own tile left out, each a block at the tile's middle.</summary>
    // orig: CreatePathWallList_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    public void CollectWallBlocks(WorldObject mover, int spoke)
    {
        _wallBlockCount = 0;
        if (spoke is not (0 or 3 or 11) || map() is not { } tiles)
        {
            return;
        }
        var pos = mover.CollisionBase;
        var tx = X87.Chop((double)pos.X * PerTile);
        var tz = X87.Chop((double)PerTile * pos.Z);
        var own = TileAt(tiles, tx, tz);
        for (var z = tz - WallBlockReach; z < tz + WallBlockSpan - WallBlockReach; z++)
        {
            for (var x = tx - WallBlockReach; x < tx + WallBlockSpan - WallBlockReach; x++)
            {
                var tile = TileAt(tiles, x, z);
                if (tile != own && tile >= 0 && tiles.WallFlags[tile] != 0)
                {
                    _wallBlocks[_wallBlockCount++] = new Vec3((x << TerrainTiles.TileShift) + HalfTile, pos.Y, (z << TerrainTiles.TileShift) + HalfTile);
                }
            }
        }
    }

    // orig: Terrain_XYToTile_ (terrain.c)
    // an index, or -1 for a tile off the map (the original reads next to the map there; the walls of those are never set)
    private static int TileAt(TerrainTiles tiles, int x, int z) => x < 0 || z < 0 || x >= tiles.Width || z >= tiles.Height ? -1 : x + z * tiles.Width;

    /// <summary>The first thing that would stop the creature on the way to a goal: *hit the nearest object in the list, the result the number of the nearest wall block or -1.</summary>
    // orig: FindNearestObstruction_ (pathai.c); as the original behaves's float order; tests: WorldMoveOracleTests
    // C: a wall's gap adds a slightly different constant than its radius in the ray test; the wall search starts from the same "best", so a wall can come with a nearer object
    public int FindNearest(WorldObject mover, Vec3 goal, out WorldObject? hit)
    {
        var best = NoObstacle;
        hit = null;
        var moverRadius = (double)mover.ModelRadius + Margin;
        for (var o = _obstacles; o is not null; o = o.PathNext)
        {
            var other = (double)o.ModelRadius + Margin;
            if (StandsInTheWay(mover.CollisionBase, (float)moverRadius, goal, o.CollisionBase, (float)other, out var dist))
            {
                var gap = dist - moverRadius - other;
                var stored = (float)gap;
                if (gap < best)
                {
                    hit = o;
                    best = stored;
                }
            }
        }
        var wall = -1;
        for (var w = 0; w < _wallBlockCount; w++)
        {
            if (StandsInTheWay(mover.CollisionBase, (float)moverRadius, goal, _wallBlocks[w], WallRadius, out var dist))
            {
                var gap = dist - moverRadius + WallGap;
                var stored = (float)gap;
                if (gap < best)
                {
                    wall = w;
                    best = stored;
                }
            }
        }
        return wall;
    }

    /// <summary>Whether a disc of radius r2 at <paramref name="obstacle"/> stands in the way of a disc of radius r1 walking from <paramref name="from"/> to <paramref name="goal"/>.</summary>
    // orig: RayPathObs_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the length tests are on the float's bits (either sign of zero); the sums r1 + r2 stay in the register
    public static bool StandsInTheWay(Vec3 from, float r1, Vec3 goal, Vec3 obstacle, float r2, out float dist)
    {
        dist = 0f;
        var toGoal = VectorMath.Delta(from, goal);
        if (IsZeroBits(Length(toGoal)))
        {
            return false;
        }
        var toObstacle = VectorMath.Delta(from, obstacle);
        dist = Length(toObstacle);
        if (IsZeroBits(dist))
        {
            return false;
        }
        var ahead = VectorMath.Dot(toGoal, toObstacle);
        if (!(ahead > 0.0))
        {
            return false;
        }
        var goalToObstacle = VectorMath.Delta(goal, obstacle);
        var beyond = Length(goalToObstacle);
        if (IsZeroBits(beyond))
        {
            return false;
        }
        var sum = (double)r1 + r2;
        if (VectorMath.Dot(toGoal, goalToObstacle) >= 0.0 && sum <= beyond)
        {
            return false;
        }
        var direction = NormalizedCopy(toGoal);
        var cross = VectorMath.Cross(direction, toObstacle);
        return sum > X87.Sqrt(VectorMath.Dot(cross, cross));
    }

    private static float Length(Vec3 d) => (float)X87.Sqrt(VectorMath.Dot(d, d));

    private static bool IsZeroBits(float f) => f == 0f;

    // orig: PathNormalizeCopy_ (pathai.c); checked against the original
    private static Vec3 NormalizedCopy(Vec3 v)
    {
        var inverse = 1.0 / X87.Sqrt(VectorMath.Dot(v, v));
        return new Vec3((float)(v.X * inverse), (float)(v.Y * inverse), (float)(v.Z * inverse));
    }

    /// <summary>
    /// The way round: the creature in a group of its own, obstacles that touch merged, and the free heading found. <c>path.Way</c> is the step; false when it is boxed in (way is then the goal).
    /// </summary>
    // orig: PathAICalculate_ (pathai.c), ResetGroups_ (pathai.c), MergeGroups_ (pathai.c), LinkParents_ (pathai.c)
    // tests: WorldMoveOracleTests
    public bool Calculate(WorldObject mover, Creature path, WorldObject? blocker, int area)
    {
        if (blocker is not null || WallBlocker != -1)
        {
            mover.PathRing = mover;
            mover.PathGroup = mover;
            ResetGroups();
            MergeGroups(mover);
            LinkParents(mover);
            if (FindPathAround(mover, path, blocker, area))
            {
                return true;
            }
            path.Way = path.PathGoal;
            return false;
        }
        path.Way = path.PathGoal;
        return true;
    }

    private void ResetGroups()
    {
        for (var o = _obstacles; o is not null; o = o.PathNext)
        {
            o.PathRing = o;
            o.PathGroup = o;
        }
    }

    // orig: MergeGroups_ (pathai.c); from the original; tests: WorldMoveOracleTests
    private void MergeGroups(WorldObject mover)
    {
        for (var i = _obstacles; i is not null; i = i.PathNext)
        {
            for (var j = i.PathNext; j is not null; j = j.PathNext)
            {
                if (j.PathGroup == i.PathGroup)
                {
                    continue;
                }
                var gap = PartyOrders.Distance(i.CollisionBase, j.CollisionBase) - ((double)i.ModelRadius + Margin) - ((double)j.ModelRadius + Margin);
                if (2.0 * ((double)mover.ModelRadius + Margin) > gap)
                {
                    var t = j.PathRing!;
                    j.PathRing = i.PathRing;
                    i.PathRing = t;
                    for (; t != i; t = t.PathRing!)
                    {
                        t.PathGroup = i.PathGroup;
                    }
                }
            }
        }
    }

    // orig: LinkParents_ (pathai.c)
    private void LinkParents(WorldObject mover)
    {
        mover.PathGroup = null;
        for (var o = _obstacles; o is not null; o = o.PathNext)
        {
            if (o == o.PathGroup)
            {
                o.PathGroup = mover.PathGroup;
                mover.PathGroup = o;
            }
        }
    }

    private void Mark(float low, float high, float distance)
    {
        var first = Sector((double)low * 64f * InverseTwoPi);
        var last = Sector(InverseTwoPi * ((double)high * 64f));
        _blocked[first] = true;
        _blockDistance[first] = distance;
        while (first != last)
        {
            first = (first + 1) & SectorMask;
            _blocked[first] = true;
            _blockDistance[first] = distance;
        }
    }

    private static int Sector(double raw) => unchecked((int)(uint)(long)X87.Truncate(raw)) & SectorMask;

    /// <summary>The headings on either side of an obstacle.</summary>
    // orig: CalculatePassingTangents_ (pathai.c), CalculateWallPassingTangents_ (pathai.c); from the original; tests: WorldMoveOracleTests
    // C: the angle and the two tangents are floats; each adjustment is added in the register and stored
    public static (float Low, float High, float Distance) Tangents(Vec3 from, double radii, Vec3 to)
    {
        var d = VectorMath.Delta(from, to);
        var length = (float)X87.Sqrt(VectorMath.Dot(d, d));
        var angle = (float)X87.Atan2(d.Z, d.X);
        while (angle < 0.0)
        {
            angle = (float)(angle + TwoPi);
        }
        var ratio = (float)(radii / length);
        if (ratio >= 1.0f)
        {
            ratio = 1.0f;
        }
        var turn = (float)X87.Asin(ratio);
        var low = (float)((double)angle - turn);
        var high = (float)((double)angle + turn);
        while (low > high)
        {
            high = (float)(high + TwoPi);
        }
        while (low < 0.0 || high < 0.0)
        {
            low = (float)(low + TwoPi);
            high = (float)(high + TwoPi);
        }
        return (low, high, length);
    }

    private static double RadiiBetween(WorldObject a, WorldObject b) => (double)a.ModelRadius + Margin + b.ModelRadius + Margin;

    private void BuildSectorMap(WorldObject mover, WorldObject? group)
    {
        Array.Clear(_blocked);
        Array.Clear(_blockDistance);
        if (group is not null)
        {
            var p = group;
            do
            {
                var (low, high, dist) = Tangents(mover.CollisionBase, RadiiBetween(mover, p), p.CollisionBase);
                Mark(low, high, dist);
                p = p.PathRing!;
            }
            while (p != group);
        }
        for (var i = 0; i < _wallBlockCount; i++)
        {
            var (low, high, dist) = Tangents(mover.CollisionBase, (double)mover.ModelRadius + Margin + WallTangentRadius + Margin, _wallBlocks[i]);
            Mark(low, high, dist);
        }
    }

    /// <summary>The free headings on either side of a heading: the better first; false when all 64 sectors are blocked.</summary>
    // orig: cbmEscapeAngle_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the cost of each side is stored as a float and compared; ties go the first way
    public bool Escape(float heading, out float first, out float firstDistance, out float second, out float secondDistance)
    {
        var index = Sector((double)heading * 64f * InverseTwoPi);
        var up = index;
        var stepsUp = 0;
        while (stepsUp < Sectors && _blocked[up])
        {
            up = (up + 1) & SectorMask;
            stepsUp++;
        }
        first = firstDistance = second = secondDistance = 0f;
        if (stepsUp == Sectors)
        {
            return false;
        }
        var down = index;
        var stepsDown = 0;
        while (stepsDown < Sectors && _blocked[down])
        {
            down = (down - 1) & SectorMask;
            stepsDown++;
        }
        var blockerDown = _blockDistance[(down + 1) & SectorMask];
        var blockerUp = _blockDistance[(up - 1) & SectorMask];
        var costDown = (float)(stepsDown * ((double)blockerDown * stepsDown));
        var costUp = (float)((double)blockerUp * stepsUp * stepsUp);
        if ((double)costDown >= costUp)
        {
            index = up;
            firstDistance = blockerUp;
            secondDistance = blockerDown;
        }
        else
        {
            index = down;
            firstDistance = blockerDown;
            down = up;
            secondDistance = blockerUp;
        }
        second = (float)(SectorFraction * (TwoPi * (uint)down));
        first = (float)((double)(uint)index * TwoPi * SectorFraction);
        return true;
    }

    /// <summary>A step round the obstacle group: the first free heading; inside an interior it must be visible, or the half way, the other heading, the halves, or the goal itself.</summary>
    // orig: FindPathCBM_ (pathai.c), cbmCreate_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the step uses the double cosine and the sum is stored as a float
    private bool FindPathAround(WorldObject mover, Creature path, WorldObject? group, int area)
    {
        BuildSectorMap(mover, group);
        var from = mover.CollisionBase;
        var d = VectorMath.Delta(from, path.PathGoal);
        var goalDistance = (float)X87.Sqrt(VectorMath.Dot(d, d));
        var heading = (float)X87.Atan2(d.Z, d.X);
        if (!Escape(heading, out var a1, out var r1, out var a2, out var r2))
        {
            path.Way = path.PathGoal;
            path.WayWidth = goalDistance;
            return false;
        }
        Set(path, from, a1, r1);
        if (area < 0)
        {
            return true;
        }
        if (Visible(area, from, path.Way))
        {
            return true;
        }
        if (group is not null && new ObjectRef(group.ObjectTag).IsCreature && world.CreatureObjects[new ObjectRef(group.ObjectTag).Index].Creature!.Action == 1)
        {
            Set(path, from, a1, (float)(r1 * 0.5));
            path.WayWidth = (float)(0.5 * r1);
            if (!Visible(area, from, path.Way))
            {
                path.Way = path.PathGoal;
                path.WayWidth = goalDistance;
            }
            return true;
        }
        Set(path, from, a2, r2);
        if (Visible(area, from, path.Way))
        {
            return true;
        }
        Set(path, from, a1, (float)(r1 * 0.5));
        path.WayWidth = (float)(0.5 * r1);
        if (Visible(area, from, path.Way))
        {
            return true;
        }
        Set(path, from, a2, (float)(r2 * 0.5));
        path.WayWidth = (float)(0.5 * r2);
        if (!Visible(area, from, path.Way))
        {
            path.Way = path.PathGoal;
            path.WayWidth = goalDistance;
        }
        return true;
    }

    private static void Set(Creature path, Vec3 from, float angle, float radius)
    {
        path.Way = new Vec3((float)(X87.Cos(angle) * radius + from.X), path.PathGoal.Y, (float)(X87.Sin(angle) * radius + from.Z));
        path.WayWidth = radius;
    }

    private bool Visible(int area, Vec3 from, Vec3 to) => seams.CanSeeThrough(area, from, seams.ClipToBounds(area, from, to));
}

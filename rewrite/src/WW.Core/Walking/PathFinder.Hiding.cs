namespace WW.Core.Walking;

// new: the path finder's search for a hiding place, beside its other searches (PathFinder.cs)
public partial class PathFinder
{
    /// <summary>
    /// From a place inside an interior (<paramref name="area"/>), a nav point near it out of every member's sight (<paramref name="hidden"/>): its place, or null
    /// when the interior has no points, the place lies on none or the search finds none.
    /// </summary>
    // orig: FindNavOOSight_ (pathai.c); as the original behaves: gPathExclBits cleared, the BSP's nav array made current, the place's nav point
    // (FindCurrentNavPt_), then TraceNavOOSight_ with a width of 512 (0x44000000)
    public Vec3? OutOfSight(int area, Vec3 from, Func<Vec3, bool> hidden)
    {
        _exclusion = 0;
        if (!nav.Areas.TryGetValue(area, out var table))
        {
            return null;
        }
        _table = table;
        var start = seams.NavPointAt(area, from);
        var found = start == 0 ? 0 : TraceOutOfSight(start, HidingWidth, hidden);
        return found == 0 ? null : _table.Nodes[found].Position;
    }

    private const float HidingWidth = 512f;

    // a search by the way walked (no estimate) from the start over the points that are not closed, left out (0x20, 0x10) or water, and wide enough; the
    // first point taken that is hidden answers its first such neighbour that is hidden too; 0 none
    // orig: TraceNavOOSight_ (pathai.c); as the original behaves (the original agrees)
    // C: the queue's head is unlinked and its open bit cleared before the test for 0; the cost is stored as a float; an equal or NaN cost keeps the old
    private int TraceOutOfSight(int start, float width, Func<Vec3, bool> hidden)
    {
        var nodes = _table.Nodes;
        ClearSearch();
        nodes[start].Cost = 0f;
        nodes[start].Estimate = 0f;
        nodes[start].Parent = 0;
        nodes[0].Next = 0;
        Enqueue(start);
        while (true)
        {
            int cur = nodes[0].Next;
            nodes[0].Next = nodes[cur].Next;
            nodes[cur].Flags &= ~NavFlags.InOpen;
            if (cur == 0)
            {
                return 0;
            }
            if (hidden(nodes[cur].Position))
            {
                foreach (var nb in nodes[cur].Links.TakeWhile(l => l != 0))
                {
                    if (OpenAndWide(nb, width) && hidden(nodes[nb].Position))
                    {
                        return nb;
                    }
                }
            }
            foreach (var nb in nodes[cur].Links.TakeWhile(l => l != 0))
            {
                if (!OpenAndWide(nb, width))
                {
                    continue;
                }
                var g = (float)(Dist(cur, nb) + nodes[cur].Cost);
                if ((nodes[nb].Flags & (NavFlags.InOpen | NavFlags.Closed)) == 0 || nodes[nb].Cost > g)
                {
                    nodes[nb].Cost = g;
                    nodes[nb].Estimate = g;
                    nodes[nb].Parent = (ushort)cur;
                    nodes[nb].Flags &= ~NavFlags.Closed;
                    if ((nodes[nb].Flags & NavFlags.InOpen) == 0)
                    {
                        Enqueue(nb);
                    }
                }
            }
            nodes[cur].Flags |= NavFlags.Closed;
        }
    }

    // TraceNavOOSight_'s test of a neighbour: not closed, left out (0x20, 0x10) or water; a width of 0 (its bits less the sign) or at least the one asked
    // C: the zero test is of the bits less the sign (both zeros); fcomp, jb: a narrower width, or NaN, is passed by
    private bool OpenAndWide(int point, float width)
    {
        var n = _table.Nodes[point];
        const NavFlags Shut = NavFlags.Blocked | NavFlags.NoRoute | NavFlags.NoWander | NavFlags.Water;
        return (n.Flags & Shut) == 0 && (n.Radius == 0f || n.Radius >= width);
    }
}

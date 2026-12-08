namespace WW.Core.Physics;

/// <summary>A rectangle of whole terrain tiles, west and north edges inside, east and south edges outside (z grows to the south).</summary>
/// <param name="West">Smallest tile x inside.</param>
/// <param name="North">Smallest tile z inside.</param>
/// <param name="East">First tile x outside.</param>
/// <param name="South">First tile z outside.</param>
// orig: Terrain_BSPLoad_ (terrain.c); bspBounds as it writes them, four ints per BSP: x0 z0 x1 z1
public readonly record struct TileRect(int West, int North, int East, int South)
{
    /// <summary>Whether a tile lies inside: west and north inclusive, east and south exclusive.</summary>
    // orig: InBSPOnly_ (collisio.c); its four compares, as the original behaves (jl, jge)
    public bool Holds(int x, int z) => x >= West && x < East && z >= North && z < South;
}

/// <summary>
/// The outdoor map's tile BSP: axis-aligned cuts along the edges of the buildings placed on the map, whose leaves say which building's rectangle they lie in.
/// Built once when a level is locked, from the buildings' tile rectangles and the map's size; static after that. All integer.
/// </summary>
/// <param name="Nodes">The cuts, the root first (<c>g_ternodes</c>, <c>g_numternodes</c> of them).</param>
/// <param name="Leaves">The leaves (<c>g_terleafs</c>, <c>g_numterleafs</c> of them). With cuts, leaf 0 is never written nor reached: children name leaves as minus their number.</param>
// orig: g_ternodes, g_terleafs, g_numternodes, g_numterleafs (terbsp.c)
public sealed record TileBsp(IReadOnlyList<TileBsp.Cut> Nodes, IReadOnlyList<TileBsp.Leaf> Leaves)
{
    /// <summary>One cut: tiles at or past <paramref name="At"/> along its axis go to <paramref name="Front"/>, the rest to <paramref name="Back"/>; a child below 0 is a leaf, minus its number.</summary>
    /// <param name="AcrossX">True when the cut is a line of constant x (the original's axis 1), false for constant z (axis 0).</param>
    /// <param name="At">The tile coordinate of the cut.</param>
    /// <param name="Front">Child for coordinates at or past the cut (+8).</param>
    /// <param name="Back">Child for coordinates before it (+12).</param>
    // orig: TerBSP_CurLeaf_ (terbsp.c), TerBSP_CreateTree_r_ (terbsp.c); a g_ternodes entry, 16 bytes: axis value front back
    public readonly record struct Cut(bool AcrossX, int At, int Front, int Back);

    /// <summary>One leaf: the tiles it covers and the building it lies in, or -1.</summary>
    /// <param name="Tiles">The leaf's rectangle.</param>
    /// <param name="Interior">The BSP number (in the level's BSP list) whose rectangle holds the leaf, or -1.</param>
    // orig: TerBSP_CreateTree_r_ (terbsp.c); a g_terleafs entry, 20 bytes: x0 z0 x1 z1 and the bsp at +0x10
    public readonly record struct Leaf(TileRect Tiles, int Interior);

    // a candidate cut: one edge of one building's rectangle
    // orig: TerBSP_Calculate_ (terbsp.c); an s_TerSplits entry, 24 bytes: axis value from to bsp side
    private readonly record struct Split(bool AcrossX, int At, int From, int To, int Interior, bool FarSide);

    private const int NoInterior = -1;
    private const int MaxSplits = 128;           // the region's list in TerBSP_CreateTree_r_'s frame: 0x214 bytes = 16 + 4 + 128 x 4

    /// <summary>The leaf holding a tile; 0 when the tree has no cuts.</summary>
    // orig: TerBSP_CurLeaf_ (terbsp.c); as the original behaves, the start node is 0 at every call (InBSPArea_)
    // C: the node array's count is reloaded and written back unchanged; the second "no cuts" test after each step can never fire
    public int LeafAt(int x, int z)
    {
        if (Nodes.Count == 0)
        {
            return 0;
        }
        var node = 0;
        while (node >= 0)
        {
            var cut = Nodes[node];
            node = (cut.AcrossX ? x : z) >= cut.At ? cut.Front : cut.Back;
        }
        return -node;
    }

    /// <summary>
    /// Builds the tree for a map of the given size from the rectangles of the buildings placed on it, by their BSP numbers. A rectangle wholly off the map is
    /// left out. With none left, one leaf covers the map and says -1.
    /// </summary>
    // orig: TerBSP_Calculate_ (terbsp.c); as the original behaves; tests: InteriorMapTests
    // C: a building is kept when x0 < width, x1 >= 0, z0 < height, z1 >= 0; each gives four splits in the order x0, x1, z0, z1
    public static TileBsp Build(int tilesWide, int tilesHigh, IReadOnlyList<TileRect> buildings)
    {
        var splits = new List<Split>();
        for (var i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];
            if (tilesWide > b.West && b.East >= 0 && b.North < tilesHigh && b.South >= 0)
            {
                splits.Add(new Split(true, b.West, b.North, b.South, i, false));
                splits.Add(new Split(true, b.East, b.North, b.South, i, true));
                splits.Add(new Split(false, b.North, b.West, b.East, i, false));
                splits.Add(new Split(false, b.South, b.West, b.East, i, true));
            }
        }
        var whole = new TileRect(0, 0, tilesWide, tilesHigh);
        if (splits.Count == 0)
        {
            return new TileBsp([], [new Leaf(whole, NoInterior)]);
        }
        if (splits.Count > MaxSplits)
        {
            throw new ArgumentException($"{splits.Count} splits: the original's region holds {MaxSplits}", nameof(buildings));
        }
        var builder = new Builder(splits);
        builder.Grow(whole, Enumerable.Range(0, splits.Count).ToList(), NoInterior, null);
        return new TileBsp(builder.Nodes.ToArray(), builder.Leaves.ToArray());
    }

    // the tree as it grows: nodes and leaves in the order the original numbers them
    // orig: TerBSP_CreateTree_r_ (terbsp.c); g_numternodes and g_numterleafs as they count up
    private sealed class Builder(List<Split> splits)
    {
        public readonly List<Cut> Nodes = [];
        public readonly List<Leaf> Leaves = [new Leaf(default, NoInterior)];  // leaf 0 is not written when there are cuts: g_numterleafs starts at 1

        // orig: TerBSP_CreateTree_r_ (terbsp.c); as the original behaves
        // C: the near side of a building's edge is its outside, so the edge's building goes to the half that holds the rectangle (front for x0 and z0, back for x1 and z1);
        // a region with splits but no clean cut leaves its parent's child unwritten (a D6Debug_ message), which no shipped layout reaches (InteriorMapTests)
        public void Grow(TileRect region, List<int> list, int interior, Action<int>? link)
        {
            if (list.Count == 0)
            {
                Leaves.Add(new Leaf(region, interior));
                link?.Invoke(-(Leaves.Count - 1));
                return;
            }
            if (FindCut(list) is not var (chosen, front, back))
            {
                throw new InvalidOperationException("TerBSP_CreateTree_r_: no cut divides the region (the original leaves the child unwritten)");
            }
            var s = splits[chosen];
            var frontRegion = s.AcrossX ? region with { West = s.At } : region with { North = s.At };
            var backRegion = s.AcrossX ? region with { East = s.At } : region with { South = s.At };
            var node = Nodes.Count;
            Nodes.Add(new Cut(s.AcrossX, s.At, 0, 0));
            link?.Invoke(node);
            Grow(frontRegion, front, s.FarSide ? NoInterior : s.Interior, child => Nodes[node] = Nodes[node] with { Front = child });
            Grow(backRegion, back, s.FarSide ? s.Interior : NoInterior, child => Nodes[node] = Nodes[node] with { Back = child });
        }

        // orig: TerBSP_FetchSplitter_ (terbsp.c); as the original behaves
        // C: the first split in list order that no other split straddles; a split on the same line is dropped, a parallel one goes by its line,
        // a crossing one by its span: from >= the cut is in front, to <= the cut behind, anything else straddles
        private (int Chosen, List<int> Front, List<int> Back)? FindCut(List<int> list)
        {
            foreach (var candidate in list)
            {
                var s = splits[candidate];
                List<int> front = [], back = [];
                var clean = true;
                foreach (var other in list)
                {
                    if (other == candidate)
                    {
                        continue;
                    }
                    var t = splits[other];
                    if (t.AcrossX == s.AcrossX)
                    {
                        if (t.At != s.At)
                        {
                            (t.At > s.At ? front : back).Add(other);
                        }
                    }
                    else if (t.From >= s.At)
                    {
                        front.Add(other);
                    }
                    else if (s.At >= t.To)
                    {
                        back.Add(other);
                    }
                    else
                    {
                        clean = false;
                        break;
                    }
                }
                if (clean)
                {
                    return (candidate, front, back);
                }
            }
            return null;
        }
    }
}

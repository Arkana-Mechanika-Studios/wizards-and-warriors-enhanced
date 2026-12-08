using WW.Core;

namespace WW.Content.Navigation;

/// <summary>One point of a level's navigation graph (what the AI walks between).</summary>
/// <param name="Position">Where it is, in the BSP model's own coordinates (the original moves it into world space at load time).</param>
/// <param name="Unknown">The float at +12: 0 for all but 6 points of the shipped files (784.0 there). UNCERTAIN, the SDK guesses a radius.</param>
/// <param name="Links">The six points it leads to, as indices into <see cref="NavGraph.Points"/>; -1 = no link. (The file stores them this way; the original adds 1 after loading so that 0 means none.)</param>
/// <param name="Flags">Bit set (values seen: 0, 1, 2, 8, 32, 33, 34, 48 ...); what the bits mean is only partly known (water, alternative kind, ignored for sight).</param>
/// <param name="Id">The navigation id that object lists and the D6LINK table use (unique within a file, below 20000).</param>
// orig: ReadNavFile_ (nav_sys.c), GenerateNavLookups_ (nav_sys.c)
// the id sits at +0x1E, the flags at +0x1C
public sealed record NavPoint(Vec3 Position, float Unknown, IReadOnlyList<short> Links, ushort Flags, ushort Id)
{
    /// <summary>Number of link slots per point.</summary>
    public const int LinkCount = 6;
}

/// <summary>A level's navigation graph (<c>.nvs</c>).</summary>
/// <param name="EditorCounter">The file's second word (1..1375): written by the level editor, not read by the game. Kept for writing the file back.</param>
/// <param name="Points">The points in file order; a link or a leaf entry is an index into this list.</param>
// orig: ReadNavFile_ (nav_sys.c)
public sealed record NavGraph(int EditorCounter, IReadOnlyList<NavPoint> Points)
{
    /// <summary>The index of the point with the given navigation id, or -1. Like the original's lookup table, the last point wins a repeated id.</summary>
    // orig: GetNavPntIdx_ (nav_sys.c)
    public int IndexOfId(int id)
    {
        for (var i = Points.Count - 1; i >= 0; i--)
        {
            if (Points[i].Id == id)
            {
                return i;
            }
        }
        return -1;
    }
}

/// <summary>For each BSP leaf, the navigation point it belongs to (<c>.l2n</c>).</summary>
/// <param name="PointOfLeaf">One entry per leaf of the level's BSP: an index into <see cref="NavGraph.Points"/>, or -1 for none.</param>
// orig: ReadLeaf2NavFile_ (nav_sys.c)
public sealed record LeafNavTable(IReadOnlyList<short> PointOfLeaf);

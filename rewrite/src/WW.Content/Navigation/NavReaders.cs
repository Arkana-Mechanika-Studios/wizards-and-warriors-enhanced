using WW.Core;

namespace WW.Content.Navigation;

/// <summary>Readers of the navigation files of a level.</summary>
// orig: ReadNavFile_ (nav_sys.c), ReadLeaf2NavFile_ (nav_sys.c), LoadNavSystem_ (nav_sys.c)
public static class NavReaders
{
    /// <summary>The first word of every .nvs file.</summary>
    public const int Signature = -666;

    private const int HeaderSize = 12;
    private const int PointSize = 32;

    /// <summary>
    /// Parses a .nvs file: signature, editor counter, point count, then 32-byte points. The original reads the first two words
    /// and ignores them; the reader checks the signature and the size, and every link for range.
    /// </summary>
    public static NavGraph ParseGraph(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "nav graph");
        if (file.Length < HeaderSize || r.ReadInt32() != Signature)
        {
            throw r.Fail($"not a navigation file (first word is not {Signature})");
        }
        var counter = r.ReadInt32();
        var count = r.ReadInt32();
        if (count < 0 || file.Length != HeaderSize + ((long)count * PointSize))
        {
            throw r.Fail($"size {file.Length} does not match {count} points of {PointSize} bytes");
        }
        var points = new NavPoint[count];
        for (var i = 0; i < count; i++)
        {
            var position = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var unknown = r.ReadSingle();
            var links = new short[NavPoint.LinkCount];
            for (var k = 0; k < links.Length; k++)
            {
                links[k] = r.ReadInt16();
                if (links[k] < -1 || links[k] >= count)
                {
                    throw r.Fail($"point {i}: link {links[k]} is outside -1..{count - 1}");
                }
            }
            points[i] = new NavPoint(position, unknown, links, r.ReadUInt16(), r.ReadUInt16());
        }
        return new NavGraph(counter, points);
    }

    /// <summary>
    /// Parses a .l2n file: one 16-bit entry per BSP leaf. The reader cannot know the leaf count; the caller checks it against the
    /// level, and the entries against the graph (see <see cref="Check"/>).
    /// </summary>
    public static LeafNavTable ParseLeafTable(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "leaf nav table");
        if (file.Length % 2 != 0)
        {
            throw r.Fail("odd length");
        }
        var entries = new short[file.Length / 2];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = r.ReadInt16();
        }
        return new LeafNavTable(entries);
    }

    /// <summary>Requires every leaf entry to be -1 or a point of the graph, and the leaf count to be <paramref name="leafCount"/>.</summary>
    public static void Check(NavGraph graph, LeafNavTable leaves, int leafCount)
    {
        if (leaves.PointOfLeaf.Count != leafCount)
        {
            throw new ContentFormatException($"leaf nav table: {leaves.PointOfLeaf.Count} entries for {leafCount} leaves");
        }
        if (leaves.PointOfLeaf.Any(p => p < -1 || p >= graph.Points.Count))
        {
            throw new ContentFormatException("leaf nav table: an entry is not a point of the graph");
        }
    }
}

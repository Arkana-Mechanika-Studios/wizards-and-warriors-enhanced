using WW.Content.Records;

namespace WW.Content.Triggers;

/// <summary>One join between navigation points of different places (D6LINKnn.DAT). A Bsp of -1 means the open terrain.</summary>
/// <param name="NavPointA">Navigation point id on side A.</param>
/// <param name="NavPointB">Navigation point id on side B.</param>
/// <param name="BspA">BSP slot of side A; -1 = terrain navigation.</param>
/// <param name="BspB">BSP slot of side B; -1 = terrain navigation.</param>
// orig: LinkNavPoints_ (pathai.c)
public readonly record struct NavLink(short NavPointA, short NavPointB, short BspA, short BspB);

/// <summary>Reader for D6LINKnn.DAT (record size 8; record 0 is the count plus four padding bytes; the file is just the 4-byte count when empty).</summary>
// orig: LinkNavPoints_ (pathai.c)
public static class NavLinkTable
{
    private const int RecordSize = 8;

    /// <summary>Parses one spoke's nav link file. The table's header keeps the padding bytes.</summary>
    public static RecordTable<NavLink> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6LINK.DAT", Decode);

    private static NavLink Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6LINK.DAT record {id}");
        return new NavLink(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
    }
}

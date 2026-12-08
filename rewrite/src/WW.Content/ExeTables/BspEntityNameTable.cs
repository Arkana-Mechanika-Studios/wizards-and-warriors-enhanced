using WW.Core.Composition;

namespace WW.Content.ExeTables;

/// <summary>The EXE's table of named BSP entities.</summary>
// orig: bspEntityName (bentname.c); GetBspEntityName_ walks its 29 rows
public static class BspEntityNameTable
{
    private const uint Table = 0x5F05DC;
    private const int Rows = 29, RowBytes = 0x30, NameAt = 8;

    /// <summary>The rows: a spoke, an entity's key and its name (the row's last 40 bytes up to the first 0).</summary>
    public static IReadOnlyList<BspEntityName> Read(ExeImage exe)
    {
        var bytes = exe.Bytes(Table, Rows * RowBytes);
        var rows = new List<BspEntityName>(Rows);
        for (var i = 0; i < Rows; i++)
        {
            var row = bytes.Slice(i * RowBytes, RowBytes);
            var name = row[NameAt..];
            var end = name.IndexOf((byte)0);
            rows.Add(new BspEntityName(BitConverter.ToInt32(row[..4]), BitConverter.ToInt32(row.Slice(4, 4)), System.Text.Encoding.ASCII.GetString(end < 0 ? name : name[..end])));
        }
        return rows;
    }
}

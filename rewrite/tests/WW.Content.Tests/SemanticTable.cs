namespace WW.Content.Tests;

/// <summary>
/// Reads a field table of <c>rewrite/semantics/&lt;record&gt;.csv</c> so that oracle tests find a field by its NAME
/// (the row's offset and size) instead of repeating numbers: the test then proves the table's name-to-place binding too.
/// </summary>
// new: replaces nothing in the original; test support for the semantic pass (study section 8.3)
internal sealed class SemanticTable
{
    private readonly Dictionary<string, (int Offset, int Size)> _fields = new();

    private SemanticTable(string record)
    {
        string? path = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && path is null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "rewrite", "semantics", record + ".csv");
            path = File.Exists(candidate) ? candidate : null;
        }
        Assert.NotNull(path);
        foreach (var line in File.ReadLines(path).Skip(1))
        {
            var cells = Split(line);
            _fields[cells[3]] = (int.Parse(cells[0]), int.Parse(cells[1]));
        }
    }

    /// <summary>The table of one record type (<c>monster</c>, <c>d6model</c> ...).</summary>
    public static SemanticTable Load(string record) => new(record);

    /// <summary>The bytes of field <paramref name="name"/> inside one record's bytes.</summary>
    public ReadOnlySpan<byte> Field(ReadOnlySpan<byte> record, string name)
    {
        Assert.True(_fields.TryGetValue(name, out var place), $"the semantic table has no field {name}");
        return record.Slice(place.Offset, place.Size);
    }

    /// <summary>A signed 16-bit field.</summary>
    public short Short(ReadOnlySpan<byte> record, string name) => BitConverter.ToInt16(Field(record, name));

    /// <summary>A signed 32-bit field.</summary>
    public int Int(ReadOnlySpan<byte> record, string name) => BitConverter.ToInt32(Field(record, name));

    /// <summary>A 32-bit float field.</summary>
    public float Float(ReadOnlySpan<byte> record, string name) => BitConverter.ToSingle(Field(record, name));

    /// <summary>Splits one CSV line (double quotes protect commas; doubled quotes are one quote).</summary>
    private static List<string> Split(string line)
    {
        var cells = new List<string>();
        var cell = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
            else if (c == '"') { quoted = !quoted; }
            else if (c == ',' && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
            else { cell.Append(c); }
        }
        cells.Add(cell.ToString());
        return cells;
    }
}

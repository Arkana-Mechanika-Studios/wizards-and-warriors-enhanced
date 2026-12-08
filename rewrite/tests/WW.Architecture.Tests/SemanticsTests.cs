using System.Text;
using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

/// <summary>
/// Gates for the semantic pass (study section 8.3, rewrite/semantics/README.md): every record's field table tiles the record
/// from offset 0 to its size without a gap or an overlap, names are proper and unique, ranges not understood are named
/// <c>unknown_&lt;offset&gt;</c> (never guessed), every named field has evidence, and the count of uncertain rows (low or unknown) may only go down.
/// </summary>
// new: replaces nothing in the original; the semantic-pass gate of the study, section 8.3
public sealed partial class SemanticsTests
{
    private static readonly string[] Header = ["offset", "size", "type", "name", "meaning", "unit", "readers_writers", "persisted", "confidence", "evidence"];
    private static readonly string[] Confidences = ["high", "medium", "low", "unknown"];
    private static readonly string[] Persistence = ["saved", "file", "runtime", "?"];

    [GeneratedRegex(@"^[a-z][a-z0-9_]*$")]
    private static partial Regex FieldName();

    [GeneratedRegex(@"^unknown_[0-9a-f]+$")]
    private static partial Regex UnknownName();

    private static string Dir => Path.Combine(RepoPaths.RewriteRoot, "semantics");

    /// <summary>Record name to size, from records.csv.</summary>
    private static Dictionary<string, int> RecordSizes() =>
        ReadCsv(Path.Combine(Dir, "records.csv")).Skip(1).ToDictionary(r => r[0], r => int.Parse(r[1]));

    /// <summary>Each record of records.csv has a field table and the three companion files.</summary>
    [Fact]
    public void EveryRecordHasItsFiles()
    {
        var missing = new List<string>();
        foreach (var record in RecordSizes().Keys)
        {
            foreach (var suffix in new[] { ".csv", ".flags.csv", ".functions.csv", ".notes.md" })
            {
                if (!File.Exists(Path.Combine(Dir, record + suffix)))
                {
                    missing.Add(record + suffix);
                }
            }
        }
        Assert.True(missing.Count == 0, "missing semantic files:\n" + string.Join("\n", missing));
    }

    /// <summary>The field tables tile their records, with proper names, columns and evidence.</summary>
    [Fact]
    public void FieldTablesTileTheirRecords()
    {
        var bad = new List<string>();
        foreach (var (record, size) in RecordSizes())
        {
            var rows = ReadCsv(Path.Combine(Dir, record + ".csv"));
            if (!rows[0].SequenceEqual(Header))
            {
                bad.Add($"{record}.csv: header is not {string.Join(",", Header)}");
                continue;
            }
            var expected = 0;
            var names = new HashSet<string>();
            foreach (var row in rows.Skip(1))
            {
                var where = $"{record}.csv offset {row[0]}";
                if (row.Length != Header.Length)
                {
                    bad.Add($"{where}: {row.Length} columns");
                    continue;
                }
                var offset = int.Parse(row[0]);
                var length = int.Parse(row[1]);
                var (name, confidence) = (row[3], row[8]);
                if (offset != expected)
                {
                    bad.Add($"{where}: expected offset {expected} (gap or overlap)");
                }
                expected = offset + length;
                if (length <= 0 || row[2].Length == 0 || row[4].Length == 0)
                {
                    bad.Add($"{where}: empty size, type or meaning");
                }
                if (!names.Add(name))
                {
                    bad.Add($"{where}: name {name} repeated");
                }
                if (!Confidences.Contains(confidence) || !Persistence.Contains(row[7]))
                {
                    bad.Add($"{where}: confidence '{confidence}' or persisted '{row[7]}' not allowed");
                }
                var isUnknown = confidence == "unknown";
                if (isUnknown != UnknownName().IsMatch(name) || (isUnknown && name != $"unknown_{offset:x}"))
                {
                    bad.Add($"{where}: '{name}' / '{confidence}': unknown ranges are named unknown_<hex offset> and are the only ones with confidence unknown");
                }
                if (!isUnknown && (!FieldName().IsMatch(name) || name.StartsWith("unk", StringComparison.Ordinal) || row[9].Length == 0))
                {
                    bad.Add($"{where}: '{name}' needs a proper lower_snake_case name (no unk_) and evidence");
                }
            }
            if (expected != size)
            {
                bad.Add($"{record}.csv: rows end at {expected}, record size is {size}");
            }
        }
        Assert.True(bad.Count == 0, "field table problems:\n" + string.Join("\n", bad));
    }

    /// <summary>The number of uncertain rows (low or unknown confidence) is exactly the recorded one: it may only go down, and the file then follows.</summary>
    [Fact]
    public void TheUncertainCountOnlyGoesDown()
    {
        var count = RecordSizes().Keys
            .SelectMany(r => ReadCsv(Path.Combine(Dir, r + ".csv")).Skip(1))
            .Count(row => row.Length == Header.Length && row[8] is "low" or "unknown");
        var recorded = int.Parse(File.ReadAllText(Path.Combine(Dir, "ratchet.txt")).Trim());
        Assert.True(count <= recorded, $"{count} uncertain rows, more than the {recorded} recorded in semantics/ratchet.txt");
        Assert.True(count == recorded, $"{count} uncertain rows, fewer than the {recorded} recorded: lower semantics/ratchet.txt to {count}");
    }

    /// <summary>The CSV reader copes with quoted fields (commas and doubled quotes inside).</summary>
    [Fact]
    public void TheCsvReaderHandlesQuotes()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "a,\"b,c\",\"d \"\"e\"\"\"\n1,2,3\n");
            var rows = ReadCsv(path);
            Assert.Equal(["a", "b,c", "d \"e\""], rows[0]);
            Assert.Equal(["1", "2", "3"], rows[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Minimal RFC 4180 reader: comma separated, double-quoted fields, CRLF or LF, blank lines skipped.</summary>
    private static List<string[]> ReadCsv(string path)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var text = File.ReadAllText(path);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
                fields.Add(field.ToString());
                field.Clear();
                if (fields.Count > 1 || fields[0].Length > 0)
                {
                    rows.Add([.. fields]);
                }
                fields.Clear();
            }
            else
            {
                field.Append(c);
            }
        }
        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add([.. fields]);
        }
        return rows;
    }
}

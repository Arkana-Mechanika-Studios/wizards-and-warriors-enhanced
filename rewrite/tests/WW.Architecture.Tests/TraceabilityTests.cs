using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

/// <summary>
/// Traceability gates: every type of the product code says where it comes from
/// (<c>// orig:</c>) or that it is new (<c>// new:</c>); every <c>orig:</c> cites names and addresses that exist in
/// symbols; original addresses appear nowhere else in the code. The public tree has no symbols/ and no addresses: there its citations are
/// checked for their form only (<see cref="RepoPaths.IsPublicTree"/>).
/// </summary>
// new: replaces nothing in the original; the missing lint of Darklands' SourceMapTests (which checked citations but never required one)
public sealed partial class TraceabilityTests
{
    [GeneratedRegex(@"^\s*(public|internal|private|protected)?[\w\s]*\b(class|struct|record|enum|interface)\s+\w+|^\s*(public|internal|private|protected)?[\w\s]*\bdelegate\s+[\w<>\[\],.?]+\s+\w+\s*[<(]")]
    private static partial Regex TypeDeclaration();

    [GeneratedRegex(@"^\s*//\s*orig:\s*(?<body>.*)$")]
    private static partial Regex OrigLine();

    [GeneratedRegex(@"^\s*//\s*new:\s*\S")]
    private static partial Regex NewLine();

    [GeneratedRegex(@"0x00[4-7][0-9A-Fa-f]{5}\b|\bD:0x[0-9A-Fa-f]+|\b[0-9A-Fa-f]{4}:[0-9A-Fa-f]{4}\b")]
    private static partial Regex OriginalAddress();

    [GeneratedRegex(@"(?<name>[A-Za-z_][A-Za-z0-9_]*)?\s*(?<addr>0x[0-9A-Fa-f]{8})?")]
    private static partial Regex Citation();

    /// <summary>Every type declaration has an <c>orig:</c> or <c>new:</c> line in the comment block directly above it.</summary>
    [Fact]
    public void EveryTypeCarriesATraceLine()
    {
        var missing = new List<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!TypeDeclaration().IsMatch(lines[i]) || lines[i].TrimStart().StartsWith("//") || lines[i].TrimStart().StartsWith('*'))
                {
                    continue;
                }
                var traced = false;
                for (var j = i - 1; j >= 0; j--)
                {
                    var above = lines[j].TrimStart();
                    if (above.StartsWith('['))
                    {
                        continue; // attributes sit between the comments and the type
                    }
                    if (!above.StartsWith("//"))
                    {
                        break;
                    }
                    traced |= OrigLine().IsMatch(lines[j]) || NewLine().IsMatch(lines[j]);
                }
                if (!traced)
                {
                    missing.Add($"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }
        Assert.True(missing.Count == 0, "types without an orig: or new: line:\n" + string.Join("\n", missing));
    }

    /// <summary>Each name and address cited after <c>orig:</c> exists in symbols (functions, data or code ranges), and a name and its address agree.</summary>
    [Fact]
    public void EveryCitedOriginalNameAndAddressExists()
    {
        if (RepoPaths.IsPublicTree)
        {
            EveryOrigLineNamesWithoutAddresses();
            return;
        }
        var symbols = new Symbols(Path.Combine(RepoPaths.CodeRoot, "symbols"));
        var bad = new List<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var m = OrigLine().Match(lines[i]);
                if (!m.Success)
                {
                    continue;
                }
                var where = $"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}";
                // the citations are the text before the first ';' (what follows is status and tests), comma separated
                var cited = m.Groups["body"].Value.Split(';')[0];
                foreach (var entry in SplitTopLevel(cited))
                {
                    var c = Citation().Match(entry.Trim());
                    var name = c.Groups["name"].Value;
                    var addr = c.Groups["addr"].Value;
                    if (name.Length == 0 && addr.Length == 0)
                    {
                        bad.Add($"{where}: nothing citable in '{entry.Trim()}'");
                    }
                    else if (name.Length > 0 && !symbols.HasName(name))
                    {
                        bad.Add($"{where}: unknown original name '{name}'");
                    }
                    else if (addr.Length > 0 && !symbols.HasAddress(addr, name))
                    {
                        bad.Add($"{where}: address {addr} does not belong to '{name}' or is unknown");
                    }
                }
            }
        }
        Assert.True(bad.Count == 0, "bad citations:\n" + string.Join("\n", bad));
    }

    /// <summary>
    /// The public tree's citation check (no symbols/ there): each entry cited after <c>orig:</c> (before the first ';', comma separated) starts with a
    /// name, and no <c>orig:</c> line carries an address of the original. The private gate checks the names against symbols/; the export checks the
    /// first name of every line against it before it writes the public tree.
    /// </summary>
    private static void EveryOrigLineNamesWithoutAddresses()
    {
        var bad = new List<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var m = OrigLine().Match(lines[i]);
                if (!m.Success)
                {
                    continue;
                }
                var where = $"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}";
                if (OriginalAddress().Match(lines[i]) is { Success: true } address)
                {
                    bad.Add($"{where}: an address of the original ({address.Value})");
                }
                foreach (var entry in SplitTopLevel(m.Groups["body"].Value.Split(';')[0]))
                {
                    if (!CitedName().IsMatch(entry.Trim()))
                    {
                        bad.Add($"{where}: no name cited in '{entry.Trim()}'");
                    }
                }
            }
        }
        Assert.True(bad.Count == 0, "bad citations:\n" + string.Join("\n", bad));
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*")]
    private static partial Regex CitedName();

    /// <summary>Original addresses (and DOS segment:offset pairs) appear only on <c>// orig:</c> lines, never in code or other comments.</summary>
    [Fact]
    public void OriginalAddressesAppearOnlyOnOrigLines()
    {
        var bad = new List<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (OriginalAddress().IsMatch(lines[i]) && !OrigLine().IsMatch(lines[i]))
                {
                    bad.Add($"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }
        Assert.True(bad.Count == 0, "original addresses outside orig: lines:\n" + string.Join("\n", bad));
    }

    /// <summary>The citation regexes themselves work (guards the gates against silently matching nothing).</summary>
    [Fact]
    public void TheGatesRecogniseTheirOwnFormat()
    {
        Assert.Matches(OrigLine(), "    // orig: DamageMonster_ 0x00412C3C (combat.c) draft; tests: X");
        Assert.Matches(OriginalAddress(), "var x = 0x00412C3C;");
        Assert.DoesNotMatch(OriginalAddress(), "var x = 0x1234;");
        Assert.Matches(CitedName(), "DamageMonster_ (combat.c)");
        Assert.DoesNotMatch(CitedName(), "(combat.c)");
        Assert.Matches(TypeDeclaration(), "public sealed class Foo");
        Assert.Matches(TypeDeclaration(), "public readonly record struct Foo(");
        Assert.Matches(TypeDeclaration(), "public delegate void Callback(int x);"); // found by a planted-violation run: delegates were missed
        Assert.DoesNotMatch(TypeDeclaration(), "var f = delegate (int x) { return x; };");
    }

    /// <summary>Splits on commas outside parentheses.</summary>
    private static IEnumerable<string> SplitTopLevel(string text)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
            if (text[i] == ',' && depth == 0)
            {
                yield return text[start..i];
                start = i + 1;
            }
        }
        yield return text[start..];
    }

    /// <summary>The original's names and addresses, read from symbols (tab separated, first column the key).</summary>
    private sealed class Symbols
    {
        private readonly Dictionary<string, string> _functionAddress = new(StringComparer.Ordinal); // name -> va (lower case)
        private readonly HashSet<string> _dataNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _addresses = new(StringComparer.Ordinal);

        public Symbols(string dir)
        {
            foreach (var row in Rows(Path.Combine(dir, "functions.tsv")))
            {
                _functionAddress[row[1]] = row[0].ToLowerInvariant();
                _addresses.Add(row[0].ToLowerInvariant());
            }
            foreach (var row in Rows(Path.Combine(dir, "symbols.tsv")))
            {
                _dataNames.Add(row[0].TrimStart('_'));
            }
            foreach (var row in Rows(Path.Combine(dir, "code_data.tsv")))
            {
                _addresses.Add(row[0].ToLowerInvariant());
            }
        }

        public bool HasName(string name) => _functionAddress.ContainsKey(name) || _dataNames.Contains(name.TrimStart('_'));

        public bool HasAddress(string addr, string name)
        {
            addr = addr.ToLowerInvariant();
            if (name.Length > 0 && _functionAddress.TryGetValue(name, out var va))
            {
                return va == addr;
            }
            return name.Length > 0 || _addresses.Contains(addr);
        }

        private static IEnumerable<string[]> Rows(string path) =>
            File.ReadLines(path).Skip(1).Select(l => l.Split('\t')).Where(r => r.Length >= 2);
    }
}

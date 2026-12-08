using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

/// <summary>
/// The citation gate that checks more than existence: every <c>Name 0xADDRESS</c> on an <c>// orig:</c> line, wherever on the line, must give the START of that function
/// in symbols/functions.tsv. <see cref="EveryCitedOriginalNameAndAddressExists"/> reads only the part before the first ';' and accepts any address of the named
/// function's module; scripts round 2 cited 22 addresses wrong from memory (strategy review 4.8), and a wrong address of another function would pass it.
/// </summary>
// new: replaces nothing in the original; the gate the review asked for
public sealed partial class TraceabilityTests
{
    /// <summary>A function name followed by an address, with an optional '(' between them: "DiceRoll_ 0x00410B04", "NetMsg_X_ (0x00432094)".</summary>
    [GeneratedRegex(@"(?<![\w:])(?<name>[A-Za-z_]\w*)\s+\(?(?<addr>0x00[4-7][0-9A-Fa-f]{5})\b")]
    private static partial Regex NameAndAddress();

    /// <summary>
    /// Known citation errors awaiting correction. The gate flags an entry once its source citation has been fixed.
    /// </summary>
    private static readonly string[] KnownWrongCitations = [];

    /// <summary>Every <c>Name 0xADDRESS</c> pair on an <c>// orig:</c> line names a function's start; the known wrong ones are listed above and nothing else.</summary>
    [Fact]
    public void EveryCitedAddressIsTheStartOfItsFunction()
    {
        if (RepoPaths.IsPublicTree)
        {
            EveryOrigLineNamesWithoutAddresses(); // the public tree cites no address: none may be left
            return;
        }
        var start = FunctionStarts();
        var wrong = new List<string>();
        var seenKnown = new HashSet<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!OrigLine().IsMatch(lines[i]))
                {
                    continue;
                }
                foreach (Match m in NameAndAddress().Matches(lines[i]))
                {
                    var name = m.Groups["name"].Value;
                    var addr = m.Groups["addr"].Value;
                    if (!start.TryGetValue(name, out var starts) || starts.Contains(addr, StringComparer.OrdinalIgnoreCase))
                    {
                        continue; // not a function of the original (data, a C# name), or right
                    }
                    var cited = $"{name} {addr}";
                    if (KnownWrongCitations.Contains(cited, StringComparer.OrdinalIgnoreCase))
                    {
                        seenKnown.Add(cited.ToLowerInvariant());
                        continue;
                    }
                    wrong.Add($"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}: {name} is cited at {addr}, it starts at {string.Join(" or ", starts)}");
                }
            }
        }
        var stale = KnownWrongCitations.Where(k => !seenKnown.Contains(k.ToLowerInvariant())).ToList();
        Assert.True(wrong.Count == 0, "citations of a name with an address that is not the function's start:\n" + string.Join("\n", wrong));
        Assert.True(stale.Count == 0, "known-wrong citations no longer on any line (delete them from KnownWrongCitations):\n" + string.Join("\n", stale));
    }

    /// <summary>The start-address regex recognises the citation formats, and each exception is listed once.</summary>
    [Fact]
    public void TheStartCheckRecognisesItsFormat()
    {
        Assert.Matches(NameAndAddress(), "orig: DamageDice_ 0x004B4444 (combat.c); DiceRoll_ 0x00410B08 (deep6.c)");
        Assert.Matches(NameAndAddress(), "its call of NetMsg_X_ (0x00487D9B) is real");
        Assert.DoesNotMatch(NameAndAddress(), "orig: D:0x005C51E3 the height");
        Assert.Equal(2, NameAndAddress().Matches("A_ 0x00412C3C, B_ 0x00412C40").Count);
        Assert.Equal(KnownWrongCitations.Length, KnownWrongCitations.Distinct().Count());
    }

    /// <summary>name -> the start addresses (0x + 8 hex digits) of the functions of the original with that name (a few static names occur in two modules).</summary>
    private static Dictionary<string, string[]> FunctionStarts() =>
        File.ReadLines(Path.Combine(RepoPaths.CodeRoot, "symbols", "functions.tsv"))
            .Skip(1).Select(l => l.Split('\t')).Where(r => r.Length >= 2)
            .GroupBy(r => r[1], StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(r => "0x" + r[0][2..].ToUpperInvariant().PadLeft(8, '0')).ToArray(), StringComparer.Ordinal);
}

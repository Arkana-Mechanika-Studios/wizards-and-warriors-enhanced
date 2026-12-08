using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

// new: checks the targets counted by a study tool
public sealed partial class TraceabilityTests
{
    // Original symbol spellings include calling-convention suffixes and Watcom names with parentheses.
    [GeneratedRegex(@"\GSTAND-IN\((?<targets>[^,:\s]+(?:, *[^,:\s]+)*)\):")]
    private static partial Regex StandInLabel();

    // a comment that starts with a lower-case "stand-in:" is a label the gate cannot see (it matches only STAND-IN
    [GeneratedRegex(@"//+\s*(?:<[^>]+>\s*)?stand-in:")]
    private static partial Regex LowerCaseLabel();

    // functions null: the public tree (no symbols/), where a label is checked for its form only
    private static bool ValidStandIn(string line, int start, IReadOnlyDictionary<string, string[]>? functions)
    {
        var match = StandInLabel().Match(line, start);
        var targets = match.Groups["targets"].Value;
        return match.Success && (targets == "-" || targets.Split(',', StringSplitOptions.TrimEntries).All(t => t != "-" && (functions?.ContainsKey(t) ?? true)));
    }

    private static Dictionary<string, string[]>? FunctionStartsUnlessPublic() => RepoPaths.IsPublicTree ? null : FunctionStarts();

    /// <summary>Every stand-in label in a product comment declares its original functions or a dash for a non-function gap.</summary>
    [Fact]
    public void EveryStandInLabelDeclaresItsTargets()
    {
        var starts = FunctionStartsUnlessPublic();
        var errors = new List<string>();
        foreach (var file in RepoPaths.ProductSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var comment = lines[i].IndexOf("//", StringComparison.Ordinal);
                if (comment < 0)
                {
                    continue;
                }
                if (LowerCaseLabel().IsMatch(lines[i]))
                {
                    errors.Add($"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}: a lower-case stand-in label (write STAND-IN(...):): {lines[i].Trim()}");
                }
                foreach (Match word in Regex.Matches(lines[i][comment..], "STAND-IN"))
                {
                    if (!ValidStandIn(lines[i], comment + word.Index, starts))
                    {
                        errors.Add($"{Path.GetRelativePath(RepoPaths.RewriteRoot, file)}:{i + 1}: {lines[i].Trim()}");
                    }
                }
            }
        }
        Assert.True(errors.Count == 0, "Invalid stand-in labels:\n" + string.Join("\n", errors));
    }

    [Fact]
    public void ALowerCaseStandInLabelIsRefused()
    {
        Assert.Matches(LowerCaseLabel(), "    // stand-in: the start value 1");
        Assert.Matches(LowerCaseLabel(), "    /// <remarks>stand-in: nothing</remarks>");
        Assert.DoesNotMatch(LowerCaseLabel(), "    // a thing that is not a stand-in: it is ported");
        Assert.DoesNotMatch(LowerCaseLabel(), "    // STAND-IN(-): fine");
    }

    [Fact]
    public void StandInTargetsUseTheSymbolTablesExactSpellings()
    {
        var functions = FunctionStartsUnlessPublic();
        Assert.True(ValidStandIn("STAND-IN(-): a host value", 0, functions));
        Assert.True(ValidStandIn("STAND-IN(_WinMain@16, W?tracklen_CheckTrackLengths2$n(pnul)i):", 0, functions));
        Assert.False(ValidStandIn("STAND-IN: bare label before STAND-IN(DiceRoll_):", 0, functions));
        Assert.False(ValidStandIn("STAND-IN(DiceRoll_, -):", 0, functions));
        Assert.Equal(functions is null, ValidStandIn("STAND-IN(NoSuchOriginal_):", 0, functions)); // the public tree cannot tell
    }
}

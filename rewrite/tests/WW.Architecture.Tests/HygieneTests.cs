using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

/// <summary>
/// Hygiene gates of the product code's text (the code review of 2026-11-15, F4 and F9): comments say what the code does and where it comes from, not
/// which batch wrote it; an <c>// orig:</c> line holds the citation and a short status, the narration goes below it; methods and files stay short,
/// and the ones that are long today are listed in <c>size-ratchet.txt</c>, a list that may only shrink.
/// </summary>
// new: no original counterpart; the gates of the cleanup plan's step 6
public sealed partial class HygieneTests
{
    /// <summary>The longest method body, in lines from its signature to its closing brace, that needs no entry in the ratchet list.</summary>
    public const int MethodLimit = 80;

    /// <summary>The longest file, in lines, that needs no entry in the ratchet list.</summary>
    public const int FileLimit = 600;

    /// <summary>The longest <c>// orig:</c> line, without its indentation.</summary>
    public const int OrigLineLimit = 160;

    // the project's batch names as comments wrote them: "brief rewrite-replay-7", "window-9", "round 28", "screens 3", "UI 2", "vm1", "saves-1", "gpu-2",
    // "a later batch", "the screen pilot", "r31". Tuned on the code of 2026-11-16 so that no real word matches ("window 0", "items 196", "walk 6" do not).
    [GeneratedRegex(@"\bbriefs?\b|\bbrief[-']|\brewrite-[a-z]+|\bwindow[- ]?(?:[1-9]|1[01])\b|\brounds? [23][0-9]\b|\breplay[- ]?[1-9]\b|\bscreens[- ]?[1-9]\b"
        + @"|\bui ?[1-9]\b|\bvm ?[1-9]\b|\bgpu[- ]?[1-9]\b|\bmenus[- ]?[1-9]\b|\bsaves[- ]?[1-9]\b|\bscripts[- ][1-9]\b|\bharness[- ][1-9]\b|\bai-[1-9]\b"
        + @"|\br[23][0-9]\b|\b(?:later|next|this|the|a|earlier|previous|first|second|that|each|every|one|port|own|whose|items') batch(?:es|'s|es')?\b"
        + @"|\bbatch(?:es)? [1-9]\b|\b(?:the|this|screen|a|that) pilot\b|\bfirst slice\b", RegexOptions.IgnoreCase)]
    private static partial Regex BatchReference();

    [GeneratedRegex(@"^\s*//\s*orig:")]
    private static partial Regex OrigLine();

    // a method's or constructor's signature line, Allman style: not a statement, not a type; the name is the first word written directly before a '(' (a tuple return type has a space before its own)
    [GeneratedRegex(@"^(?<indent>\s*)(?=\S)(?!(?:if|for|foreach|while|switch|using|lock|catch|else|fixed|return|do|try|finally|checked|unchecked|unsafe|case|default|await|yield|throw|new)\b)[^=;/]*\s(?<name>\w+)(?:<[^>()]*>)?\(")]
    private static partial Regex Signature();

    [GeneratedRegex(@"\b(class|struct|record|interface|enum)\b")]
    private static partial Regex TypeWord();

    /// <summary>No comment of the product code names a batch, a brief or a round: the history is git's and docs/'.</summary>
    [Fact]
    public void NoCommentNamesABatch()
    {
        var bad = new List<string>();
        foreach (var (file, lines) in Sources())
        {
            for (var i = 0; i < lines.Length; i++)
            {
                var at = lines[i].IndexOf("//", StringComparison.Ordinal);
                if (at >= 0 && BatchReference().Match(lines[i], at) is { Success: true } m)
                {
                    bad.Add($"{file}:{i + 1}: '{m.Value}' in {lines[i].Trim()}");
                }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} comments name a batch (say what the code does and where it comes from):\n" + string.Join("\n", bad.Take(200)));
    }

    /// <summary>An <c>// orig:</c> line holds the citation and a short status; what explains it goes on the comment lines below.</summary>
    [Fact]
    public void NoOrigLineIsOverLong()
    {
        var bad = new List<string>();
        foreach (var (file, lines) in Sources())
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (OrigLine().IsMatch(lines[i]) && lines[i].Trim().Length > OrigLineLimit)
                {
                    bad.Add($"{file}:{i + 1}: {lines[i].Trim().Length} characters");
                }
            }
        }
        Assert.True(bad.Count == 0, $"orig: lines over {OrigLineLimit} characters:\n" + string.Join("\n", bad));
    }

    /// <summary>
    /// Every method over <see cref="MethodLimit"/> lines and every file over <see cref="FileLimit"/> lines is listed in <c>size-ratchet.txt</c> with its
    /// length today, and is no longer than that; a listed one that got shorter than its entry, or under the limit, must have its entry lowered or removed.
    /// </summary>
    [Fact]
    public void LongMethodsAndFilesOnlyShrink()
    {
        var listed = Ratchet();
        var found = Measure();
        var bad = new List<string>();
        foreach (var (key, length) in found)
        {
            if (!listed.TryGetValue(key, out var allowed))
            {
                bad.Add($"new: {key} {length} (over the limit; shorten it)");
            }
            else if (length > allowed)
            {
                bad.Add($"grew: {key} {length} > {allowed}");
            }
            else if (length < allowed)
            {
                bad.Add($"shrank: {key} {length} < {allowed} (lower its entry in size-ratchet.txt)");
            }
        }
        bad.AddRange(listed.Keys.Where(k => !found.ContainsKey(k)).Select(k => $"gone: {k} (under the limit now, or renamed: remove its entry)"));
        Assert.True(bad.Count == 0, "size ratchet (rewrite/tests/WW.Architecture.Tests/size-ratchet.txt):\n" + string.Join("\n", bad));
    }

    /// <summary>The scans recognise what they look for (guards the gates against matching nothing).</summary>
    [Fact]
    public void TheHygieneScansRecogniseTheirFormat()
    {
        Assert.Matches(BatchReference(), "// the walk (brief rewrite-replay-7)");
        Assert.Matches(BatchReference(), "/// <summary>UI 3: the save's picture</summary>");
        Assert.Matches(BatchReference(), "// a later batch ports it");
        Assert.DoesNotMatch(BatchReference(), "// the creation's screens draw it in the left box (PCMInit_'s window 0)");
        Assert.DoesNotMatch(BatchReference(), "// a mesh batch with its place");
        Assert.Matches(Signature(), "    public int Land(int attacker, int defender)");
        Assert.DoesNotMatch(Signature(), "        if (x > 0)");
        Assert.DoesNotMatch(Signature(), "        var x = Foo(1);");
        Assert.DoesNotMatch(Signature(), "            OpenSaveLoad(restore: true, s =>");     // a call whose lambda opens a block is no signature
        Assert.DoesNotMatch(Signature(), "                _town.OpenBuilding(t.Hook switch");
        var probe = Lengths("probe.cs", ["class A", "{", "    public void M(", "        int a)", "    {", "        F();", "    }", "}"]);
        Assert.Equal(5, probe["method probe.cs A.M"]);
    }

    /// <summary>The lengths over the limits, by key ("method FILE TYPE.NAME" or "file FILE"); overloads share the longest.</summary>
    private static Dictionary<string, int> Measure()
    {
        var all = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (file, lines) in Sources())
        {
            if (file.EndsWith(".g.cs", StringComparison.Ordinal))
            {
                continue;
            }
            foreach (var (key, length) in Lengths(file, lines))
            {
                all[key] = Math.Max(all.GetValueOrDefault(key), length);
            }
        }
        return all.Where(e => e.Value > (e.Key.StartsWith("file ", StringComparison.Ordinal) ? FileLimit : MethodLimit))
            .ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);
    }

    /// <summary>Every method's length and the file's, by key: a method runs from its signature to the closing brace at the signature's indentation.</summary>
    private static Dictionary<string, int> Lengths(string file, string[] lines)
    {
        var lengths = new Dictionary<string, int>(StringComparer.Ordinal) { [$"file {file}"] = lines.Length };
        var types = new List<(string Name, int Indent)>();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('['))
            {
                continue;
            }
            var indent = line.Length - trimmed.Length;
            if (trimmed == "}")
            {
                types.RemoveAll(t => t.Indent >= indent); // the type's closing brace
            }
            if (TypeWord().Match(line) is { Success: true } t && !line.Contains('=', StringComparison.Ordinal))
            {
                var after = line[(t.Index + t.Length)..].TrimStart();
                types.Add((new string([.. after.TakeWhile(char.IsLetterOrDigit)]), indent));
                continue;
            }
            if (Signature().Match(line) is not { Success: true } m)
            {
                continue;
            }
            var pad = m.Groups["indent"].Value;
            var j = i + 1;
            while (j < lines.Length && lines[j].Length > 0 && lines[j].StartsWith(pad + " ", StringComparison.Ordinal) && !lines[j].TrimStart().StartsWith('{'))
            {
                j++; // a signature over several lines
            }
            if (j >= lines.Length || lines[j] != pad + "{")
            {
                continue;
            }
            var k = j + 1;
            while (k < lines.Length && lines[k] != pad + "}")
            {
                k++;
            }
            var owner = types.Count > 0 ? types[^1].Name : "";
            var key = $"method {file} {owner}.{m.Groups["name"].Value}";
            lengths[key] = Math.Max(lengths.GetValueOrDefault(key), k - i + 1);
        }
        return lengths;
    }

    private static Dictionary<string, int> Ratchet()
    {
        var path = Path.Combine(RepoPaths.RewriteRoot, "tests", "WW.Architecture.Tests", "size-ratchet.txt");
        return File.ReadAllLines(path)
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => (Key: l[..l.LastIndexOf(' ')], Length: int.Parse(l[(l.LastIndexOf(' ') + 1)..], System.Globalization.CultureInfo.InvariantCulture)))
            .ToDictionary(e => e.Key, e => e.Length, StringComparer.Ordinal);
    }

    /// <summary>The product's sources, by their path under src/ with forward slashes, and their lines.</summary>
    private static IEnumerable<(string File, string[] Lines)> Sources() =>
        RepoPaths.ProductSources()
            .Select(f => (Path.GetRelativePath(Path.Combine(RepoPaths.RewriteRoot, "src"), f).Replace('\\', '/'), File.ReadAllLines(f)))
            .OrderBy(e => e.Item1, StringComparer.Ordinal);

    /// <summary>Writes the ratchet list as the code is today (run by hand when a long method is split: the test then shows what to remove).</summary>
    internal static IEnumerable<string> TodaysList() =>
        Measure().OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"{e.Key} {e.Value}");
}

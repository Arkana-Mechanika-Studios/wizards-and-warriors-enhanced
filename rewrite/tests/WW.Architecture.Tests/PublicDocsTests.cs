namespace WW.Architecture.Tests;

/// <summary>
/// A document that is both in the release's docs folder (packaging/docs) and in the public repository's docs folder (public/docs here, docs/ at
/// the top of the public tree) is one text: the two copies are the same file. KNOWN-DIFFERENCES.md drifted once (the public copy still said
/// the original's flaws were all kept, after the Fixed rules corrected most of them).
/// </summary>
// new: no original counterpart; a gate of the release's documents
public sealed partial class PublicDocsTests
{
    [Fact]
    public void TheDocumentsInBothDocsFoldersAreTheSame()
    {
        var shipped = Path.Combine(RepoPaths.RewriteRoot, "packaging", "docs");
        var published = RepoPaths.IsPublicTree ? Path.Combine(RepoPaths.CodeRoot, "docs") : Path.Combine(RepoPaths.RewriteRoot, "public", "docs");
        var both = Directory.GetFiles(published, "*.md").Select(Path.GetFileName).Where(n => File.Exists(Path.Combine(shipped, n!))).ToList();
        Assert.Contains("KNOWN-DIFFERENCES.md", both);
        var differing = both.Where(n => File.ReadAllText(Path.Combine(shipped, n!)).ReplaceLineEndings("\n") != File.ReadAllText(Path.Combine(published, n!)).ReplaceLineEndings("\n"));
        Assert.Empty(differing);
    }

    /// <summary>
    /// The documents shipped in the release (packaging/docs, the changelog, the package's readme) name no private file: the public export cleans
    /// the repository's copies, but not the release's. FIXED.md shipped a scratch path in 1.0.0 (a note's text of the rules table).
    /// </summary>
    [Fact]
    public void TheShippedDocumentsNameNoPrivateFile()
    {
        var shipped = Directory.GetFiles(Path.Combine(RepoPaths.RewriteRoot, "packaging", "docs"), "*.md")
            .Append(Path.Combine(RepoPaths.RewriteRoot, "packaging", "README.txt"))
            .Append(Path.Combine(RepoPaths.IsPublicTree ? RepoPaths.CodeRoot : RepoPaths.RewriteRoot, "CHANGELOG.md"));   // at the top of the public tree
        var hits = shipped.SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, i, line)))
            .Where(h => PrivatePath().IsMatch(h.line))
            .Select(h => $"{Path.GetFileName(h.f)}:{h.i + 1}: {h.line.Trim()}")
            .ToList();
        Assert.Empty(hits);
    }

    // the private folders: scratch, the notes, the internal reports, the reference files, the symbols
    [System.Text.RegularExpressions.GeneratedRegex(@"\b(scratch|notes|reference|symbols)/|\brewrite/docs\b")]
    private static partial System.Text.RegularExpressions.Regex PrivatePath();
}

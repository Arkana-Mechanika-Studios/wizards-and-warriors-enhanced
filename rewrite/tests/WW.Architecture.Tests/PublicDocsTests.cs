namespace WW.Architecture.Tests;

/// <summary>
/// A document that is both in the release's docs folder (packaging/docs) and in the public repository's docs folder (public/docs here, docs/ at
/// the top of the public tree) is one text: the two copies are the same file. KNOWN-DIFFERENCES.md drifted once (the public copy still said
/// the original's flaws were all kept, after the Fixed rules corrected most of them).
/// </summary>
// new: no original counterpart; a gate of the release's documents
public sealed class PublicDocsTests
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
}

using System.Reflection;

namespace WW.Architecture.Tests;

/// <summary>Finds the repository folders the source-reading gates need, by walking up from the test assembly.</summary>
// new: no original counterpart; test support
internal static class RepoPaths
{
    /// <summary>The folder holding WW.slnx (rewrite).</summary>
    public static string RewriteRoot { get; } = FindRewriteRoot();

    /// <summary>The code folder of the project (parent of rewrite/), where symbols/ lives.</summary>
    public static string CodeRoot { get; } = Path.GetFullPath(Path.Combine(RewriteRoot, ".."));

    /// <summary>
    /// The public repository (written by the public export): it has neither symbols/ nor the internal reports (rewrite/docs), and its
    /// <c>// orig:</c> lines name the original's functions without their addresses (the user's "option B", 2026-12-02). A private checkout
    /// that lost symbols/ still has rewrite/docs, so its citation tests read symbols/ and fail loudly.
    /// </summary>
    public static bool IsPublicTree { get; } =
        !Directory.Exists(Path.Combine(CodeRoot, "symbols")) && !Directory.Exists(Path.Combine(RewriteRoot, "docs"));

    // The rewrite folder of the checkout these tests were built from: the project's folder baked into the assembly at build time (so a build output moved
    // outside the tree by WW_BUILD_DIR still reads this checkout's sources, not another's; WW_ROOT names the project root, not a checkout), else the
    // build output in code/build/rewrite/bin/..., walking up to code/ and down into rewrite/
    private static string FindRewriteRoot()
    {
        if (typeof(RepoPaths).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "RewriteRoot")?.Value is { Length: > 0 } baked
            && File.Exists(Path.Combine(baked, "WW.slnx")))
        {
            return Path.GetFullPath(baked);
        }
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "rewrite", "WW.slnx");
            if (File.Exists(candidate))
            {
                return Path.GetDirectoryName(candidate)!;
            }
        }
        throw new InvalidOperationException("cannot find rewrite/WW.slnx above " + AppContext.BaseDirectory);
    }

    /// <summary>Every C# file of the product projects (src/**), without build output.</summary>
    public static IEnumerable<string> ProductSources() =>
        Directory.EnumerateFiles(Path.Combine(RewriteRoot, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
}

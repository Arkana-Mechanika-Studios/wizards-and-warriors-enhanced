namespace WW.Core.Tests;

/// <summary>The folder of the float and collision evidence: the project's study files at the project root. Not committed; it can hold game data.</summary>
internal static class RepoScratch
{
    public static string Folder { get; } = Find();

    // WW_ROOT (the project root, set for the gate) first: a second checkout or a WW_BUILD_DIR build is not below the project root, so walking up from the assembly can miss it
    private static string Find()
    {
        if (Environment.GetEnvironmentVariable("WW_ROOT") is { Length: > 0 } root && System.IO.Directory.Exists(Path.Combine(root, "scratch")))
        {
            return Path.Combine(root, "scratch", "rewrite", "float");
        }
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (System.IO.Directory.Exists(Path.Combine(dir.FullName, "scratch")))
            {
                return Path.Combine(dir.FullName, "scratch", "rewrite", "float");
            }
        }
        return Path.Combine(AppContext.BaseDirectory, "no-scratch");
    }
}

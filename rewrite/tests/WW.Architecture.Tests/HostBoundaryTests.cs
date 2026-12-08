namespace WW.Architecture.Tests;

/// <summary>
/// The hosts' boundary: a host should receive what it draws and plays as <c>WW.HostApi</c> data and drive the program through
/// few Runner types. The Runner types each host uses today are listed in <c>host-runner-types.txt</c>, a list that may only shrink, as the size ratchet does.
/// </summary>
public sealed class HostBoundaryTests
{
    private static readonly string[] Hosts = ["WW.Host.Sdl", "WW.Host.Common", "WW.Host.Headless"];

    /// <summary>Every Runner type a host uses is listed for that host, and every listed type is still used (a type no longer used leaves the list).</summary>
    [Fact]
    public void TheHostsUseOnlyTheListedRunnerTypes()
    {
        var listed = Listed();
        var bad = new List<string>();
        foreach (var host in Hosts)
        {
            var used = Used(host);
            var allowed = listed.GetValueOrDefault(host) ?? [];
            bad.AddRange(used.Except(allowed).Select(t => $"new: {host} {t}"));
            bad.AddRange(allowed.Except(used).Select(t => $"no longer used: {host} {t} (remove its line)"));
        }
        Assert.True(bad.Count == 0, "host boundary (rewrite/tests/WW.Architecture.Tests/host-runner-types.txt):\n" + string.Join("\n", bad));
    }

    // the Runner types (outermost, generic definitions, element types) a host's types use
    internal static SortedSet<string> Used(string host) => [.. Dependencies.Uses(host)
        .Select(u => Plain(u.Target))
        .Where(t => t.Assembly.GetName().Name == "WW.Runner" && !t.IsGenericParameter)
        .Select(t => Dependencies.Outermost(t).FullName!)];

    private static Type Plain(Type type)
    {
        while (type.HasElementType)
        {
            type = type.GetElementType()!;
        }
        return type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;
    }

    // host-runner-types.txt: "HOST TYPE" per line; '#' starts a comment
    private static Dictionary<string, HashSet<string>> Listed()
    {
        var path = Path.Combine(RepoPaths.RewriteRoot, "tests", "WW.Architecture.Tests", "host-runner-types.txt");
        return File.ReadAllLines(path)
            .Select(l => l.Split('#')[0].Trim())
            .Where(l => l.Length > 0)
            .Select(l => l.Split(' ', 2))
            .GroupBy(p => p[0], p => p[1].Trim())
            .ToDictionary(g => g.Key, g => g.ToHashSet());
    }
}

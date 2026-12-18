using System.Globalization;

namespace WW.Host.Common.Languages;

/// <summary>
/// Which texts each version of the program added (the shipped <c>text-history.txt</c>): a language pack made for an older version (its <c>pack.json</c>
/// "base") is shown the texts added after it as new, so a translator sees what to do after an update (the Deep7 Workshop's filter New and the start page's
/// count). Our own texts are listed whole under the version that added them; the game's own texts only where a version first shows
/// one (a new screen that reads the game's strings). A pack without a readable "base" is taken as made for <see cref="First"/>.
/// </summary>
// new: v18a (not in the original; Darklands Restoration's Workshop has no such list)
public static class TextHistory
{
    /// <summary>The embedded list's resource name.</summary>
    public const string Resource = "WW.Host.Common.Languages.text-history.txt";

    /// <summary>The first version with language packs: a pack whose "base" cannot be read is taken as made for it.</summary>
    public const string First = "1.1";

    private static readonly Lazy<IReadOnlyList<(string Version, IReadOnlyList<string> Keys)>> LazyVersions = new(Read);

    /// <summary>The versions in their order, each with the keys it added (the first: every text of ours of that version and before).</summary>
    public static IReadOnlyList<(string Version, IReadOnlyList<string> Keys)> Versions => LazyVersions.Value;

    /// <summary>The version that added (or first showed) <paramref name="key"/>; null when no version lists it (a game's text shown since the first).</summary>
    public static string? AddedIn(string key) => Versions.FirstOrDefault(v => v.Keys.Contains(key, StringComparer.Ordinal)).Version;

    /// <summary>
    /// The texts a pack made for <paramref name="packVersion"/> (its "base": "1.1", "1.1.2"; null or unreadable: <see cref="First"/>) has not seen, each
    /// with the version that added it, in the list's order.
    /// </summary>
    public static IReadOnlyList<(string Key, string Version)> NewSince(string? packVersion)
    {
        var made = Numbers(packVersion) ?? Numbers(First)!;
        return [.. Versions.Where(v => Numbers(v.Version) > made).SelectMany(v => v.Keys.Select(k => (k, v.Version)))];
    }

    /// <summary>
    /// The version a pack is taken as made for: its "base" when it reads as a version (<c>1.1</c>, <c>1.1.2</c>, <c>1.2.0-rc1</c>), else <see cref="First"/>.
    /// </summary>
    public static string MadeFor(string? packVersion) => Numbers(packVersion) is not null ? Clean(packVersion!) : First;

    /// <summary>Whether <paramref name="version"/> is newer than the pack's <paramref name="packVersion"/> (as <see cref="NewSince"/> reads it).</summary>
    public static bool IsNewer(string version, string? packVersion) => Numbers(version) > (Numbers(packVersion) ?? Numbers(First)!);

    /// <summary>
    /// The version a pack made now by <paramref name="programVersion"/> is made for (its "base"): the program's, or the newest this list names when that is
    /// later (a build before its release already has the release's texts: a pack it makes has seen them all).
    /// </summary>
    public static string BaseFor(string programVersion) =>
        Numbers(programVersion) is { } program && program >= Numbers(Versions[^1].Version)! ? Clean(programVersion) : Versions[^1].Version;

    // "1.2.0" from "1.2.0-rc1+abc"
    private static string Clean(string version) => version.Split('+')[0].Split('-')[0].Trim();

    // a version's numbers (major, minor, patch: a missing part is 0), null when it is none
    private static Version? Numbers(string? version) =>
        version is not null && System.Version.TryParse(Clean(version), out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;

    // the list: "[VERSION]" headings, a key a line, "#" comments and blank lines skipped
    private static IReadOnlyList<(string Version, IReadOnlyList<string> Keys)> Read()
    {
        using var stream = typeof(TextHistory).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"the resource {Resource} is not in the program");
        using var reader = new StreamReader(stream);
        var versions = new List<(string, IReadOnlyList<string>)>();
        List<string>? keys = null;
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                keys = [];
                versions.Add((line[1..^1], keys));
                continue;
            }
            (keys ?? throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"{Resource}: the key {line} is under no version"))).Add(line);
        }
        return versions;
    }
}

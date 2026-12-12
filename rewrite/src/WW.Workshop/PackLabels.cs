namespace WW.Workshop;

/// <summary>
/// How the start page's packs rows tell their folders apart. The game's own packs show their folder from the game's program folder
/// (<c>packs\languages\ru</c>); a pack remembered from elsewhere shows the shortest tail of its folder (at least four parts: the folder above packs is the copy's own name) that no other row shows
/// too, so two copies of the same <c>...\packs\languages\ru</c> differ in the part where their folders differ.
/// </summary>
// new: the start page's rows, after the user's report of two "Русский" and three "Français" lines that looked the same (2026-12-12)
internal static class PackLabels
{
    private const int LeastParts = 4;

    /// <summary>The label of each folder: <paramref name="own"/> from <paramref name="programFolder"/>, <paramref name="remembered"/> by its tail.</summary>
    public static IReadOnlyDictionary<string, string> Of(string? programFolder, IEnumerable<string> own, IEnumerable<string> remembered)
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in own)
        {
            labels[folder] = programFolder is null ? Tail(Parts(folder), LeastParts) : Path.GetRelativePath(programFolder, folder);
        }
        var others = remembered.Where(f => !labels.ContainsKey(f)).ToList();
        var taken = labels.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in others)
        {
            var parts = Parts(folder);
            var count = Math.Min(LeastParts, parts.Length);
            while (count < parts.Length && (taken.Contains(Tail(parts, count)) || others.Any(o => o != folder && Tail(Parts(o), count).Equals(Tail(parts, count), StringComparison.OrdinalIgnoreCase))))
            {
                count++;
            }
            labels[folder] = Tail(parts, count);
        }
        return labels;
    }

    private static string[] Parts(string folder) =>
        Path.TrimEndingDirectorySeparator(folder).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    // the last <count> parts, "…\" before them when parts are left out
    private static string Tail(string[] parts, int count) => count >= parts.Length
        ? string.Join(Path.DirectorySeparatorChar, parts)
        : "…" + Path.DirectorySeparatorChar + string.Join(Path.DirectorySeparatorChar, parts[^count..]);
}

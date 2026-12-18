using System.Text.Json;
using System.Text.Json.Nodes;
using WW.Localization;

namespace WW.Workshop.Text;

/// <summary>A language pack found on this computer: where it is, what it is and how far it is.</summary>
/// <param name="Folder">Its folder (holds pack.json).</param>
/// <param name="Language">Its language tag.</param>
/// <param name="Name">Its name (pack.json's, else the folder's).</param>
/// <param name="Author">Its author, if pack.json names one.</param>
/// <param name="Translated">How many texts it translates (its messages, its variables left out).</param>
/// <param name="Changed">When its newest file changed.</param>
// new: Darklands Restoration's Darklands.Workshop.Text.PackSummary (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
public sealed record PackSummary(string Folder, string Language, string Name, string? Author, int Translated, DateTime Changed)
{
    /// <summary>The names of the game's pictures the pack draws in place of the game's (its <c>textures/NAME.png</c>), in order; none: empty.</summary>
    public IReadOnlyList<string> Pictures { get; init; } = [];

    /// <summary>The version the pack is taken as made for (its "base", else the first with packs: <see cref="WW.Host.Common.Languages.TextHistory.MadeFor"/>).</summary>
    public string MadeFor { get; init; } = WW.Host.Common.Languages.TextHistory.First;

    /// <summary>How many texts newer than the pack (<see cref="WW.Host.Common.Languages.TextHistory.NewSince"/>) it does not translate yet.</summary>
    public int NewToDo { get; init; }
}

/// <summary>
/// The packs the Workshop's start page lists: every folder holding a pack.json in the game's <c>packs/languages</c>, and the packs opened lately, each
/// once, the newest first; and the sample shelf (the Workshop's <c>examples/sample-languages</c>). A zip is played by the game but not edited here: it is
/// not listed. Darklands Restoration names this <c>PackCatalog</c>, which is this program's own catalog of installed packs.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.PackCatalog, renamed (WW.Host.Common.Packs.PackCatalog is the program's)
public static class PackList
{
    /// <summary>The sample shelf's folder in the Workshop's folder.</summary>
    public static string SamplesFolder(string workshopFolder) => Path.Combine(workshopFolder, "examples", "sample-languages");

    /// <summary>The language packs in <paramref name="folders"/> (each a packs folder: its subfolders) and <paramref name="recent"/>, newest first.</summary>
    public static IReadOnlyList<PackSummary> Find(IEnumerable<string> folders, IEnumerable<string> recent)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(recent);
        var candidates = folders.Where(Directory.Exists).SelectMany(Subfolders).Concat(recent);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = new List<PackSummary>();
        foreach (var candidate in candidates)
        {
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
            if (seen.Add(full) && Summary(full) is { } summary)
            {
                found.Add(summary);
            }
        }
        return [.. found.OrderByDescending(p => p.Changed)];
    }

    // a folder's subfolders, none when it cannot be listed
    private static IEnumerable<string> Subfolders(string folder)
    {
        try
        {
            return [.. Directory.EnumerateDirectories(folder).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // the names of the pack's pictures (textures/NAME.png or .bmp: ModShelf.PictureName), each once
    private static List<string> Pictures(string folder)
    {
        var textures = Path.Combine(folder, "textures");
        return !Directory.Exists(textures) ? []
            : [.. Directory.EnumerateFiles(textures, "*", SearchOption.AllDirectories)
                .Select(f => WW.Runner.Mods.ModShelf.PictureName(Path.GetRelativePath(folder, f).Replace('\\', '/'))).OfType<string>().Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>The summary of the pack in <paramref name="folder"/>, or null when it holds no language pack that can be read.</summary>
    public static PackSummary? Summary(string folder)
    {
        var manifestPath = Path.Combine(folder, TextProject.ManifestName);
        try
        {
            if (!File.Exists(manifestPath) || JsonNode.Parse(File.ReadAllText(manifestPath)) is not JsonObject manifest
                || Text(manifest, "language") is not { } language)
            {
                return null;
            }
            var text = Path.Combine(folder, LanguagePack.TextFolder(language));
            var files = Directory.Exists(text) ? Directory.EnumerateFiles(text, "*.ftl", SearchOption.AllDirectories).ToList() : [];
            var messages = files.SelectMany(f => FtlSource.Messages(File.ReadAllText(f))).Select(m => m.Id).ToList();
            var translated = messages.Count;
            var ids = messages.ToHashSet(StringComparer.Ordinal);
            var made = Text(manifest, "base");
            var newToDo = WW.Host.Common.Languages.TextHistory.NewSince(made).Count(k => !ids.Contains(KeyMangling.ToFluentId(k.Key)));
            var changed = files.Select(File.GetLastWriteTime).Append(File.GetLastWriteTime(manifestPath)).Max();
            return new PackSummary(folder, language, Text(manifest, "name") ?? Path.GetFileName(folder), Text(manifest, "author"), translated, changed)
            {
                Pictures = Pictures(folder),
                MadeFor = WW.Host.Common.Languages.TextHistory.MadeFor(made),
                NewToDo = newToDo,
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Copies the pack in <paramref name="from"/> (a sample) into a new folder <paramref name="to"/> (in the game's packs folder): every file but the
    /// Workshop's play-test saves. The folder must not exist.
    /// </summary>
    public static void Copy(string from, string to)
    {
        if (Directory.Exists(to) || File.Exists(to))
        {
            throw new IOException($"{to} is there already: choose another name");
        }
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(from, file);
            if (relative.StartsWith(".workshop", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    // a text field of the manifest, null when missing or empty
    private static string? Text(JsonObject manifest, string key) =>
        manifest[key] is JsonValue v && v.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
}

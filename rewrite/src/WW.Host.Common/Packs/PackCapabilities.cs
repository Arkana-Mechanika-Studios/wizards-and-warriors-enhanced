using System.Text.Json;

namespace WW.Host.Common.Packs;

/// <summary>One capability a pack may declare: its name, the kinds of pack that may use it, and its place in the pack (a folder of files of one ending, or a file).</summary>
/// <param name="Name">Its name in the manifest.</param>
/// <param name="Kinds">The kinds of pack that may declare it.</param>
/// <param name="Place">Its folder (ending in '/') or its file, from the pack's top.</param>
/// <param name="Ending">The ending of its files in its folder (".ftl"); null for a file place.</param>
// new: not in the original
public sealed record PackCapability(string Name, IReadOnlyList<PackKind> Kinds, string Place, string? Ending)
{
    /// <summary>Whether a file of the pack (its path from the top, with '/') is one of this capability's.</summary>
    public bool Holds(string file) => Ending is null ? string.Equals(file, Place, StringComparison.OrdinalIgnoreCase)
        : file.StartsWith(Place, StringComparison.OrdinalIgnoreCase) && Endings.Any(e => file.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>Other endings its folder's files may have beside <see cref="Ending"/> (the pictures' <c>.bmp</c> beside <c>.png</c>).</summary>
    public IReadOnlyList<string> OtherEndings { get; init; } = [];

    /// <summary>The endings of its files in a sentence: ".png or .bmp"; null for a file place.</summary>
    public string? EndingsText => Ending is null ? null : string.Join(" or ", Endings);

    // every ending of its folder's files
    private IEnumerable<string> Endings => Ending is null ? [] : [Ending, .. OtherEndings];

    /// <summary>A folder (ending in '/') whose files the capability's place names (a font set's font files), or null.</summary>
    public string? Beside { get; init; }

    /// <summary>Whether a file lies in the capability's <see cref="Beside"/> folder.</summary>
    public bool IsBeside(string file) => Beside is not null && file.StartsWith(Beside, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a file lies at this capability's place, whatever its ending (a folder's other files are its, but unread), or in its <see cref="Beside"/> folder.</summary>
    public bool Covers(string file) => (Ending is null ? Holds(file) : file.StartsWith(Place, StringComparison.OrdinalIgnoreCase))
        || IsBeside(file);
}

/// <summary>
/// The capabilities this version knows. A pack declaring one it does not know is refused, so an older program never misreads a newer pack; <c>scripts</c> is
/// reserved for a later version and refused by every version so far.
/// </summary>
// new: not in the original
public static class PackCapabilities
{
    private static readonly IReadOnlyList<PackKind> Both = [PackKind.Language, PackKind.Mod], Languages = [PackKind.Language], Mods = [PackKind.Mod];

    /// <summary>Every capability this version knows, in the order the docs list them.</summary>
    public static IReadOnlyList<PackCapability> Known { get; } =
    [
        new("text", Both, "text/", ".ftl"),
        new("fonts", Languages, "hd-fonts.json", null) { Beside = "fonts/" },
        new("pixel-fonts", Languages, "pixel-fonts/", ".json") { Beside = "pixel-fonts/" },
        new("data", Mods, "data/", ".json"),
        new("rules", Mods, "rules.json", null),
        new("textures", Both, "textures/", ".png") { OtherEndings = [".bmp"] },
        new("models", Mods, "models/", ".mdl"),
        // a language pack's movie subtitles and replacement movies: language packs only, not mods, for now
        new("subtitles", Languages, "subtitles/", ".srt"),
        new("movies", Languages, "movies/", ".bik"),
    ];

    /// <summary>The known capability of a name, or null.</summary>
    public static PackCapability? Find(string name) => Known.FirstOrDefault(c => c.Name == name);

    /// <summary>The manifest's <c>capabilities</c>: a list of names, each known and allowed for the kind; null (with a refusal) otherwise.</summary>
    internal static IReadOnlyList<string>? Read(JsonElement root, PackKind kind, string file, List<PackProblem> problems)
    {
        if (!root.TryGetProperty("capabilities", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            problems.Add(new(true, $"{file} has no \"capabilities\" (a list of names such as [\"text\"])"));
            return null;
        }
        var names = new List<string>();
        var refused = false;
        foreach (var entry in list.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { Length: > 0 } name)
            {
                problems.Add(new(true, $"\"capabilities\" in {file} holds {entry.GetRawText()}, which is not a capability's name"));
                refused = true;
                continue;
            }
            if (names.Contains(name))
            {
                problems.Add(new(false, $"\"capabilities\" in {file} names {name} twice"));
                continue;
            }
            refused |= Refused(name, kind, problems);
            names.Add(name);
        }
        if (names.Count == 0 && !refused)
        {
            problems.Add(new(false, $"\"capabilities\" in {file} is empty: the pack changes nothing"));
        }
        return refused ? null : names;
    }

    // a capability this version does not know, or not of the pack's kind: refused, with the sentence
    private static bool Refused(string name, PackKind kind, List<PackProblem> problems)
    {
        var known = string.Join(", ", Known.Where(c => c.Kinds.Contains(kind)).Select(c => c.Name));
        if (Find(name) is not { } capability)
        {
            problems.Add(new(true, $"it uses {name}, which this version does not have (a {KindName(kind)} may use {known})"));
            return true;
        }
        if (!capability.Kinds.Contains(kind))
        {
            problems.Add(new(true, $"a {KindName(kind)} cannot use {name} (it may use {known})"));
            return true;
        }
        return false;
    }

    /// <summary>A kind's name in a sentence: "language pack", "mod".</summary>
    public static string KindName(PackKind kind) => kind == PackKind.Language ? "language pack" : "mod";
}

namespace WW.Host.Common.Packs;

/// <summary>
/// The packs installed: every folder or zip in <c>packs/languages/</c> and <c>packs/mods/</c> beside the program (and beside the settings file when the settings
/// are kept elsewhere), read as <see cref="Pack.Read"/> reads one. A pack in the other kind's folder is refused, and of two packs of a kind with one id the
/// first found (the program's folder first, then by name) is used. The settings choose among them (<see cref="Language"/>, <see cref="Mods"/>).
/// </summary>
/// <param name="Packs">Every pack found, in the order found, usable or not.</param>
// new: not in the original
public sealed record PackCatalog(IReadOnlyList<Pack> Packs)
{
    /// <summary>The packs folder's name, beside the program.</summary>
    public const string FolderName = "packs";

    /// <summary>The subfolder of a kind's packs.</summary>
    public static string SubfolderOf(PackKind kind) => kind == PackKind.Language ? "languages" : "mods";

    /// <summary>No pack.</summary>
    public static PackCatalog None { get; } = new([]);

    /// <summary>The packs folders to search: the program's, then the settings file's folder's when it is another (the application data folder).</summary>
    public static IReadOnlyList<string> Roots(string programFolder, string settingsFile)
    {
        var program = Path.GetFullPath(Path.Combine(programFolder, FolderName));
        var settings = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsFile)) ?? programFolder, FolderName));
        return string.Equals(program, settings, StringComparison.OrdinalIgnoreCase) ? [program] : [program, settings];
    }

    /// <summary>Every pack in the packs folders <paramref name="roots"/> (a folder that does not exist holds none).</summary>
    public static PackCatalog Find(IEnumerable<string> roots, string programVersion)
    {
        var packs = new List<Pack>();
        foreach (var root in roots)
        {
            foreach (var kind in Enum.GetValues<PackKind>())
            {
                var folder = Path.Combine(root, SubfolderOf(kind));
                if (!Directory.Exists(folder))
                {
                    continue;
                }
                var entries = Directory.EnumerateDirectories(folder).Concat(Directory.EnumerateFiles(folder, "*.zip")).Order(StringComparer.OrdinalIgnoreCase);
                packs.AddRange(entries.Select(entry => Placed(Pack.Read(entry, programVersion), kind, packs)));
            }
        }
        return new PackCatalog(packs);
    }

    // a pack in its kind's folder whose id no pack found before it has; else refused with the reason
    private static Pack Placed(Pack pack, PackKind folderKind, List<Pack> before)
    {
        if (pack.Kind is { } kind && kind != folderKind)
        {
            return pack.Refused($"it is a {PackCapabilities.KindName(kind)} in the {SubfolderOf(folderKind)} folder: move it to packs/{SubfolderOf(kind)}");
        }
        return pack.Manifest is { } m && before.FirstOrDefault(p => p.Usable && p.Manifest!.Kind == m.Kind && p.Manifest.Id == m.Id) is { } first
            ? pack.Refused($"another {PackCapabilities.KindName(m.Kind)} has the id \"{m.Id}\" ({first.Path}): that one is used")
            : pack;
    }

    /// <summary>The usable packs of a kind, in the order found.</summary>
    public IEnumerable<Pack> Usable(PackKind kind) => Packs.Where(p => p.Usable && p.Manifest!.Kind == kind);

    /// <summary>
    /// The language pack the setting names (its id; empty: the English), or null with the reason when it is missing or refused (the English is used).
    /// </summary>
    public Pack? Language(string? id, out string? problem)
    {
        problem = null;
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }
        var pack = Usable(PackKind.Language).FirstOrDefault(p => p.Manifest!.Id == id);
        problem = pack is not null ? null : Missing(PackKind.Language, id) + ": the English is used";
        return pack;
    }

    /// <summary>The mods the setting names for new games (their ids, in its order), and a reason for each that is missing or refused (it is left out).</summary>
    public IReadOnlyList<Pack> Mods(IEnumerable<string> ids, List<string> problems)
    {
        var mods = new List<Pack>();
        foreach (var id in ids.Distinct())
        {
            if (Usable(PackKind.Mod).FirstOrDefault(p => p.Manifest!.Id == id) is { } mod)
            {
                mods.Add(mod);
            }
            else
            {
                problems.Add(Missing(PackKind.Mod, id) + ": new games play without it");
            }
        }
        return mods;
    }

    // why a pack of an id is not used: none found, or the refusal of a refused pack of that id or folder name
    private string Missing(PackKind kind, string id) =>
        Packs.FirstOrDefault(p => !p.Usable && (p.Manifest?.Id == id || System.IO.Path.GetFileNameWithoutExtension(p.Path) == id)) is { } refused
            ? $"the {PackCapabilities.KindName(kind)} \"{id}\" is not used ({refused.Problems.First(p => p.Refuses).Text})"
            : $"no {PackCapabilities.KindName(kind)} \"{id}\" is in packs/{SubfolderOf(kind)}";

    /// <summary>The catalog in lines for the log and <c>--list-packs</c>: each pack, then its warnings.</summary>
    public IEnumerable<string> Lines() =>
        Packs.Count == 0 ? ["packs: none"] : Packs.SelectMany(p => new[] { "packs: " + p }.Concat(p.Problems.Where(q => !q.Refuses).Select(q => "packs:   " + q)));
}

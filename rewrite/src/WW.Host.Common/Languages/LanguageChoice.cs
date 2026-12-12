using WW.Host.Common.Packs;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages;

/// <summary>
/// Which language pack a run draws in: <c>--language-pack</c> (a pack's id, or a pack's folder or zip anywhere:
/// a translator's work in progress), else the setting <c>packs.language</c> (a pack's id in <c>packs/languages</c>); empty is the English. A pack that is
/// missing, refused or not a language pack leaves the English, and the log says why.
/// </summary>
// new: not in the original; Darklands Restoration's language pack choice (its setting, --language-pack)
internal static class LanguageChoice
{
    /// <summary>The pack <paramref name="chosen"/> names (an id or a path), read over <paramref name="files"/>' texts, or null (the English).</summary>
    public static LanguageOverlay? Load(string? chosen, string settingsPath, IGameFiles files, Action<string> report)
    {
        if (string.IsNullOrEmpty(chosen))
        {
            return null;
        }
        // an installed pack's id first: a folder or zip of that name in the current folder (a translation's source folder "Ru" beside the program,
        // GitHub issue #1) is read as a pack only when no installed pack has the id
        var pack = Choose(chosen, PackCatalog.Find(PackCatalog.Roots(AppContext.BaseDirectory, settingsPath), ProductVersion.Text), report);
        if (pack is null)
        {
            return null;
        }
        var overlay = LanguageOverlay.Load(pack, files, report);
        if (overlay is not null)
        {
            report($"text: the language pack \"{pack.Manifest!.Name}\" ({pack.Manifest.Language}, {pack.Path}): {overlay.Texts.Messages.Count} texts in {overlay.Texts.Files} files");
            if (overlay.HdReason is { } why)
            {
                report(why);
            }
        }
        return overlay;
    }

    /// <summary>
    /// The language pack <paramref name="chosen"/> names: the installed pack of that id, else a pack's folder or zip at that path, else none (the log
    /// says why).
    /// </summary>
    internal static Pack? Choose(string chosen, PackCatalog catalog, Action<string> report)
    {
        var installed = catalog.Language(chosen, out var problem);
        if (installed is not null)
        {
            return installed;
        }
        if (!Directory.Exists(chosen) && !File.Exists(chosen))
        {
            report("text: " + problem);
            return null;
        }
        var pack = Pack.Read(Path.GetFullPath(chosen), ProductVersion.Text);
        if (!pack.Usable || pack.Kind != PackKind.Language)
        {
            report($"text: {chosen} is not used ({(pack.Kind is PackKind.Mod ? "it is a mod, not a language pack" : pack.Problems.FirstOrDefault(p => p.Refuses)?.Text)}): the English is used");
            return null;
        }
        return pack;
    }

    /// <summary>The language packs installed (usable, in the order found): each its id and its name, as the Language rows offer them after English.</summary>
    public static IReadOnlyList<(string Id, string Name)> Installed(PackCatalog catalog) =>
        [.. catalog.Usable(PackKind.Language).Select(p => (p.Manifest!.Id, p.Manifest.Name))];
}

using System.Text;
using WW.Host.Common.Packs;
using WW.Localization;
using WW.Runner.Menus;

namespace WW.Host.Common.Languages;

/// <summary>
/// This program's own words (<see cref="MenuTexts"/>: menus, settings rows and values, the launcher, every key's name, notices) as a language pack's keys
///: each under <c>ww:</c> and its key (<see cref="MenuTexts.PackKey"/>), its English the table's, its
/// arguments <c>{0}</c> ... as <c>{ $arg0 }</c> ... The English of them all is the repository's <c>ww.ftl</c> beside this file (<see cref="Ftl"/>); a pack
/// translates them like the game's texts, and its words are laid over a player's <c>translation.json</c> (the pack wins: <see cref="MenuTexts.Over"/>).
/// </summary>
// new: not in the original; Darklands Restoration's own texts (its id:rw keys), for this program's
internal static class OwnTexts
{
    /// <summary>Every text of ours with its pack key and English, in key order (the tooltips' are <see cref="TooltipKeys"/>').</summary>
    public static IEnumerable<(string Key, string English)> English() =>
        MenuTexts.EnglishTable.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (MenuTexts.PackKey(p.Key), p.Value));

    /// <summary>The translator's note of a text of ours by its pack key (where it shows, its arguments: <see cref="MenuTexts.NoteTable"/>), or null.</summary>
    public static string? Note(string packKey) =>
        packKey.StartsWith(MenuTexts.PackPrefix, StringComparison.Ordinal) ? MenuTexts.NoteTable.GetValueOrDefault(packKey[MenuTexts.PackPrefix.Length..]) : null;

    /// <summary>
    /// The ones the draw side recognises by their English (<see cref="TextOverlay"/>: a text of ours drawn in English is put in the pack's words where it is
    /// drawn, and is not a text no key reached): every one but the key names and the texts of fewer than two letters (a drawn "A", "1" or "&lt;" is not taken
    /// for a key's name or a button's sign).
    /// </summary>
    public static IEnumerable<(string Key, string English)> Recognisable() =>
        English().Where(t => !KeyNamesPrefixes.Any(p => t.Key.StartsWith(p, StringComparison.Ordinal)) && t.English.Count(char.IsLetter) >= 2);

    // the key names' pack keys (the Keys page's and the options book's)
    private static IReadOnlyList<string> KeyNamesPrefixes { get; } = [.. MenuTexts.KeyNamePrefixes.Select(p => MenuTexts.PackPrefix + p)];

    /// <summary>
    /// Our texts in a pack's words, by <see cref="MenuTexts"/>' keys: each the pack translates, its arguments left as <c>{0}</c> ... for
    /// <see cref="MenuTexts.Of"/> to fill.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Translated(ILocalizer pack)
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, english) in MenuTexts.EnglishTable)
        {
            var packKey = MenuTexts.PackKey(key);
            if (pack.IsTranslated(packKey))
            {
                var args = GameTextFormat.Arguments(packKey, english).ToDictionary(a => a.Name, a => (object?)a.Code, StringComparer.Ordinal);
                words[key] = pack.Get(packKey, args);
            }
        }
        return words;
    }

    /// <summary>
    /// The texts of a language pack (usable, of kind language), read from its files without the game's (the launcher's: our words only); null with the reason in
    /// <paramref name="report"/> when its files cannot be opened. Its Fluent problems go to <paramref name="report"/> and its valid texts are kept.
    /// </summary>
    public static LanguagePack? Read(Pack pack, Action<string> report)
    {
        string? why = null;
        if (pack.Manifest is not { Language: { } language } manifest || PackFiles.Open(pack.Path, out why) is not { } files)
        {
            report($"text: the language pack {pack.Path} is not used: {why ?? "it is not a language pack"}");
            return null;
        }
        var texts = LanguagePack.Load(language, manifest.Name, files.Files.Select(f => (f, (Func<string>)(() => Encoding.UTF8.GetString(files.Read(f))))),
            manifest.Capabilities.Contains("text"));
        foreach (var problem in texts.Problems)
        {
            report($"text: {manifest.Id}: {problem}");
        }
        return texts;
    }

    /// <summary>
    /// The English of our texts as the repository keeps it (<c>ww.ftl</c>, the template's <see cref="TranslatorTemplate.OwnFile"/> without the boxes): what a
    /// translator of our words starts from. A test keeps the file in the repository equal to it.
    /// </summary>
    public static string Ftl() =>
        TranslatorTemplate.Files(English(), "en", "English", ProductVersion.Text, notes: Note)[LanguagePack.TextFolder("en") + TranslatorTemplate.OwnFile];
}

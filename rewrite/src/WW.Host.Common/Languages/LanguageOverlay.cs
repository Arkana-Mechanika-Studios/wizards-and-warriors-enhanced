using System.Text;
using WW.Host.Common.Languages.PixelFonts;
using WW.Host.Common.Packs;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages;

/// <summary>
/// The language pack a run draws in: its texts over the game's English (<see cref="TextOverlay"/>, applied only
/// where a text is drawn: <c>SkinWriter</c>), its typed keywords (<see cref="TypedWords"/>), its own HD fonts (<c>hd-fonts.json</c>), our tooltips' names
/// and our own words (<see cref="OwnTexts"/>). The game's logic never sees it: rules, timing, keyword matching, saves, replays and the oracle keep the English bytes.
/// </summary>
/// <param name="Pack">The pack, as the loader read it.</param>
/// <param name="Texts">Its Fluent texts.</param>
/// <param name="Overlay">The draw side's overlay of its texts over the game's English.</param>
/// <param name="Typed">Its typed keywords.</param>
// new: not in the original; Darklands Restoration's language packs, fitted to this game's draw side
internal sealed record LanguageOverlay(Pack Pack, LanguagePack Texts, TextOverlay Overlay, TypedWords Typed)
{
    /// <summary>The pack's own HD fonts (its <c>hd-fonts.json</c>), or null: the shipped set draws.</summary>
    public FontSet? Fonts { get; init; }

    /// <summary>
    /// The letters of the pack's texts the game's own fonts lack (they hold codes 0 to 127): with any, and no pixel fonts of the pack's own, the text is drawn in
    /// HD whatever the setting.
    /// </summary>
    public string Letters { get; init; } = "";

    /// <summary>
    /// The pack's letters built in the look of the game's fonts (its <c>pixel-fonts/</c>), by the game's font file: those fonts draw them as the game draws its
    /// own letters (<see cref="InterfaceAssets.AddedGlyphs"/>). Empty: none.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<char, PixelGlyph>> Glyphs { get; init; } = new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>>();

    /// <summary>
    /// Whether the text must be drawn in HD (the game's fonts lack letters the pack uses, and the pack brings no pixel fonts: with them, only a line holding a
    /// letter its font still lacks is drawn in HD).
    /// </summary>
    public bool NeedsHd => Letters.Length > 0 && Glyphs.Count == 0;

    /// <summary>The letters of <see cref="Letters"/> some face of the pack's pixel fonts lacks (drawn in HD where they appear); "" with no pixel fonts.</summary>
    public string Unbuilt => Glyphs.Count == 0 ? "" : string.Concat(Letters.Where(c => !char.IsWhiteSpace(c) && Glyphs.Values.Any(g => !g.ContainsKey(c))));

    /// <summary>
    /// The pack's pictures (its <c>textures/NAME.png</c> or <c>.bmp</c>, the mods' format) by key (<see cref="Runner.Mods.ModShelf.PictureKey"/>): each drawn in place of
    /// the game's picture of its name, a played mod's included (<see cref="Over"/>). Empty: none.
    /// </summary>
    public IReadOnlyDictionary<string, Func<byte[]>> Pictures { get; init; } = new Dictionary<string, Func<byte[]>>();

    /// <summary>The pack's subtitles and movies (its <c>subtitles/</c> and <c>movies/</c>). None: the game's movies, no subtitles.</summary>
    public PackMovies Movies { get; init; } = PackMovies.None;

    /// <summary>The game files <paramref name="files"/> as the drawing reads them with this pack: its pictures laid over theirs (themselves when it has none).</summary>
    public IGameFiles Over(IGameFiles files) => Pictures.Count == 0 ? files : files.WithPictures(Pictures);

    /// <summary>
    /// The pack's words for a line of the game's English (<see cref="TextOverlay.Try"/>), or null: for a screen that cuts or fills a game's text
    /// before drawing it, so the drawing's overlay would no longer know it (the multiplayer's, v18a).
    /// </summary>
    public string? GameWords(string english) => Overlay.Try(english);

    /// <summary>The talk's typed keywords in the pack's words (<see cref="Typed"/>): the host's line, given to the game in English.</summary>
    public TalkTyping Talk { get; init; } = new(TypedWords.None);

    /// <summary>Our tooltips' names in the pack's words, by screen and key (the skin's <c>NameTable</c>'s shape): the pack's <c>ww:tooltip.</c> keys it translates.</summary>
    public IReadOnlyDictionary<string, Dictionary<string, string>> Tooltips { get; init; } = new Dictionary<string, Dictionary<string, string>>();

    /// <summary>Our own words in the pack's (its <c>ww:</c> texts, <see cref="OwnTexts.Translated"/>), by <see cref="Runner.Menus.MenuTexts"/>' keys.</summary>
    public IReadOnlyDictionary<string, string> OwnWords { get; init; } = new Dictionary<string, string>();

    // the texts of ours given in a translation's words this run (the pack's or translation.json's), which the log of texts no key reached leaves out
    private readonly HashSet<string> _said = new(StringComparer.Ordinal);

    /// <summary>
    /// A text of ours given in a translation's words (<see cref="Runner.Menus.MenuTexts.Said"/>): the drawing keeps it as it is (<see cref="TextOverlay.Drawn"/>)
    /// and the log of texts no key reached leaves it out.
    /// </summary>
    public void Said(string text)
    {
        if (_said.Count < MostSaid && _said.Add(text))
        {
            Overlay.Drawn(text);
        }
    }

    /// <summary>
    /// A text of ours in English where the pack has no words for it (<see cref="Runner.Menus.MenuTexts.Kept"/>): drawn as it is, never as the original behaves against the
    /// game's texts (a pattern's or a part's), unless it is a game's whole text as it is (the game's own "OK" elsewhere keeps its translation).
    /// </summary>
    // new: v18a (a refusal's line of ours, untranslated, showed "the host" and a pack's "plays")
    public void Ours(string text)
    {
        if (_said.Count < MostSaid && !Overlay.IsWholeEnglish(text) && _said.Add(text))
        {
            Overlay.Drawn(text);
        }
    }

    private const int MostSaid = 16384;
    private const char Tab = (char)9;

    /// <summary>
    /// The log of what still shows English with this pack, for its translator: the texts drawn this
    /// run that no key's English gave (a pack cannot translate them: worth a report), then the keys drawn whose English showed because the pack does not
    /// translate them, with how often. Null when there is nothing to tell.
    /// </summary>
    public string? Untranslated()
    {
        var unreached = Overlay.Unrecognised.Where(t => t.Any(char.IsLetter) && !Reached(t)).Order(StringComparer.Ordinal).ToList();
        var missing = Texts.Localizer.Missing.Snapshot();
        if (unreached.Count == 0 && missing.Count == 0)
        {
            return null;
        }
        var sb = new StringBuilder();
        sb.AppendLine($"# What still showed English with the language pack '{Pack.Manifest!.Name}' ({Pack.Manifest.Language}) in this run.");
        sb.AppendLine($"# Texts no key reached ({unreached.Count}): drawn as they are; a pack cannot translate them (a report of them helps).");
        unreached.ForEach(t => sb.AppendLine(t));
        sb.AppendLine($"# Keys the pack does not translate ({missing.Count}): their English showed. Times drawn, key, Fluent id.");
        foreach (var entry in missing)
        {
            sb.Append(entry.Count).Append(Tab).Append(entry.Key).Append(Tab).AppendLine(KeyMangling.ToFluentId(entry.Key));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Whether a drawn text is in the pack's words: a translation the overlay gave or a text marked as the pack's (<see cref="TextOverlay.IsPacks"/>), or
    /// our own words in a translation's (<see cref="Said"/>; a menu row's name with its restart mark, key names joined). The drawing fits such a text whole
    /// to its box.
    /// </summary>
    public bool IsPacks(string text) => Overlay.IsPacks(text) || (text.Any(char.IsLetter) && MadeOfSaid(text));

    // a drawn text our words gave: a piece of one (a wrapped line), or made of them only
    private bool Reached(string text) => _said.Any(s => s.Contains(text, StringComparison.Ordinal)) || MadeOfSaid(text);

    // a drawn text made of our words given in a translation's only (key names joined with ", ", a chord's modifier and key joined with "+", a row's name
    // and its restart mark " *": MenuLayout, KeyNames.Shown)
    private bool MadeOfSaid(string text) =>
        (text.EndsWith(" *", StringComparison.Ordinal) ? text[..^2] : text).Split(", ").SelectMany(p => p.Split('+'))
            .All(p => !p.Any(char.IsLetter) || _said.Contains(p));

    /// <summary>The line the run's log gives when the pack draws in HD by itself (which letters, and why), or draws letters in its own pixel fonts.</summary>
    public string? HdReason => NeedsHd
        ? $"text: the language pack \"{Pack.Manifest!.Name}\" uses letters the game's fonts lack ({Sample(Letters)}): its text is drawn in HD, whatever the lettering setting"
        : Glyphs.Count > 0
        ? $"text: the language pack \"{Pack.Manifest!.Name}\" draws its letters in its own pixel fonts ({Glyphs.Count} faces)"
            + (Unbuilt.Length > 0 ? $"; a line holding a letter they lack ({Sample(Unbuilt)}) is drawn in HD" : "")
        : null;

    /// <summary>
    /// The language pack <paramref name="pack"/> (usable, of kind language) read over the game's texts of <paramref name="files"/>; its problems (a Fluent
    /// syntax error, a font set that cannot be read) go to <paramref name="report"/>, its valid texts are used. Null when the game's files give no text.
    /// </summary>
    public static LanguageOverlay? Load(Pack pack, IGameFiles files, Action<string> report)
    {
        var game = GameTexts.Read(files).Select(t => (t.Key, t.English)).ToList();
        if (game.Count == 0)
        {
            report($"text: the language pack {pack.Path} is not used: the game's texts cannot be read");
            return null;
        }
        if (OwnTexts.Read(pack, report) is not { } texts || PackFiles.Open(pack.Path, out _) is not { } packFiles)
        {
            return null;
        }
        var (manifest, language) = (pack.Manifest!, texts.Language);
        var english = game.Concat(TooltipKeys.English()).Concat(OwnTexts.Recognisable()).ToList();
        var fonts = manifest.Capabilities.Contains("fonts") ? PackFonts.Read(packFiles, report) : null;
        var glyphs = manifest.Capabilities.Contains("pixel-fonts") ? PixelFontFile.ByFont(PixelFontFile.ReadAll(packFiles, report)) : null;
        var typed = new TypedWords(english, texts.Localizer);
        foreach (var (word, kept, lost) in typed.Clashes)
        {
            report($"text: {manifest.Id}: the typed word \"{word}\" is {kept}'s and {lost}'s: {kept} is said");
        }
        var overlay = new TextOverlay(english, texts.Localizer, language, JoinedLines.All);
        return new LanguageOverlay(pack, texts, overlay, typed)
        {
            Talk = new TalkTyping(typed, overlay.PlayerWord),        // a word typed in talk is said back as typed
            Fonts = fonts,
            Letters = Lacked(texts),
            Glyphs = glyphs ?? new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>>(),
            Tooltips = TooltipKeys.Translated(texts.Localizer),
            OwnWords = OwnTexts.Translated(texts.Localizer),
            Pictures = manifest.Capabilities.Contains("textures") ? ReadPictures(packFiles, report) : new Dictionary<string, Func<byte[]>>(),
            Movies = PackMovies.Read(packFiles, manifest, report),
        };
    }

    // the pack's pictures (a PNG or a BMP of the game's kind; a PNG before a BMP of its name), each read when first drawn; one whose head is not a picture
    // this version reads is left out (the game's is drawn), as a mod's is refused
    private static Dictionary<string, Func<byte[]>> ReadPictures(PackFiles files, Action<string> report)
    {
        var pictures = new Dictionary<string, Func<byte[]>>(StringComparer.Ordinal);
        foreach (var file in Runner.Mods.ModShelf.OnePerKey(files.Files.Where(Runner.Mods.ModShelf.IsPicture)))
        {
            try
            {
                if (Runner.Mods.ModShelf.PictureHeadProblem(file, files.Read(file, Runner.Mods.ModShelf.PictureHeadBytes)) is { } problem)
                {
                    report($"pictures: the language pack's picture is not used: {problem}");
                    continue;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                report($"pictures: the language pack's picture {file} is not used: it cannot be read ({e.Message})");
                continue;
            }
            pictures.TryAdd(Runner.Mods.ModShelf.AssetKey(file), () => files.Read(file));
        }
        return pictures;
    }

    // the characters the pack's values hold beyond the game's fonts' 128 codes
    private static string Lacked(LanguagePack texts) =>
        string.Concat(texts.Messages.SelectMany(m => m.Message.Value).Where(c => c > '~').Distinct().Order());

    // a few of the letters for the log
    private static string Sample(string letters) => letters.Length <= 8 ? string.Join(' ', letters.ToCharArray()) : string.Join(' ', letters[..8].ToCharArray()) + " ...";
}

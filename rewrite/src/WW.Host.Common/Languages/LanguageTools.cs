using System.Text;
using WW.Host.Common.Languages.PixelFonts;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages;

/// <summary>
/// The translators' commands: <c>--translator-template DIR</c> writes the game's English from the player's own files as a
/// language pack to start from, each message's key, box and arguments in a comment; <c>--pseudo-language-pack DIR</c> writes the pseudo-language's pack
/// (<c>qps</c>: every text accented, longer and bracketed, to find a text no key reaches and a box too narrow); <c>--check-language-pack DIR|ZIP</c> checks a
/// pack's texts against the game's English (<see cref="LanguageCheck"/>), after the pack's own checks (<see cref="PackCheck"/>).
/// </summary>
// new: Darklands Restoration's --translator-template and --check-language-pack, for this game's texts
public static class LanguageTools
{
    /// <summary>The pseudo-language's code (Darklands Restoration's, Windows' own pseudo-locale).</summary>
    public const string Pseudo = "qps";

    /// <summary>The embedded boxes of the texts (keys and pixels, no words: <see cref="TextBoxes"/>), measured on the screen tour.</summary>
    public const string BoxesResource = "WW.Host.Common.Languages.text-boxes.json";

    /// <summary>
    /// The texts a pack can translate: the game's English from <paramref name="files"/>, then our tooltips' names, our own words and the lines the game joins.
    /// </summary>
    public static IReadOnlyList<(string Key, string English)> English(IGameFiles files) =>
        [.. GameTexts.Read(files).Select(t => (t.Key, t.English)), .. Ours()];

    // our texts (the tooltips' names, our own words, the joined lines): what the English holds without the game's
    private static IEnumerable<(string Key, string English)> Ours() => TooltipKeys.English().Concat(OwnTexts.English()).Concat(JoinedLines.English());

    /// <summary>
    /// A text's note for the translator's comment, in place of its arguments' plain words: a joined line's parts (<see cref="JoinedLines"/>), or where a text
    /// of ours shows and what its arguments are (<see cref="OwnTexts.Note"/>); null: the comment names the arguments.
    /// </summary>
    public static string? Note(string key) => JoinedLines.Note(key) ?? OwnTexts.Note(key);

    /// <summary>The boxes the program ships, by key (none when the file is not there).</summary>
    public static IReadOnlyDictionary<string, TextBox> Boxes()
    {
        using var stream = typeof(LanguageTools).Assembly.GetManifestResourceStream(BoxesResource);
        if (stream is null)
        {
            return new Dictionary<string, TextBox>();
        }
        using var reader = new StreamReader(stream);
        return TextBoxes.Parse(reader.ReadToEnd()).ToDictionary(b => b.Key, StringComparer.Ordinal);
    }

    /// <summary>Writes the template (or, with <paramref name="pseudo"/>, the pseudo-language's pack) to <paramref name="folder"/>; the exit code.</summary>
    public static int Template(string folder, IGameFiles files, bool pseudo, TextWriter output)
    {
        var english = English(files);
        if (english.Count == Ours().Count())
        {
            output.WriteLine($"No game texts: give the game folder with --game DIR (or the settings' game folder).");
            return PackCheck.Refused;
        }
        var written = TranslatorTemplate.Files(english, pseudo ? Pseudo : "en", pseudo ? "Pseudo-language" : "English (the template)", TextHistory.BaseFor(ProductVersion.Text), Boxes(),
            pseudo ? v => PseudoLocale.Transform(v) : null, notes: Note);
        foreach (var (path, text) in written)
        {
            var full = Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text, new UTF8Encoding(false));
        }
        output.WriteLine($"Wrote {english.Count} texts in {written.Count - 1} files to {folder}. These are your game's texts: keep them to yourself, share only your translation.");
        return PackCheck.Clean;
    }

    /// <summary>Checks the pack at <paramref name="path"/> (its manifest and files, then its texts against <paramref name="files"/>' English); the exit code.</summary>
    public static int Check(string path, IGameFiles files, string programVersion, TextWriter output)
    {
        var english = English(files);
        var noGame = english.Count == Ours().Count();
        var code = PackCheck.Run(path, programVersion, output, game: noGame ? null : files);    // its pictures checked against the game's names
        if (CheckTexts(path, files, noGame ? [] : english, programVersion, output.WriteLine) is not { } checkedTexts)
        {
            return code;
        }
        if (noGame)
        {
            output.WriteLine("The texts are not checked: no game texts (give the game folder with --game DIR).");
            return Math.Max(code, PackCheck.Warnings);
        }
        var findings = checkedTexts.Findings;
        if (Pack.Read(path, programVersion).Manifest is { } manifest && !manifest.Capabilities.Contains("text") && checkedTexts.Texts.Messages.Count == 0)
        {
            // a pack of pictures, subtitles or movies only (an English subtitles pack): nothing of the texts to check
            output.WriteLine("Texts: none (the pack changes no text: the game's English shows).");
            return Math.Max(code, findings.Count > 0 ? PackCheck.Warnings : PackCheck.Clean);
        }
        foreach (var finding in findings)
        {
            output.WriteLine(finding);
        }
        // a text with no words to translate (only arguments, breaks, digits, signs) is done without one: the game's English is the same
        var given = checkedTexts.Texts.Messages.Select(m => m.Message.Id).ToHashSet(StringComparer.Ordinal);
        var nothing = english.Count(e => !GameTextFormat.HasWords(e.Key, e.English));
        var translated = english.Count(e => given.Contains(KeyMangling.ToFluentId(e.Key)) && GameTextFormat.HasWords(e.Key, e.English));
        output.WriteLine($"Texts: {translated + nothing} of {english.Count} done ({translated} translated, {nothing} with nothing to translate), "
            + $"{findings.Count(f => f.Error)} errors, {findings.Count(f => !f.Error)} warnings.");
        return Math.Max(code, findings.Any(f => f.Error) ? PackCheck.Refused : findings.Count > 0 ? PackCheck.Warnings : PackCheck.Clean);
    }

    /// <summary>
    /// The texts of the language pack at <paramref name="path"/> and their findings against <paramref name="english"/> (<see cref="English"/>), measured in
    /// the fonts of <paramref name="files"/> and the pack's own. Null when the pack is no language pack that can be read. The check's and the Workshop's one
    /// way to check a pack's texts.
    /// </summary>
    public static CheckedTexts? CheckTexts(string path, IGameFiles files, IReadOnlyList<(string Key, string English)> english, string programVersion, Action<string> report)
    {
        var pack = Pack.Read(path, programVersion);
        if (pack.Kind != PackKind.Language || pack.Manifest is not { Language: { } language } manifest || PackFiles.Open(path, out _) is not { } packFiles)
        {
            return null;
        }
        var texts = LanguagePack.Load(language, manifest.Name, packFiles.Files.Select(f => (f, (Func<string>)(() => Encoding.UTF8.GetString(packFiles.Read(f))))),
            manifest.Capabilities.Contains("text"));
        var fonts = manifest.Capabilities.Contains("fonts") ? PackFonts.Read(packFiles, report) ?? FontSet.Default : FontSet.Default;
        var pixel = manifest.Capabilities.Contains("pixel-fonts") ? PixelFontFile.ReadAll(packFiles, _ => { }) : [];
        var glyphs = PixelFontFile.ByFont(pixel);
        var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(files) { AddedGlyphs = glyphs }) { Report = false };
        // a text in the pack's pixel fonts when its font draws all its letters (the original's lettering), else in the HD faces
        int? Width(string font, string text) => pictures.Font(font) is not { } image ? null
            : glyphs.Count > 0 && text.All(image.Has) ? image.Width(text)
            : TextLayout.Width(fonts, font, image, text) is { } w ? (int)MathF.Ceiling(w) : null;
        var findings = LanguageCheck.Run(texts, english, c => fonts.Faces.Concat(FontSet.Default.Faces).Any(f => f.Has(c)) || glyphs.Values.Any(g => g.ContainsKey(c)),
            Boxes(), Width);
        return new CheckedTexts(texts, [.. findings, .. PixelFontFindings(pixel, files)]);
    }

    // the pack's pixel fonts against the player's game fonts: each made for a font the game draws in, of its height (else its letters are drawn in HD)
    private static IEnumerable<LanguageCheck.Finding> PixelFontFindings(IReadOnlyList<PixelFont> fonts, IGameFiles files)
    {
        var faces = PixelFontPack.Faces();
        foreach (var font in fonts)
        {
            var where = PixelFontFile.Folder + PixelFontFile.JsonOf(font.FontFile);
            if (!faces.Contains(Path.GetFileName(font.FontFile), StringComparer.OrdinalIgnoreCase))
            {
                yield return new LanguageCheck.Finding(false, where, $"{font.FontFile} is no font the game draws its text in: its letters are not used");
                continue;
            }
            // the game's own font missing or unreadable: nothing to compare (the game says why when it runs)
            var game = GameFontFace.Read(files, font.FontFile, out _);
            if (game is not null && game.Height != font.Height)
            {
                yield return new LanguageCheck.Finding(true, where,
                    $"made for a font of {font.Height} rows, but the game's {font.FontFile} has {game.Height}: its letters are drawn in HD (build the pack's fonts again: --make-font-pack)");
            }
        }
    }
}

/// <summary>A language pack's texts as read and their check's findings.</summary>
/// <param name="Texts">The pack's texts.</param>
/// <param name="Findings">The check's findings.</param>
// new: not in the original; the pack check's result (LanguageTools.CheckTexts), for the command and the Workshop
public sealed record CheckedTexts(LanguagePack Texts, IReadOnlyList<LanguageCheck.Finding> Findings);

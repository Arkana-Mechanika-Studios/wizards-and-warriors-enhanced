using System.Text;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Host.Common.Languages;

/// <summary>
/// The command <c>--convert-keyboard-translation FOLDER [--letters TABLE] --out PACK</c> (rewrite/packaging/the project's design notes, "Converting an old
/// keyboard-coded translation"): an old translation that wrote its letters as the game's Latin codes and redrew the game's fonts to show them (its data files
/// in FOLDER: the same files the game's English comes from, <see cref="GameTexts"/>; its <c>translation.json</c> of our words, if it has one) read through its
/// letter table (<see cref="KeyboardLetters"/>: the translator's file, else read from its modded fonts, <see cref="KeyboardFontLetters"/>) and written as a
/// language pack in real letters under our keys (the translator's template's files, <see cref="TranslatorTemplate"/>). It has no pixel fonts: its letters are
/// drawn in HD (<see cref="Lettering"/>). A text the translation leaves as the game's English stays out of the pack (it shows the English); its keywords become
/// the pack's typed words. Its own pictures that differ from the game's (<see cref="TranslationPictures"/>) become the pack's <c>textures/NAME.png</c>. The pack's
/// <c>CONVERTED.txt</c> names, by key, what the table could not map, the pictures placed and those not, and the table used.
/// </summary>
// new: not in the original
public static class KeyboardTranslation
{
    /// <summary>The exit code of a pack written and read back usable.</summary>
    public const int Written = 0;

    /// <summary>The exit code of a conversion that wrote nothing.</summary>
    public const int Failed = 2;

    /// <summary>The note the converter writes into its pack (a note the pack check passes over); a folder holding it may be written over.</summary>
    public const string Note = "CONVERTED.txt";

    /// <summary>The converted texts: by key, in real letters; the keys the translation leaves in English; per key the codes not mapped; keys the game lacks.</summary>
    /// <param name="Texts">Each text the translation gives in its own words (key, text), in the game's order.</param>
    /// <param name="LeftEnglish">The keys of the texts the translation leaves as the game's English (left out of the pack).</param>
    /// <param name="Unmapped">By key, the codes of its text the table does not name (the text keeps them as written).</param>
    /// <param name="Unknown">The translation's keys the game's English lacks (left out).</param>
    // new: not in the original; the converter's result
    public sealed record Converted(IReadOnlyList<(string Key, string Text)> Texts, IReadOnlyList<string> LeftEnglish, IReadOnlyDictionary<string, string> Unmapped,
        IReadOnlyList<string> Unknown);

    /// <summary>
    /// The texts of the translation in <paramref name="translation"/> (its data files) against the game's English in <paramref name="game"/>, and of its
    /// <c>translation.json</c> at <paramref name="ourWords"/> (null: none), each turned into its letters by <paramref name="letters"/>.
    /// </summary>
    public static Converted Convert(IGameFiles translation, IGameFiles game, KeyboardLetters letters, string? ourWords, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(letters);
        var english = GameTexts.Read(game).ToDictionary(t => t.Key, t => t.English, StringComparer.Ordinal);
        var coded = GameTexts.Read(translation).Select(t => (t.Key, Text: t.English)).ToList();
        if (ourWords is not null)
        {
            coded.AddRange(OurWords(ourWords, report));
            foreach (var (key, text) in OwnTexts.English().Concat(TooltipKeys.English()))
            {
                english[key] = text;
            }
        }
        var texts = new List<(string, string)>();
        var unmapped = new Dictionary<string, string>(StringComparer.Ordinal);
        var unknown = new List<string>();
        var leftEnglish = new List<string>();
        foreach (var (key, text) in coded)
        {
            if (!english.TryGetValue(key, out var own))
            {
                unknown.Add(key);
                continue;
            }
            if (text == own)
            {
                leftEnglish.Add(key);
                continue;
            }
            var missing = new SortedSet<char>();
            texts.Add((key, letters.Decode(key, text, missing)));
            if (missing.Count > 0)
            {
                unmapped[key] = string.Concat(missing);
            }
        }
        return new Converted(texts, leftEnglish, unmapped, unknown);
    }

    // a translation.json's words (our menus, settings, key names, tooltips: Translation's sections) under their pack keys
    private static IEnumerable<(string Key, string Text)> OurWords(string path, Action<string> report)
    {
        var read = Translation.Read(path, report);
        foreach (var key in read.Texts.Given.Order(StringComparer.Ordinal))
        {
            yield return (MenuTexts.PackKey(key), read.Texts[key]);
        }
        foreach (var (screen, names) in read.Tooltips.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            foreach (var (key, name) in names.OrderBy(n => n.Key, StringComparer.Ordinal))
            {
                yield return (TooltipKeys.Of(screen, key), name);
            }
        }
    }

    /// <summary>
    /// The command: the translation in <paramref name="folder"/> over the game in <paramref name="game"/>, its table from the file <paramref name="lettersFile"/>
    /// (null: read from its fonts), its <c>translation.json</c> (<paramref name="ourWords"/>, else the folder's own if it has one), written as a pack of
    /// <paramref name="language"/> into <paramref name="outFolder"/> (null: refused, none named); the exit code.
    /// </summary>
    public static int Run(string folder, IGameFiles game, string? lettersFile, string? ourWords, string? outFolder, string language, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (outFolder is null)
        {
            output.WriteLine("refused: give the pack's folder with --out DIR");
            return Failed;
        }
        if (!Directory.Exists(folder))
        {
            output.WriteLine($"refused: {folder} is not a folder");
            return Failed;
        }
        var translation = new DirectoryGameFiles(folder);
        if (GameTexts.Read(game).Count == 0)
        {
            output.WriteLine("refused: no game texts: give the game folder with --game DIR (or the settings' game folder).");
            return Failed;
        }
        if (Letters(translation, game, lettersFile, output) is not { } letters)
        {
            return Failed;
        }
        if (Directory.Exists(outFolder) && Directory.EnumerateFileSystemEntries(outFolder).Any() && !File.Exists(Path.Combine(outFolder, Note)))
        {
            output.WriteLine($"refused: {outFolder} holds other files; name another folder with --out");
            return Failed;
        }
        ourWords ??= Path.Combine(folder, Translation.FileName) is var beside && File.Exists(beside) ? beside : null;
        var converted = Convert(translation, game, letters, ourWords, output.WriteLine);
        var pictures = TranslationPictures.Read(folder, game, GameTexts.ReadsFrom);
        if (converted.Texts.Count == 0)
        {
            output.WriteLine($"refused: {folder} gives no text of its own (its data files are the game's English, or are not there)");
            return Failed;
        }
        try
        {
            if (Directory.Exists(outFolder))
            {
                Directory.Delete(outFolder, recursive: true);
            }
            output.WriteLine(Lettering);
            Write(outFolder, converted, pictures, letters, language, folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"refused: {outFolder} cannot be written ({e.Message})");
            return Failed;
        }
        var pack = Pack.Read(outFolder, ProductVersion.Text);
        foreach (var problem in pack.Problems)
        {
            output.WriteLine(problem);
        }
        output.WriteLine(Summary(converted));
        output.WriteLine(pictures.Summary + (pictures.NotPlaced.Count + pictures.OtherChanged.Count > 0 ? $" What the pack does not carry: {Note}." : ""));
        output.WriteLine(pack.Usable
            ? $"Written: {outFolder}. Check it with --check-language-pack, choose it with --language-pack or the settings' Language."
            : "The pack was written but the program refuses it: see the problems above.");
        return pack.Usable ? Written : Failed;
    }

    // the table: the translator's file, the letters it leaves out guessed from the translation's fonts; else all guessed from the fonts
    private static KeyboardLetters? Letters(IGameFiles translation, IGameFiles game, string? lettersFile, TextWriter output)
    {
        var known = new Dictionary<char, char>();
        if (lettersFile is not null)
        {
            if (!File.Exists(lettersFile))
            {
                return Refuse(output, $"refused: the letter table {lettersFile} is not there");
            }
            var table = KeyboardLetters.Parse(File.ReadAllText(lettersFile, Encoding.UTF8), out var problems);
            foreach (var problem in problems)
            {
                output.WriteLine($"{lettersFile}: {problem}");
            }
            if (table.Letters.Count == 0)
            {
                return Refuse(output, $"refused: {lettersFile} names no letter");
            }
            output.WriteLine($"Letter table: {table.Letters.Count} codes from {lettersFile}.");
            known = new Dictionary<char, char>(table.Letters);
        }
        // how often the translation's own texts (those not the game's English) draw each code: a letter far rarer than its code is not taken for it
        var english = GameTexts.Read(game).ToDictionary(t => t.Key, t => t.English, StringComparer.Ordinal);
        var uses = KeyboardFontLetters.Uses(GameTexts.Read(translation).Where(t => english.GetValueOrDefault(t.Key) != t.English).Select(t => (t.Key, t.English)));
        var guessed = KeyboardFontLetters.Read(translation, game, known, uses);
        if (guessed is null && known.Count == 0)
        {
            return Refuse(output, "refused: no letter table: the translation has no font of the game's to read one from; give one with --letters FILE");
        }
        if (guessed is { Count: > 0 })
        {
            output.WriteLine(known.Count == 0
                ? $"Letter table: {guessed.Count} codes guessed from the translation's fonts (check them; give a table with --letters FILE):"
                : $"Letters the table leaves out, guessed from the translation's fonts (check them; add them to the table to be sure):");
            output.Write(new KeyboardLetters(guessed).Write());
        }
        foreach (var (code, letter) in guessed ?? new Dictionary<char, char>())
        {
            known[code] = letter;
        }
        return new KeyboardLetters(known);
    }

    private static KeyboardLetters? Refuse(TextWriter output, string why)
    {
        output.WriteLine(why);
        return null;
    }

    /// <summary>The converted texts' counts: texts in the pack, left English, not mapped (with up to five keys), keys the game lacks.</summary>
    public static string Summary(Converted converted)
    {
        ArgumentNullException.ThrowIfNull(converted);
        var codes = string.Concat(converted.Unmapped.Values.SelectMany(c => c).Distinct().Order().Select(KeyboardLetters.Name));
        return $"Converted {converted.Texts.Count} texts; {converted.LeftEnglish.Count} left in English (not in the pack); "
            + $"{converted.Unmapped.Count} with codes the table does not name ({(codes.Length == 0 ? "none" : codes)})"
            + (converted.Unmapped.Count == 0 ? "" : $", e.g. {string.Join(", ", converted.Unmapped.Keys.Take(5))}")
            + $"; {converted.Unknown.Count} keys the game lacks (left out).";
    }

    /// <summary>What the output and the note say of the pack's letters: drawn in HD (the translation's redrawn fonts are read only to guess letters).</summary>
    public const string Lettering =
        "Lettering: the pack's letters are drawn in HD text (Cyrillic and Greek always are); it has no pixel fonts. The translation's own fonts were read only "
        + "to guess the letters a table leaves out.";

    /// <summary>
    /// The converted pack's name in the launcher's list: the language's own name ("Русский (converted)"), the code when the system does not know it
    /// (the source folder's name said nothing to a player: "ru (converted from Ru)").
    /// </summary>
    internal static string PackName(string language)
    {
        string own;
        try
        {
            var culture = System.Globalization.CultureInfo.GetCultureInfo(language);
            own = string.IsNullOrEmpty(culture.NativeName) || culture.ThreeLetterISOLanguageName == "ivl" ? language
                : char.ToUpper(culture.NativeName[0], culture) + culture.NativeName[1..];
        }
        catch (System.Globalization.CultureNotFoundException)
        {
            own = language;
        }
        return own + " (converted)";
    }

    // the pack: the template's files of the converted texts (pack.json, text/<language>/*.ftl), the translation's pictures (textures/NAME.png) and the note of
    // what was not mapped, by key, of the pictures not carried, of the table and of the lettering
    private static void Write(string outFolder, Converted converted, TranslationPictures.Found pictures, KeyboardLetters letters, string language, string folder)
    {
        var files = TranslatorTemplate.Files(converted.Texts, language, PackName(language),
            TextHistory.BaseFor(ProductVersion.Text), LanguageTools.Boxes());
        foreach (var (path, text) in files)
        {
            var full = Path.Combine(outFolder, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text, new UTF8Encoding(false));
        }
        foreach (var picture in pictures.Pictures)
        {
            var full = Path.Combine(outFolder, Runner.Mods.ModShelf.PictureKey(picture.Name).Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, picture.Png);
        }
        var note = new StringBuilder();
        note.Append("This pack was converted from a keyboard-coded translation (--convert-keyboard-translation). ").Append(Summary(converted)).Append('\n');
        note.Append("\nTexts holding codes the letter table does not name (kept as written), by key and code:\n");
        foreach (var (key, codes) in converted.Unmapped)
        {
            note.Append(key).Append('\t').Append(string.Join(' ', codes.Select(KeyboardLetters.Name))).Append('\n');
        }
        note.Append("\nTexts left as the game's English (left out: they show the English), by key:\n");
        converted.LeftEnglish.ToList().ForEach(k => note.Append(k).Append('\n'));
        note.Append("\nKeys the game's English lacks (left out):\n");
        converted.Unknown.ToList().ForEach(k => note.Append(k).Append('\n'));
        note.Append('\n').Append(pictures.Summary).Append(" The pictures placed (textures/NAME.png), by the translation's file:\n");
        pictures.Pictures.ToList().ForEach(p => note.Append(p.File).Append('\t').Append(Runner.Mods.ModShelf.PictureKey(p.Name)).Append('\n'));
        note.Append("\nChanged pictures not placed (the game's are drawn), by file and why:\n");
        pictures.NotPlaced.ToList().ForEach(n => note.Append(n.File).Append('\t').Append(n.Why).Append('\n'));
        note.Append("\nOther files of the game's the translation changes, which the pack does not carry (neither texts it read, nor fonts, nor pictures):\n");
        pictures.OtherChanged.ToList().ForEach(f => note.Append(f).Append('\n'));
        note.Append("\nThe letter table used (correct it and convert again with --letters FILE):\n").Append(letters.Write());
        note.Append('\n').Append(Lettering).Append('\n');
        File.WriteAllText(Path.Combine(outFolder, Note), note.ToString(), new UTF8Encoding(false));
    }
}

using System.IO.Compression;
using System.Text;
using WW.Content.Text;
using WW.Host.Common.Languages;
using WW.Host.Common.Languages.PixelFonts;
using WW.Host.Common.Packs;
using WW.Localization;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The converter of keyboard-coded translations (rewrite/packaging/the project's design notes): the letter table read
/// in the translator's form, a coded text turned into its letters with its arguments and the game's codes kept, the codes the table does not name found; the
/// command over made-up game and translation files (our own coded strings) writing a usable pack without pixel fonts (its letters drawn in HD), leaving out
/// what stays English, refusing a folder of other files; a code the table leaves out guessed by its share among all the letter codes. The last test runs the Russian translation of GitHub issue #1 (third-party, never committed: <see cref="TestSettings.KeyboardTranslationFolder"/>),
/// NOT RUN without it, and says only counts and keys.
/// </summary>
// new: not in the original; tests KeyboardLetters, KeyboardTranslation and KeyboardFontLetters
public sealed class KeyboardTranslationTests : IDisposable
{
    // a made-up table: a few letters on made-up codes, one on a control code, one written code first
    private const string Table = "# made up for the tests\r\nз = p\r\nЗ = P\r\nо = j\r\nл = k\r\nт = n\r\nд = l\r\nа = f\r\nр = h\r\nб = ^\r\nЖ = \\u0017\r\nq = й\r\n";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ww-keyboard-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void TheTableIsReadInTheTranslatorsForm()
    {
        var table = KeyboardLetters.Parse(Table + "not a pair\nа = x\nж = `\nб = f\n", out var problems);
        Assert.Equal('з', table.Letters['p']);
        Assert.Equal('Ж', table.Letters['\u0017']);
        Assert.Equal('й', table.Letters['q']);          // the code first is read too
        Assert.Equal('а', table.Letters['x']);          // a letter may have two codes
        Assert.Equal('ж', table.Letters['`']);
        Assert.Equal(13, table.Letters.Count);
        Assert.Equal(["line 13: not a letter and a code (\"я = z\")", "line 16: the code f is already а"], problems);
        // written back and read again: the same table
        var again = KeyboardLetters.Parse(table.Write(), out var none);
        Assert.Empty(none);
        Assert.Equal(table.Letters.OrderBy(p => p.Key), again.Letters.OrderBy(p => p.Key));
        Assert.Contains("Ж = \\u0017\n", table.Write(), StringComparison.Ordinal);
    }

    [Fact]
    public void ADecodedTextKeepsItsArgumentsAndTheGamesCodes()
    {
        var table = KeyboardLetters.Parse(Table + "ы = s\r\nв = d\r\n", out _);
        Assert.Equal("Золото: %d %s %5d%%", table.Decode("str:1", "Pjkjnj: %d %s %5d%%"));
        Assert.Equal("дол@тал]род ~зол~", table.Decode("msg:7", "ljk@nfk]hjl ~pjk~"));
        Assert.Equal("$ зол", table.Decode("talk:3/1", "$ pjk"));    // a member's line: '$' is the name put in
        Assert.Equal("{0} зол ы", table.Decode("ww:menus.x", "{0} pjk s"));
        var unmapped = new SortedSet<char>();
        Assert.Equal("заx\u0001 до`л, (дол). дол-зол", table.Decode("str:2", "pfx\u0001 lj`k, (ljk). ljk-pjk", unmapped));
        Assert.Equal("\u0001`x", string.Concat(unmapped));    // a letter A to Z and a control code the table lacks; a sign inside a word
        Assert.Empty(KeyboardLetters.InWords("Дол, дол. (Дол) \"дол\" дол-дол 5%"));
    }

    [Fact]
    public void ALetterCodeBetweenTwoDigitsIsKeptAsWritten()
    {
        // made-up words; the table names 'x' as ч (a Russian translation's fonts draw ч on it)
        var table = KeyboardLetters.Parse(Table + "ч = x\nв = d\n", out _);
        Assert.Equal("зол 1024x768", table.Decode("str:4007", "pjk 1024x768"));
        Assert.Equal("{0} 640x480", table.Decode("ww:menus.x", "{0} 640x480"));
        // not right between two digits: read through the table as before
        Assert.Equal("8ч чв 1024 ч 768 %dч%d", table.Decode("str:1", "8x xd 1024 x 768 %dx%d"));
        Assert.Equal("ч1", table.Decode("str:1", "x1"));
        Assert.True(KeyboardLetters.BetweenDigits("1x2", 1));
        Assert.False(KeyboardLetters.BetweenDigits("1;2", 1));
        Assert.False(KeyboardLetters.BetweenDigits("x2", 0));
        Assert.False(KeyboardLetters.BetweenDigits("1x", 1));
    }

    [Fact]
    public void TheConverterWritesAPackOfTheTranslationsOwnTexts()
    {
        var (game, coded, letters) = MadeUp();
        var output = new StringWriter();
        var pack = Path.Combine(_root, "pack");
        Assert.Equal(KeyboardTranslation.Written, KeyboardTranslation.Run(coded, new FolderGameFiles(game), letters, null, pack, "ru", output));
        Assert.Contains("Converted 7 texts; 1 left in English (not in the pack); 2 with codes the table does not name (`e)", output.ToString(), StringComparison.Ordinal);
        Assert.True(Pack.Read(pack, ProductVersion.Text).Usable);
        var strings = File.ReadAllText(Path.Combine(pack, "text", "ru", "strings.ftl"));
        Assert.Contains("str-1 = Золото: { $arg0 }\n", strings, StringComparison.Ordinal);
        Assert.Contains("str-4 = батЖ\n", strings, StringComparison.Ordinal);
        Assert.DoesNotContain("str-2 ", strings, StringComparison.Ordinal);                    // left in English: not in the pack
        Assert.Contains("msg-7 = дол<br>тал<page>род ~зол~\n", File.ReadAllText(Path.Combine(pack, "text", "ru", "messages.ftl")), StringComparison.Ordinal);
        var own = File.ReadAllText(Path.Combine(pack, "text", "ru", TranslatorTemplate.OwnFile));
        Assert.Contains("ww-menus-main-continue = дал\n", own, StringComparison.Ordinal);       // translation.json's words, found beside the files
        Assert.Contains("= тар\n", File.ReadAllText(Path.Combine(pack, "text", "ru", "tooltips.ftl")), StringComparison.Ordinal);
        var note = File.ReadAllText(Path.Combine(pack, KeyboardTranslation.Note));
        Assert.Contains("str:3\te\n", note, StringComparison.Ordinal);
        Assert.Contains("str:5\t`\n", note, StringComparison.Ordinal);
        Assert.Contains("\nstr:2\n", note, StringComparison.Ordinal);
        Assert.Contains("Ж = \\u0017\n", note, StringComparison.Ordinal);
        // the typed words: a converted keyword is typed in its letters
        var texts = LanguagePack.Load("ru", "t", Directory.EnumerateFiles(pack, "*.ftl", SearchOption.AllDirectories)
            .Select(f => (Path.GetRelativePath(pack, f).Replace('\\', '/'), (Func<string>)(() => File.ReadAllText(f)))));
        Assert.Empty(texts.Problems);
        // again over its own pack: written; over a folder of other files, without --out, without a table: refused
        Assert.Equal(KeyboardTranslation.Written, KeyboardTranslation.Run(coded, new FolderGameFiles(game), letters, null, pack, "ru", new StringWriter()));
        var other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "keep.txt"), "mine");
        output = new StringWriter();
        Assert.Equal(KeyboardTranslation.Failed, KeyboardTranslation.Run(coded, new FolderGameFiles(game), letters, null, other, "ru", output));
        Assert.Contains("holds other files", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(["keep.txt"], Directory.EnumerateFiles(other).Select(Path.GetFileName));
        Assert.Equal(KeyboardTranslation.Failed, KeyboardTranslation.Run(coded, new FolderGameFiles(game), letters, null, null, "ru", new StringWriter()));
        output = new StringWriter();
        Assert.Equal(KeyboardTranslation.Failed, KeyboardTranslation.Run(coded, new FolderGameFiles(game), null, null, Path.Combine(_root, "none"), "ru", output));
        Assert.Contains("no letter table", output.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_root, "none")));
        // the game's own files as the translation: nothing of its own
        Assert.Equal(KeyboardTranslation.Failed, KeyboardTranslation.Run(game, new FolderGameFiles(game), letters, null, Path.Combine(_root, "same"), "ru", new StringWriter()));
    }

    [Fact]
    public void TheConvertedPackHasNoPixelFontsItsLettersAreDrawnInHd()
    {
        var (game, coded, letters) = MadeUp();
        // the player's dialog face and the translation's redrawn one (its 'p' a letter of its own): read for the guess only, never written
        Font(game, "D6FNT57.FNT", 13, colour: false, _ => null);
        Font(coded, "D6FNT57.FNT", 13, colour: false, c => c == 'p' ? Glyph(13, [.. Enumerable.Repeat("#.#", 13)]) : null);
        var pack = Path.Combine(_root, "pack");
        var output = new StringWriter();
        Assert.Equal(KeyboardTranslation.Written, KeyboardTranslation.Run(coded, new FolderGameFiles(game), letters, null, pack, "ru", output));
        Assert.False(Directory.Exists(Path.Combine(pack, "pixel-fonts")));
        Assert.Contains(KeyboardTranslation.Lettering, output.ToString(), StringComparison.Ordinal);
        Assert.Contains(KeyboardTranslation.Lettering, File.ReadAllText(Path.Combine(pack, KeyboardTranslation.Note)), StringComparison.Ordinal);
        Assert.DoesNotContain("pixel-fonts", Pack.Read(pack, ProductVersion.Text).Manifest!.Capabilities);
    }

    [Fact]
    public void ACodeTheTableLeavesOutIsWeighedAmongAllTheLetterCodes()
    {
        // a made-up face of 7 rows; the translation's redraws only '}', as our Ъ in that face; the table names every Russian letter but Ъ and ё (on A to Z, a
        // to z and signs, drawing nothing here)
        var (game, coded) = (Path.Combine(_root, "game"), Path.Combine(_root, "coded"));
        Font(game, "D6FNT03.FNT", 7, colour: false, _ => null);
        var hard = PixelFontBuilder.Russian(GameFontFace.Read(new FolderGameFiles(game), "D6FNT03.FNT", out _)!)['Ъ'];
        Font(coded, "D6FNT03.FNT", 7, colour: false, c => c == '}' ? hard : new PixelGlyph(0, 7));
        var codes = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789#!";
        var named = KeyboardFontLetters.Russian.Where(l => l is not ('Ъ' or 'ё')).ToList();
        var known = named.Select((l, i) => (Code: codes[i], Letter: l)).ToDictionary(p => p.Code, p => p.Letter);
        // the translation's texts: the table's codes a million times (capitals hardly ever), '}' once; so '}' is rare among the letter codes (a Ъ), while
        // alone among the codes the table leaves out it would be every letter drawn, and Ъ (a capital, far rarer than ё) be costed most
        var uses = new Dictionary<char, int> { ['a'] = 1_000_000, ['A'] = 10, ['}'] = 1 };
        var guessed = KeyboardFontLetters.Read(new FolderGameFiles(coded), new FolderGameFiles(game), known, uses)!;
        Assert.Equal('Ъ', Assert.Single(guessed, p => p.Key == '}').Value);
    }

    [Fact]
    public void AGlyphIsMostAlikeItself()
    {
        var bar = Glyph(8, "..#.", "..#.", "..#.", "..#.", "..#.", "..#.", "....", "....");
        var box = Glyph(8, "####", "#..#", "#..#", "#..#", "#..#", "####", "....", "....");
        var low = Glyph(8, "....", "....", "####", "#..#", "#..#", "####", "....", "....");
        var rows = (0, 5);
        Assert.Equal(1, KeyboardFontLetters.Likeness(box, rows, box, rows), 6);
        Assert.True(KeyboardFontLetters.Likeness(box, rows, bar, rows) < KeyboardFontLetters.Likeness(box, rows, box, rows));
        Assert.True(KeyboardFontLetters.Likeness(box, rows, low, rows) < 1);     // the same shape lower in the font's rows: a small letter
        Assert.True(KeyboardFontLetters.Likeness(new PixelGlyph(4, 8), rows, box, rows) < 0);
        Assert.Null(KeyboardFontLetters.Read(new FolderGameFiles(_root), new FolderGameFiles(_root)));
    }

    [Fact]
    public void CodesAndLettersArePairedForTheMostLikenessInAll()
    {
        // taken most alike first, row 0 would take column 0 (0.9) and leave row 1 its 0.1; together 0.8 + 0.8 is more
        double[,] score = { { 0.9, 0.8, 0.0 }, { 0.85, 0.1, 0.0 } };
        Assert.Equal([(0, 1), (1, 0)], KeyboardFontLetters.Paired(score));
        Assert.Equal([(0, 2), (1, 0), (2, 1)], KeyboardFontLetters.Paired(new double[,] { { 0, 0, 5 }, { 4, 1, 1 }, { 3, 4, 1 } }));
        Assert.Throws<ArgumentException>(() => KeyboardFontLetters.Paired(new double[2, 1]));
    }

    [Fact]
    public void ALetterFarRarerThanItsCodeIsCosted()
    {
        // made-up counts of a coding: 'j' a tenth of the letters, '^' two in a hundred, capitals one in ten of A to Z
        var uses = KeyboardFontLetters.Uses([("str:1", new string('j', 100) + new string('^', 20) + new string('q', 790) + new string('Q', 90))]);
        Assert.Equal(100, uses['j']);
        var rarity = KeyboardFontLetters.Rarity(['j', '^', 'q', 'Q'], uses);
        Assert.Equal(0, rarity('j', 'о'));
        Assert.Equal(0, rarity('j', 'е'));
        Assert.Equal(0, rarity('^', 'б'));
        Assert.True(rarity('^', 'Ё') > 3);
        Assert.True(rarity('^', 'ё') > rarity('^', 'Б'));
        Assert.Equal(0, KeyboardFontLetters.Rarity(['j'], new Dictionary<char, int>())('j', 'ё'));
    }

    [Fact]
    public void TheRussianTranslationOfIssue1Converts()
    {
        var game = TestSettings.ExistingGameFolder();
        if (game is null || TestSettings.KeyboardTranslationFolder(game) is not { } input)
        {
            Console.WriteLine("NOT RUN: TheRussianTranslationOfIssue1Converts needs the game folder and issue #1's translation");
            return;
        }
        var folder = Path.Combine(_root, "ru");
        ZipFile.ExtractToDirectory(Path.Combine(input, "W.W_RU.zip"), folder);
        var (files, translation) = (new FolderGameFiles(game), new DirectoryGameFiles(folder));
        var table = KeyboardLetters.Parse(File.ReadAllText(Path.Combine(input, "Comparisons2.txt")), out var problems);
        Assert.Empty(problems);
        var converted = KeyboardTranslation.Convert(translation, files, table, null, _ => { });
        Console.WriteLine(KeyboardTranslation.Summary(converted));
        Assert.True(converted.Texts.Count > 14000, $"{converted.Texts.Count} texts");
        Assert.Empty(converted.Unknown);
        // the table leaves out three codes the translation also writes letters with, inside words
        Assert.Subset(new HashSet<char> { '`', '\\', '}' },converted.Unmapped.Values.SelectMany(c => c).ToHashSet());
        // the graphics list's sizes keep their 'x' between the digits (not the letter its fonts drew there)
        Assert.Contains(converted.Texts, t => t.Text.Contains("1024x768", StringComparison.Ordinal));
        Assert.DoesNotContain(converted.Texts, t => Enumerable.Range(1, Math.Max(0, t.Text.Length - 2))
            .Any(i => char.IsAsciiDigit(t.Text[i - 1]) && t.Text[i] > '~' && char.IsAsciiDigit(t.Text[i + 1])));
        // the table guessed from its fonts and its texts' letter counts: every letter of the translator's (without the counts: е and о swapped, б as Ё)
        var english = GameTexts.Read(files).ToDictionary(t => t.Key, t => t.English, StringComparer.Ordinal);
        var uses = KeyboardFontLetters.Uses(GameTexts.Read(translation).Where(t => english.GetValueOrDefault(t.Key) != t.English).Select(t => (t.Key, t.English)));
        var guessed = KeyboardFontLetters.Read(translation, files, uses: uses)!;
        var agreed = table.Letters.Count(p => guessed.GetValueOrDefault(p.Key) == p.Value);
        Console.WriteLine($"the fonts' guess agrees on {agreed} of {table.Letters.Count} codes");
        Assert.Equal(table.Letters.Count, agreed);
        // so its words come out as the table's: common words counted in both
        var byGuess = KeyboardTranslation.Convert(translation, files, new KeyboardLetters(guessed), null, _ => { });
        foreach (var word in new[] { "что", "это", "был" })
        {
            static int Count(KeyboardTranslation.Converted c, string w) =>
                c.Texts.Sum(t => t.Text.Split([' ', ',', '.', '!', '?', '@'], StringSplitOptions.RemoveEmptyEntries).Count(x => x == w));
            Assert.True(Count(converted, word) > 0, word);
            Assert.Equal(Count(converted, word), Count(byGuess, word));
        }
        // the command writes a usable pack
        var output = new StringWriter();
        Assert.Equal(KeyboardTranslation.Written, KeyboardTranslation.Run(folder, files, Path.Combine(input, "Comparisons2.txt"), null, Path.Combine(_root, "pack"), "ru", output));
    }

    // a made-up game (its string table and messages) and a translation of it in our own made-up coding, with a translation.json; the table's file
    private (string Game, string Coded, string Letters) MadeUp()
    {
        var game = Path.Combine(_root, "game");
        var coded = Path.Combine(_root, "coded");
        Write(game, (1, "Gold: %d"), (2, "Hello"), (3, "%s hits"), (4, "Bread"), (5, "Door"));
        Write(coded, (1, "Pjkjnj: %d"), (2, "Hello"), (3, "%s ejl"), (4, "^fn\u0017"), (5, "lj`h"));
        Messages(game, (7, "One@Two]Three ~gold~"));
        Messages(coded, (7, "ljk@nfk]hjl ~pjk~"));
        File.WriteAllText(Path.Combine(coded, "translation.json"), "{ \"menus\": { \"main.continue\": \"lfk\" }, \"tooltips\": { \"*\": { \"StepMember:0\": \"nfh\" } } }");
        var letters = Path.Combine(_root, "table.txt");
        File.WriteAllText(letters, Table, Encoding.UTF8);
        return (game, coded, letters);
    }

    // D6STRING.DAT: a count, (number, offset) pairs, the zero-ended texts
    private static void Write(string folder, params (int Id, string Text)[] texts)
    {
        Directory.CreateDirectory(folder);
        var bytes = new List<byte>(BitConverter.GetBytes(texts.Length));
        var at = 4 + (8 * texts.Length);
        var body = new List<byte>();
        foreach (var (id, text) in texts)
        {
            bytes.AddRange(BitConverter.GetBytes(id));
            bytes.AddRange(BitConverter.GetBytes(at + body.Count));
            body.AddRange(Encoding.Latin1.GetBytes(text));
            body.Add(0);
        }
        File.WriteAllBytes(Path.Combine(folder, TextReaders.StringFile), [.. bytes, .. body]);
    }

    // TEXTPAK.000: a count, (number, offset, size) heads, the zero-ended texts
    private static void Messages(string folder, params (int Number, string Text)[] texts)
    {
        var bytes = new List<byte>(BitConverter.GetBytes(texts.Length));
        var at = 4 + (12 * texts.Length);
        var body = new List<byte>();
        foreach (var (number, text) in texts)
        {
            var raw = Encoding.Latin1.GetBytes(text + "\0");
            bytes.AddRange(BitConverter.GetBytes(number));
            bytes.AddRange(BitConverter.GetBytes(at + body.Count));
            bytes.AddRange(BitConverter.GetBytes(raw.Length));
            body.AddRange(raw);
        }
        File.WriteAllBytes(Path.Combine(folder, TextReaders.MessageFile), [.. bytes, .. body]);
    }

    // a made-up font file (D6FNTnn.FNT: the 14-byte header, then 128 glyphs of a 16-bit width and height rows of bytes): each code a box of the given height,
    // but those the function gives; a colour font's letters in colour 7
    private static void Font(string folder, string file, int height, bool colour, Func<char, PixelGlyph?> glyph)
    {
        Directory.CreateDirectory(folder);
        const int Widest = 10;
        var size = 2 + (Widest * height);
        var bytes = new byte[14 + (128 * size)];
        BitConverter.GetBytes((short)Widest).CopyTo(bytes, 0);
        BitConverter.GetBytes((short)height).CopyTo(bytes, 2);
        BitConverter.GetBytes((short)(colour ? 1 : 0)).CopyTo(bytes, 4);
        BitConverter.GetBytes((short)size).CopyTo(bytes, 12);
        for (var c = 0; c < 128; c++)
        {
            var g = glyph((char)c) ?? (c == ' ' ? new PixelGlyph(3, height) : Glyph(height, [.. Enumerable.Range(0, height).Select(y => y >= 1 && y <= height - 3 ? "###." : "....")]));
            BitConverter.GetBytes((short)g.Width).CopyTo(bytes, 14 + (c * size));
            for (var i = 0; i < g.Pixels.Length; i++)
            {
                bytes[14 + (c * size) + 2 + i] = colour && g.Pixels[i] != 0 ? (byte)7 : g.Pixels[i];
            }
        }
        File.WriteAllBytes(Path.Combine(folder, file), bytes);
    }

    // a glyph of rows of '#' (1) and '.' (0)
    private static PixelGlyph Glyph(int height, params string[] rows) =>
        new(rows[0].Length, height, [.. rows.SelectMany(r => r.Select(c => c == '#' ? (byte)1 : (byte)0))]);
}

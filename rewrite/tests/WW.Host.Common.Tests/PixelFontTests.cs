using System.Text;
using WW.Content.Text;
using WW.Host.Common.Languages;
using WW.Host.Common.Languages.PixelFonts;
using WW.Host.Common.Packs;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The font builder (rewrite/packaging/the project's design notes) over the player's own game fonts: every face the game draws
/// its text in built for Latin-1 and Latin Extended-A accents, and never for Greek or Cyrillic (drawn in HD: refused with a sentence, an earlier pack's such
/// letters not read); Latin samples drawn in every face in the original's lettering without a missing glyph (no '?', no line falling back to HD); the built
/// fonts written into a pack, read back byte for byte and passing the pack check; the game's own fonts unchanged without a pack, and their own glyphs
/// unchanged with one. <c>WW_WRITE_FONT_RENDERS=DIR</c> writes each face's samples as PNG files.
/// </summary>
// new: not in the original; the 1.1 pixel fonts
public sealed class PixelFontTests
{
    // the letters each face must draw once built
    private static readonly string Latin1 = string.Concat(Enumerable.Range(0xC0, 0x40).Select(c => (char)c).Where(c => c is not ('×' or '÷')));
    private static readonly string LatinExtendedA = string.Concat(Enumerable.Range(0x100, 0x80).Select(c => (char)c));
    // Romanian (comma below, not the cedilla) and the archaic ĸ ŉ ſ
    private const string LastLetters = "șțȘȚĸŉſ";

    private static readonly string[] Samples =
    [
        "Ça fera dix-huit écus, dit l'aubergiste. Œuvre « déjà » vue ? Bâtir, maïs, Noël.",
        "Zażółć gęślą jaźń. Příliš žluťoučký kůň úpěl ďábelské ódy. Árvíztűrő tükörfúrógép. ¿Qué? ¡Sí! Straße.",
    ];

    [Fact]
    public void EveryFaceIsBuiltForLatinAccentsAndNeverForGreekOrCyrillic()
    {
        if (Game(out var files) is not { } game)
        {
            return;
        }
        Assert.Equal(14, PixelFontPack.Faces().Count);
        foreach (var face in PixelFontPack.Faces())
        {
            var built = PixelFontBuilder.Build(Font(game, face));
            var lacking = string.Concat((Latin1 + LatinExtendedA + LastLetters).Where(c => !built.ContainsKey(c)));
            Assert.True(lacking.Length == 0, $"{face} lacks {lacking}");
            Assert.DoesNotContain(built.Keys, c => c < PixelFontBuilder.FirstBuilt || PixelFontBuilder.DrawnInHd(c));
            Assert.All(built, g => Assert.True(g.Value.Height == Font(game, face).Height && g.Value.Pixels.Any(b => b != 0) || g.Key == ' ', $"{face} {g.Key}"));
            // the Russian letters the converter's guess compares with are drawn in every face (and kept out of the build)
            var russian = PixelFontBuilder.Russian(Font(game, face));
            Assert.Equal(KeyboardFontLetters.Russian.Order(), russian.Keys.Order());
        }
        _ = files;
    }

    [Fact]
    public void LatinSamplesAreDrawnInEveryFaceWithoutAMissingGlyph()
    {
        if (Game(out var files) is not { } game)
        {
            return;
        }
        var pack = MakePack("fr", "ww-book-row-brightness = Luminosité");
        try
        {
            var overlay = LanguageOverlay.Load(Pack.Read(pack, ProductVersion.Text), files, _ => { })!;
            Assert.False(overlay.NeedsHd);
            Assert.Equal(PixelFontPack.Faces().Count, overlay.Glyphs.Count);
            var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(files) { AddedGlyphs = overlay.Glyphs }) { Report = false };
            var writer = new SkinWriter(pictures) { Mode = TextMode.Original, Language = overlay, Written = [] };
            var canvas = new FramebufferCanvas(new Framebuffer(UiPlacement.ScreenWidth, UiPlacement.ScreenHeight));
            var place = new UiPlacement(UiPlacement.ScreenWidth, UiPlacement.ScreenHeight, 1, UiScaling.Sharp, []);
            foreach (var key in Skin.Classic.Fonts.Keys.Order(StringComparer.Ordinal))
            {
                var font = pictures.Font(key)!;
                foreach (var sample in Samples)
                {
                    var missing = string.Concat(sample.Where(c => !font.Has(c)).Distinct());
                    Assert.True(missing.Length == 0, $"{key} lacks {missing}");
                    writer.Written.Clear();
                    writer.Line(canvas, place, font, sample, 4, 4, (255, 255, 255));
                    var line = Assert.Single(writer.Written);
                    Assert.Empty(line.Runs);                          // the original's lettering: no HD run
                    Assert.Equal(sample, line.Shown);
                }
            }
            WriteRenders(files);
            WriteLastLetters(files);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
        _ = game;
    }

    [Fact]
    public void ALineHoldingALetterThePixelFontsLackIsDrawnInHd()
    {
        if (Game(out var files) is not { } _)
        {
            return;
        }
        var pack = MakePack("ru", "ww-book-row-brightness = Яркость");
        try
        {
            var overlay = LanguageOverlay.Load(Pack.Read(pack, ProductVersion.Text), files, _ => { })!;
            Assert.False(overlay.NeedsHd);
            Assert.Contains('Я', overlay.Unbuilt);
            Assert.Contains("drawn in HD", overlay.HdReason, StringComparison.Ordinal);
            var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(files) { AddedGlyphs = overlay.Glyphs }) { Report = false };
            var writer = new SkinWriter(pictures) { Mode = TextMode.Original, Language = overlay, Written = [] };
            var canvas = new FramebufferCanvas(new Framebuffer(UiPlacement.ScreenWidth, UiPlacement.ScreenHeight));
            var place = new UiPlacement(UiPlacement.ScreenWidth, UiPlacement.ScreenHeight, 1, UiScaling.Sharp, []);
            var font = pictures.Font("dialog");
            writer.Line(canvas, place, font, "Déjà vu", 4, 4, (255, 255, 255));
            writer.Line(canvas, place, font, "Яркость", 4, 30, (255, 255, 255));
            Assert.Empty(writer.Written[0].Runs);                 // its letters built: the original's lettering
            Assert.NotEmpty(writer.Written[1].Runs);              // Cyrillic is never built: HD for that line
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    [Fact]
    public void TheBuiltFontsRoundTripThroughThePackAndItsCheck()
    {
        if (Game(out var files) is not { } game)
        {
            return;
        }
        var pack = MakePack("fr", "ww-book-row-brightness = Luminosité");
        try
        {
            var packFiles = PackFiles.Open(pack, out _)!;
            var read = PixelFontFile.ReadAll(packFiles, line => Assert.Fail(line));
            Assert.Equal(PixelFontPack.Faces().Count, read.Count);
            foreach (var font in read)
            {
                var built = PixelFontBuilder.Build(Font(game, font.FontFile));
                Assert.Equal(built.Keys.Order(), font.Glyphs.Keys.Order());
                Assert.All(built, g => Assert.Equal(g.Value.Pixels, font.Glyphs[g.Key].Pixels));
            }
            var parsed = Pack.Read(pack, ProductVersion.Text);
            Assert.Contains("pixel-fonts", parsed.Manifest!.Capabilities);
            Assert.Empty(parsed.Problems);
            var output = new StringWriter();
            var code = LanguageTools.Check(pack, files, ProductVersion.Text, output);
            Assert.True(code == PackCheck.Clean, output.ToString());
            Assert.Contains("(1 translated, ", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    [Fact]
    public void ThePackCheckSaysWhatIsWrongWithAPixelFont()
    {
        if (Game(out var files) is not { } _)
        {
            return;
        }
        var pack = MakePack("fr", "ww-book-row-brightness = Luminosité");
        try
        {
            var json = Path.Combine(pack, "pixel-fonts", "D6FNT57.json");
            File.WriteAllText(json, File.ReadAllText(json).Replace("\"height\":13", "\"height\":12", StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(pack, "pixel-fonts", "D6FNT03.json"), "{ \"format\": 2 }");
            File.WriteAllBytes(Path.Combine(pack, "pixel-fonts", "stray.png"), [1, 2, 3]);
            var output = new StringWriter();
            LanguageTools.Check(pack, files, ProductVersion.Text, output);
            var said = output.ToString();
            Assert.Contains("made for pixel font format 2; this version reads format 1", said, StringComparison.Ordinal);
            Assert.Contains("pixel-fonts/stray.png is no pixel font's picture", said, StringComparison.Ordinal);
            Assert.Contains("made for a font of 12 rows, but the game's D6FNT57.FNT has 13", said, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    [Fact]
    public void TheGamesOwnFontsAreUnchangedWithoutAPackAndTheirGlyphsWithOne()
    {
        if (Game(out var files) is not { } game)
        {
            return;
        }
        var built = PixelFontPack.Faces().ToDictionary(f => f, f => PixelFontBuilder.Build(Font(game, f)), StringComparer.OrdinalIgnoreCase);
        var (plain, none, with) = (new InterfaceAssets(files), new InterfaceAssets(files) { AddedGlyphs = new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>>() },
            new InterfaceAssets(files) { AddedGlyphs = built });
        foreach (var source in Skin.Classic.Fonts.Values)
        {
            var palette = source.Palette.Length > 0 ? source.Palette : null;
            var (a, b, c) = (plain.Font(source.File, palette)!, none.Font(source.File, palette)!, with.Font(source.File, palette)!);
            Assert.Equal(a.Picture.Rgba, b.Picture.Rgba);
            Assert.Equal(a.Left, b.Left);
            Assert.Equal(GameFont.OwnGlyphs, a.Widths.Count);
            Assert.Equal(a.Left, c.Left.Take(GameFont.OwnGlyphs));
            Assert.Equal(a.Widths, c.Widths.Take(GameFont.OwnGlyphs));
            for (var y = 0; y < a.Height; y++)
            {
                Assert.Equal(a.Picture.Rgba.AsSpan(y * a.Picture.Width * 4, a.Picture.Width * 4).ToArray(),
                    c.Picture.Rgba.AsSpan(y * c.Picture.Width * 4, a.Picture.Width * 4).ToArray());
            }
            Assert.Equal('?', a.Glyph('é'));
            Assert.Equal('é', c.Glyph('é'));
            Assert.Equal(a.Width("Wizards & Warriors"), c.Width("Wizards & Warriors"));
        }
        var own = FontGlyphReader.Read(File.ReadAllBytes(Path.Combine(game, "D6FNT57.FNT")), "D6FNT57.FNT");
        Assert.Same(own, own.With(new Dictionary<char, FontGlyph>(), out _));
    }

    [Fact]
    public void AnEarlierPacksPixelFontsWithGreekOrCyrillicAreNotReadAndThePackCheckSaysSo()
    {
        // a made-up pack of an earlier version: one pixel font holds é and Cyrillic Ж, another é alone; the pack is drawn as without pixel fonts (all HD)
        var pack = Path.Combine(Path.GetTempPath(), "ww-pixel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(pack, "text", "ru"));
        try
        {
            File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "language": "ru", "name": "Test ru", "capabilities": ["text", "pixel-fonts"] }""", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(pack, "text", "ru", "ww.ftl"), "ww-book-row-brightness = Яркость\n", new UTF8Encoding(false));
            var glyph = new PixelGlyph(2, 3, [1, 1, 1, 0, 1, 1]);
            PixelFontFile.Write(pack, "D6FNT57.FNT", 3, new Dictionary<char, PixelGlyph> { ['é'] = glyph, ['Ж'] = glyph, ['Ω'] = glyph });
            PixelFontFile.Write(pack, "D6FNT03.FNT", 3, new Dictionary<char, PixelGlyph> { ['é'] = glyph });
            var said = new List<string>();
            Assert.Empty(PixelFontFile.ReadAll(PackFiles.Open(pack, out _)!, said.Add));
            Assert.Contains("holds Greek or Cyrillic letters", Assert.Single(said), StringComparison.Ordinal);
            if (TestSettings.GameFolder() is { } game && File.Exists(Path.Combine(game, "D6FNT57.FNT")))
            {
                // over the game's texts: no pixel fonts, the whole text in HD (as the pack without its pixel-fonts/)
                var overlay = LanguageOverlay.Load(Pack.Read(pack, ProductVersion.Text), new DirectoryGameFiles(game), _ => { })!;
                Assert.Empty(overlay.Glyphs);
                Assert.True(overlay.NeedsHd);
            }
            var problem = Assert.Single(Pack.Read(pack, ProductVersion.Text).Problems, p => p.Text.Contains("Greek or Cyrillic", StringComparison.Ordinal));
            Assert.False(problem.Refuses);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    [Fact]
    public void ChineseJapaneseAndKoreanAreRefusedWithASentence()
    {
        var pack = Path.Combine(Path.GetTempPath(), "ww-pixel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(pack, "text", "ja"));
        try
        {
            File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "language": "ja", "name": "日本語" }""", Encoding.UTF8);
            File.WriteAllText(Path.Combine(pack, "text", "ja", "ww.ftl"), "ww-book-row-brightness = 明るさ\n", Encoding.UTF8);
            var output = new StringWriter();
            Assert.Equal(PackCheck.Refused, PixelFontPack.Run(pack, new FolderGameFiles(pack), null, output));
            Assert.Contains(PixelFontPack.CjkRefusal, output.ToString(), StringComparison.Ordinal);
            Assert.False(Directory.Exists(Path.Combine(pack, "pixel-fonts")));
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
        Assert.True(PixelFontPack.IsCjk("zh-Hant"));
        Assert.Equal(PixelFontPack.CjkRefusal, PixelFontPack.Refusal("ko"));
        Assert.Equal(PixelFontPack.HdScriptsRefusal, PixelFontPack.Refusal("uk"));
        Assert.Equal(PixelFontPack.HdScriptsRefusal, PixelFontPack.Refusal("el"));
        Assert.Null(PixelFontPack.Refusal("pt-BR"));
    }

    [Fact]
    public void GreekAndCyrillicAreRefusedWithASentenceAndLatinStillBuilt()
    {
        var pack = Path.Combine(Path.GetTempPath(), "ww-pixel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(pack, "text", "ru"));
        try
        {
            File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "language": "ru", "name": "Test ru" }""", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(pack, "text", "ru", "ww.ftl"), "ww-book-row-brightness = Яркость\n", new UTF8Encoding(false));
            // by the pack's language, and by --scripts naming only Cyrillic: the sentence, nothing built
            foreach (var scripts in new[] { null, "cyrillic" })
            {
                var output = new StringWriter();
                Assert.Equal(PackCheck.Refused, PixelFontPack.Run(pack, new FolderGameFiles(pack), scripts, output));
                Assert.Contains(PixelFontPack.HdScriptsRefusal, output.ToString(), StringComparison.Ordinal);
                Assert.False(Directory.Exists(Path.Combine(pack, "pixel-fonts")));
            }
            var unknown = new StringWriter();
            Assert.Equal(PackCheck.Refused, PixelFontPack.Run(pack, new FolderGameFiles(pack), "latin,klingon", unknown));
            Assert.Contains("klingon", unknown.ToString(), StringComparison.Ordinal);
            // Latin asked with Greek: the sentence, and the Latin part built
            if (TestSettings.GameFolder() is { } game && File.Exists(Path.Combine(game, "D6FNT57.FNT")))
            {
                var output = new StringWriter();
                Assert.Equal(PackCheck.Clean, PixelFontPack.Run(pack, new DirectoryGameFiles(game), "latin,greek", output));
                Assert.Contains(PixelFontPack.HdScriptsRefusal, output.ToString(), StringComparison.Ordinal);
                var fonts = PixelFontFile.ReadAll(PackFiles.Open(pack, out _)!, line => Assert.Fail(line));
                Assert.Equal(PixelFontPack.Faces().Count, fonts.Count);
                Assert.All(fonts, f => Assert.True(f.Glyphs.ContainsKey('é') && !f.Glyphs.Keys.Any(PixelFontBuilder.DrawnInHd), f.FontFile));
            }
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    // the game folder of the tests, or null (the test not run)
    private static string? Game(out DirectoryGameFiles files)
    {
        var game = TestSettings.GameFolder();
        files = new DirectoryGameFiles(game ?? ".");
        if (game is null || !File.Exists(Path.Combine(game, "D6FNT57.FNT")))
        {
            TestSettings.NotRun("NOT RUN: the font builder's tests need WW_GAME_DIR (the game's D6FNT fonts)");
            return null;
        }
        return game;
    }

    // a game font as the builder reads it
    private static GameFontFace Font(string game, string face) => GameFontFace.Read(new DirectoryGameFiles(game), face, out _)!;

    // a language pack in a temporary folder: its manifest (Darklands' shape), one text, its pixel fonts built from the game's
    private static string MakePack(string language, string ftl)
    {
        var pack = Path.Combine(Path.GetTempPath(), "ww-pixel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(pack, "text", language));
        File.WriteAllText(Path.Combine(pack, "pack.json"), $$"""{ "language": "{{language}}", "name": "Test {{language}}", "author": "tests" }""", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(pack, "text", language, "ww.ftl"), ftl + "\n", new UTF8Encoding(false));
        var made = PixelFontPack.Make(new DirectoryGameFiles(TestSettings.GameFolder()!), pack, _ => { });
        Assert.Equal(PixelFontPack.Faces().Count, made.Count);
        return pack;
    }

    [Fact]
    public void TheRomanianCommaIsNotTheCedillaAndTheLastLettersDrawInk()
    {
        if (Game(out var files) is not { } game)
        {
            return;
        }
        var differing = 0;
        foreach (var face in PixelFontPack.Faces())
        {
            var built = PixelFontBuilder.Build(Font(game, face));
            // the smallest faces have one row for a mark below, the same for both; the others draw a comma, not the cedilla's hook
            differing += built['ş'].Pixels.SequenceEqual(built['ș'].Pixels) ? 0 : 1;
            Assert.All(LastLetters, c => Assert.Contains(built[c].Pixels, b => b != 0));
        }
        Assert.True(differing >= 8, $"the comma differs from the cedilla in {differing} faces");
        _ = files;
    }

    // WW_WRITE_FONT_RENDERS=DIR: each face's new letters (Romanian and ĸ ŉ ſ, with s t n k for comparison) as Last-<face>.png
    private static void WriteLastLetters(IGameFiles files)
    {
        if (Environment.GetEnvironmentVariable("WW_WRITE_FONT_RENDERS") is not { Length: > 0 } folder)
        {
            return;
        }
        var all = PixelFontPack.Faces().ToDictionary(f => f,
            f => PixelFontBuilder.Build(GameFontFace.Read(files, f, out _)!), StringComparer.OrdinalIgnoreCase);
        var assets = new InterfaceAssets(files) { AddedGlyphs = all };
        foreach (var (key, source) in Skin.Classic.Fonts.OrderBy(f => f.Key, StringComparer.Ordinal).DistinctBy(f => f.Value.File.ToUpperInvariant()))
        {
            var font = assets.Font(source.File, source.Palette.Length > 0 ? source.Palette : null)!;
            File.WriteAllBytes(Path.Combine(folder, $"Last-{Path.GetFileNameWithoutExtension(source.File)}-{key}.png"), GlyphChart.Line(font, "Șș Țț şţ ĸ ŉ ſ sknf ȘȚ ŞŢ", 4));
        }
    }

    // WW_WRITE_FONT_RENDERS=DIR: every face's samples as the game draws them (four times their pixels), for judging the letters
    private static void WriteRenders(IGameFiles files)
    {
        if (Environment.GetEnvironmentVariable("WW_WRITE_FONT_RENDERS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        var all = PixelFontPack.Faces().ToDictionary(f => f,
            f => PixelFontBuilder.Build(GameFontFace.Read(files, f, out _)!), StringComparer.OrdinalIgnoreCase);
        var assets = new InterfaceAssets(files) { AddedGlyphs = all };
        foreach (var (key, source) in Skin.Classic.Fonts.OrderBy(f => f.Key, StringComparer.Ordinal).DistinctBy(f => f.Value.File.ToUpperInvariant()))
        {
            var font = assets.Font(source.File, source.Palette.Length > 0 ? source.Palette : null)!;
            for (var i = 0; i < Samples.Length; i++)
            {
                File.WriteAllBytes(Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(source.File)}-{key}-{i}.png"), GlyphChart.Line(font, Samples[i], 3));
            }
        }
    }
}

using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>
/// A language pack's text wider than its box is drawn narrowed to the box, whole, in every lettering (rewrite/packaging/the project's design notes, the pack
/// check's width warning): the sheet's second header line (the race, sex and alignment line, a box of 200 pixels) in a made-up translation over made-up
/// glyphs stays inside its box in the original's lettering (the pack's pixel fonts), the smoothed one and HD, at the original's size and a scaled window,
/// left, centred and right; the game's English is drawn as before, with a pack or without (cut or running on as the original draws it); the Workshop's
/// preview narrows a line as the game does. No game file is read.
/// </summary>
// new: no original counterpart; the 1.1 language packs' fit
public sealed class PackTextFitTests
{
    // a made-up text of the game's shape and its made-up translation, 31 letters of 8 pixels: 248 pixels in a box of 200
    private const string English = "Gnome Lady - Calm";
    private const string Translated = "Жыщжю Чщыжюшчы - Щжыюшчжыщюжшыч";
    // a made-up English text wider than the box (39 letters, 312 pixels) the pack does not translate
    private const string LongEnglish = "Gnome Lady Of The Northern Hills - Calm";

    // the sheet's second header line's box (classic-skin-ui2.json, sheet.line2: x 167, y 18, 200 x 14)
    private static readonly (int Left, int Top, int Right, int Bottom) Box = (167, 18, 366, 31);

    // the font the box's label names, and its file in the skin (the made-up font is served under that name)
    private const string FontKey = "caption";

    [Fact]
    public void APacksLineWiderThanItsBoxIsNarrowedIntoItInEveryLettering()
    {
        foreach (var mode in new[] { TextMode.Original, TextMode.HdOriginal, TextMode.Hd })
        {
            foreach (var scale in new[] { 1, 3 })
            {
                foreach (var align in new[] { "Left", "Centre", "Right" })
                {
                    var at = $"{mode} x{scale} {align}";
                    var (writer, canvas, picture, place) = Writer(mode, scale, WithPack());
                    writer.Text(canvas, place, Style(align), English, Box);
                    var line = Assert.Single(writer.Written!);
                    Assert.Equal(Translated, line.Shown, ignoreCase: true);               // whole, never cut (HD: in capitals, as the made-up font has no small letters)
                    var (left, right) = Ink(picture);
                    var (x0, _, x1, _) = place.ToCanvas(Box.Left, Box.Top, Box.Right + 1, Box.Bottom + 1);
                    // inside the box (HD's edge and drop shadow may reach one of the original's pixels past the letters); and filling it, not cut short
                    var edge = mode == TextMode.Original ? 0 : scale;
                    Assert.True(left >= x0 - edge && right <= x1 + edge, $"{at}: ink {left}..{right} outside the box {x0}..{x1}");
                    Assert.True(right - left >= (x1 - x0) * 0.85f, $"{at}: ink {left}..{right} fills too little of the box {x0}..{x1}");
                }
            }
        }
    }

    /// <summary>Our own words in the pack's (a menu row's name with its restart mark) are fitted to their box as the game's texts are.</summary>
    [Fact]
    public void OurOwnWordsInThePacksAreNarrowedIntoTheirBoxToo()
    {
        var language = WithPack();
        language.Said(Translated);
        var (writer, canvas, picture, place) = Writer(TextMode.Original, 2, language);
        writer.Text(canvas, place, Style("Left"), Translated + " *", Box);
        Assert.Equal(Translated + " *", Assert.Single(writer.Written!).Shown);
        var (_, right) = Ink(picture);
        Assert.True(right <= place.ToCanvas(Box.Right + 1, Box.Top).X, $"ink to {right}");
    }

    [Fact]
    public void TheEnglishIsDrawnAsBeforeWithAPackOrWithout()
    {
        foreach (var mode in new[] { TextMode.Original, TextMode.HdOriginal, TextMode.Hd })
        {
            foreach (var align in new[] { "Left", "Centre" })
            {
                var (plain, plainCanvas, plainPicture, place) = Writer(mode, 2, null);
                var (packed, packedCanvas, packedPicture, _) = Writer(mode, 2, WithPack());
                plain.Text(plainCanvas, place, Style(align), LongEnglish, Box);
                packed.Text(packedCanvas, place, Style(align), LongEnglish, Box);
                Assert.Equal(plainPicture.Rgba, packedPicture.Rgba);       // a text the pack does not translate: the same bytes
                if (mode == TextMode.Original)
                {
                    // the original's drawing: a left line runs on past its box, a centred one is cut a letter at a time
                    var line = Assert.Single(plain.Written!);
                    if (align == "Left")
                    {
                        Assert.Equal(LongEnglish, line.Shown);
                        Assert.Equal(LongEnglish.Length * Advance * 2, line.Rect.X1 - line.Rect.X0);
                    }
                    else
                    {
                        Assert.True(line.Shown.Length < LongEnglish.Length && LongEnglish.StartsWith(line.Shown, StringComparison.Ordinal), line.Shown);
                    }
                }
            }
        }
    }

    /// <summary>
    /// v18h: a tight style's centred line too wide for its box (the main menu's MULTI-PLAYER CONNECT, 217 pixels of the original's font on a 206-pixel
    /// button) is set with its glyphs closer, down to touching, in the original's lettering and the smoothed one, and narrowed when still too wide: whole,
    /// inside its box; the same line without the style is cut as before, and a line that fits is drawn as before.
    /// </summary>
    [Fact]
    public void ATightLineTooWideIsSetCloserNotCut()
    {
        const string Closer = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";   // 26 letters: 208 pixels at the font's spacing, 182 touching, in a box of 200
        var tight = Style("Centre") with { Tight = true };
        foreach (var mode in new[] { TextMode.Original, TextMode.HdOriginal })
        {
            foreach (var text in new[] { Closer, LongEnglish })
            {
                var (writer, canvas, picture, place) = Writer(mode, 2, null);
                writer.Text(canvas, place, tight, text, Box);
                var line = Assert.Single(writer.Written!);
                Assert.Equal(text, line.Shown);
                var (left, right) = Ink(picture);
                var (x0, _, x1, _) = place.ToCanvas(Box.Left, Box.Top, Box.Right + 1, Box.Bottom + 1);
                var edge = mode == TextMode.Original ? 0 : 2;
                Assert.True(left >= x0 - edge && right <= x1 + edge, $"{mode} {text}: ink {left}..{right} outside the box {x0}..{x1}");
                if (text == Closer)
                {
                    // touching, not narrowed: each glyph its own width, centred
                    Assert.Equal(Closer.Length * GlyphWidth * 2, line.Rect.X1 - line.Rect.X0);
                }
            }
            var (plain, plainCanvas, _, plainPlace) = Writer(mode, 2, null);
            plain.Text(plainCanvas, plainPlace, Style("Centre"), Closer, Box);
            Assert.True(Assert.Single(plain.Written!).Shown.Length < Closer.Length);
            var (fits, fitsCanvas, fitsPicture, fitsPlace) = Writer(mode, 2, null);
            var (same, sameCanvas, samePicture, _) = Writer(mode, 2, null);
            fits.Text(fitsCanvas, fitsPlace, tight, "START THE GAME", Box);
            same.Text(sameCanvas, fitsPlace, Style("Centre"), "START THE GAME", Box);
            Assert.Equal(samePicture.Rgba, fitsPicture.Rgba);
        }
    }

    /// <summary>
    /// The Workshop's preview (<see cref="LanguagePreview"/>) draws a line wider than its box narrowed into the box as the game does, in the original's
    /// lettering and HD, and still measures its full width (the detail panel's warning); a line within its box is drawn and measured as before.
    /// </summary>
    [Fact]
    public void TheWorkshopsPreviewNarrowsALineWiderThanItsBoxAsTheGameDoes()
    {
        var preview = new LanguagePreview(new MadeUpFont(FontFile));
        const int Room = 200, Pad = 4, Scale = 2;
        foreach (var hd in new[] { false, true })
        {
            var picture = preview.Draw(LongEnglish, FontKey, hd, windowed: false, room: Room);
            Assert.True(picture.Measured > Room, $"hd {hd}: measured {picture.Measured}");
            Assert.Equal((Room + (2 * Pad)) * Scale, picture.Width);
            Assert.Equal(LongEnglish, Assert.Single(picture.Lines));
            var (left, right) = PreviewInk(picture);
            var edge = hd ? Scale : 0;
            Assert.True(left >= Pad * Scale && right <= ((Pad + Room) * Scale) + edge, $"hd {hd}: ink {left}..{right} outside the box");
            Assert.True(right - left >= Room * Scale * 0.85f, $"hd {hd}: ink {left}..{right} fills too little of the box");
        }
        Assert.Equal(LongEnglish.Length * Advance, preview.Draw(LongEnglish, FontKey, false, windowed: false, room: Room).Measured);
        var within = preview.Draw("Gnome", FontKey, false, windowed: false, room: Room);
        Assert.Equal("Gnome".Length * Advance, within.Measured);
        var (_, end) = PreviewInk(within);
        Assert.Equal((Pad + ("Gnome".Length * Advance) - 2) * Scale, end);      // at its own width: the last glyph's bare column and the spacing unlit
    }

    // the leftmost and rightmost columns of a preview picture brighter than its paper
    private static (int Left, int Right) PreviewInk(PreviewPicture picture)
    {
        var (left, right) = (int.MaxValue, int.MinValue);
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                if (picture.Rgba[((y * picture.Width) + x) * 4] > 100)
                {
                    (left, right) = (Math.Min(left, x), Math.Max(right, x + 1));
                }
            }
        }
        return (left, right);
    }

    /// <summary>
    /// For judging by eye (only when asked): <c>WW_FIT_PACK=DIR</c> (a language pack) and <c>WW_FIT_RENDERS=DIR</c> draw the sheet's header (the tour's
    /// sheet-inventory stop) in that pack over the player's game, in each lettering at 1280 x 960, as <c>header-MODE.png</c>.
    /// </summary>
    [Fact]
    public void ThePacksSheetHeaderIsDrawnForJudgingWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_FIT_PACK") is not { Length: > 0 } packFolder
            || Environment.GetEnvironmentVariable("WW_FIT_RENDERS") is not { Length: > 0 } renders || TourFixture.Folders(out _) is not { } folders)
        {
            return;
        }
        Directory.CreateDirectory(renders);
        var overlay = LanguageOverlay.Load(Pack.Read(packFolder, ProductVersion.Text), folders.Files, _ => { })!;
        var stop = TourFixture.Stops(folders.Files, folders.Fixtures).First(s => s.Name == "sheet-inventory");
        foreach (var mode in new[] { TextMode.Original, TextMode.HdOriginal, TextMode.Hd })
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files) { AddedGlyphs = overlay.Glyphs }) { Report = false })
            {
                TextMode = mode, Language = overlay,
            };
            var picture = new Framebuffer(1280, 960);
            painter.Screen(stop.Frame, new FramebufferCanvas(picture), 1, null, stop.Members, stop.Values);
            const int Rows = 120, Width = 1280;                  // the header's rows: the top of the sheet, twice the 640 x 480 screen's
            File.WriteAllBytes(Path.Combine(renders, $"header-{mode}.png"), PngWriter.Encode(Width, Rows, picture.Rgba[..(Width * Rows * 4)]));
        }
    }

    // a writer of the made-up font in the given lettering, its canvas and picture (scale times the 640 x 480 screen) and placement
    private static (SkinWriter Writer, FramebufferCanvas Canvas, Framebuffer Picture, UiPlacement Place) Writer(TextMode mode, int scale, LanguageOverlay? language)
    {
        var assets = new InterfaceAssets(new MadeUpFont(FontFile)) { AddedGlyphs = language?.Glyphs };
        var pictures = new SkinPictures(Skin.Classic, assets) { Report = false };
        var writer = new SkinWriter(pictures) { Mode = mode, Language = language, Written = [] };
        var (w, h) = (UiPlacement.ScreenWidth * scale, UiPlacement.ScreenHeight * scale);
        var picture = new Framebuffer(w, h);
        return (writer, new FramebufferCanvas(picture), picture, new UiPlacement(w, h, 1, UiScaling.Sharp, []));
    }

    // the box's style as the skin gives it, aligned as asked
    private static TextStyle Style(string align) => new(FontKey, "FFFFFF", align, 0, 0);

    private static string FontFile => Skin.Classic.Fonts[FontKey].File;

    // a pack translating the made-up text, with its letters built in the font's look (made-up glyphs)
    private static LanguageOverlay WithPack()
    {
        var pack = LanguagePack.Load("xx", "Test", [("text/xx/test.ftl", () => $"str-9001 = {Translated}")]);
        Assert.Empty(pack.Problems);
        var letters = Translated.Where(c => c > '~').Distinct().ToDictionary(c => c, _ => new PixelGlyph(GlyphWidth, Height, Glyph()));
        return new LanguageOverlay(new Pack("test", PackKind.Language, null, []), pack, new TextOverlay([("str:9001", English)], pack.Localizer, "xx"), TypedWords.None)
        {
            Glyphs = new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>> { [FontFile] = letters },
        };
    }

    private const int GlyphWidth = 7, Height = 12, Advance = GlyphWidth + 1;

    // a made-up glyph: ink on rows 2 to 9, columns 0 to 5 (one bare column, then the font's spacing)
    private static byte[] Glyph()
    {
        var pixels = new byte[GlyphWidth * Height];
        for (var y = 2; y <= 9; y++)
        {
            for (var x = 0; x < GlyphWidth - 1; x++)
            {
                pixels[(y * GlyphWidth) + x] = 1;
            }
        }
        return pixels;
    }

    // a made-up one-plane font file (FontGlyphReader's layout): 128 glyphs of the made-up glyph (the space bare), spacing 1
    private static byte[] Font()
    {
        const int Bytes = 2 + (GlyphWidth * Height);
        var file = new byte[14 + (128 * Bytes)];
        BitConverter.TryWriteBytes(file.AsSpan(0), (short)GlyphWidth);
        BitConverter.TryWriteBytes(file.AsSpan(2), (short)Height);
        BitConverter.TryWriteBytes(file.AsSpan(8), (short)1);
        BitConverter.TryWriteBytes(file.AsSpan(12), (short)Bytes);
        for (var c = 0; c < 128; c++)
        {
            var at = 14 + (c * Bytes);
            BitConverter.TryWriteBytes(file.AsSpan(at), (short)GlyphWidth);
            if (c != ' ')
            {
                Glyph().CopyTo(file, at + 2);
            }
        }
        return file;
    }

    // the leftmost and rightmost columns with ink (any pixel not black)
    private static (int Left, int Right) Ink(Framebuffer picture)
    {
        var (left, right) = (int.MaxValue, int.MinValue);
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                var at = ((y * picture.Width) + x) * 4;
                if (picture.Rgba[at] + picture.Rgba[at + 1] + picture.Rgba[at + 2] > 0)
                {
                    (left, right) = (Math.Min(left, x), Math.Max(right, x + 1));
                }
            }
        }
        return (left, right);
    }

    // a game folder of the made-up font alone
    private sealed class MadeUpFont(string name) : IGameFiles
    {
        private readonly byte[] _font = Font();

        public bool Exists(string path) => path.Equals(name, StringComparison.OrdinalIgnoreCase);

        public byte[] Read(string path) => Exists(path) ? _font : throw new FileNotFoundException(path);
    }
}

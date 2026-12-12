using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Screens;
using WW.Content.Text;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>A game font as a host draws it: every glyph's picture in one RGBA strip, where each glyph starts and how wide it is, the height and the spacing.</summary>
/// <param name="Picture">The glyphs side by side, one empty column between them (so a smooth sampler does not mix two glyphs). A glyph's colours are the font's
/// own (its palette's full-brightness row); a one-plane font's are white, for the host to tint.</param>
/// <param name="Left">Where each glyph (character 0 to 127) starts in the strip.</param>
/// <param name="Widths">Each glyph's width.</param>
/// <param name="Height">The line height.</param>
/// <param name="Spacing">Pixels added after each glyph.</param>
// new: the drawing half of the original's glyph drawing handed to a host; the original draws a glyph's bytes through its palette each time
// orig: Font_DrawChar_ (font.c)
public sealed record FontImage(TextureImage Picture, IReadOnlyList<int> Left, IReadOnlyList<int> Widths, int Height, int Spacing)
{
    /// <summary>A one-plane font's own shadow (its bytes 0xFF), white in the same strip's places, for the host to tint by a text's shadow colour; null for a colour font.</summary>
    public TextureImage? Shadow { get; init; }

    /// <summary>A text's width in pixels (each glyph and the spacing, as Font_StrWidth_).</summary>
    // orig: Font_Height_ (font.c); our renderer's own glyph dimensions
    public int Width(ReadOnlySpan<char> text)
    {
        var width = 0;
        foreach (var c in text)
        {
            width += Widths[Glyph(c)] + Spacing;
        }
        return width;
    }

    /// <summary>
    /// The glyph a character is drawn with: its own, or '?' for a character past the font's glyphs (a translated text's Cyrillic, say). Measuring
    /// and drawing both ask this, so a line's picture is as wide as its letters (a '?' drawn past a 0-wide measure stopped the program, issue #1).
    /// </summary>
    public char Glyph(char c) => Has(c) ? c : '?';

    /// <summary>
    /// Whether the font draws a character: one of its own 128, or a letter a language pack built in its look (<see cref="InterfaceAssets.AddedGlyphs"/>).
    /// </summary>
    public bool Has(char c) => c < Widths.Count && (c < GameFont.OwnGlyphs || Widths[c] > 0);
}

/// <summary>A mouse pointer's picture (its frames side by side), the pixel of a frame that points, and its animation.</summary>
/// <param name="Picture">The frames side by side (alpha 0 where see-through).</param>
/// <param name="HotX">The pointing pixel's column in a frame.</param>
/// <param name="HotY">Its row.</param>
/// <param name="FrameWidth">A frame's width.</param>
/// <param name="FrameHeight">A frame's height.</param>
/// <param name="Steps">The frames shown in turn and for how many milliseconds.</param>
// new: what a host needs of the original's pointer to draw it
public sealed record PointerImage(TextureImage Picture, int HotX, int HotY, int FrameWidth, int FrameHeight, IReadOnlyList<(int Frame, int Ms)> Steps)
{
    /// <summary>The frame shown <paramref name="ms"/> milliseconds into the animation.</summary>
    public int FrameAt(long ms)
    {
        var total = Steps.Sum(s => Math.Max(1, s.Ms));
        var t = ms % total;
        foreach (var (frame, length) in Steps)
        {
            if ((t -= Math.Max(1, length)) < 0)
            {
                return frame;
            }
        }
        return Steps[^1].Frame;
    }
}

/// <summary>
/// The interface's pictures, fonts and pointers from the player's game folder, as plain RGBA pictures a host draws: the
/// faithful readers decode the files, this class only hands them over. A missing or unreadable file gives null and its reason in <see cref="Problems"/>; the
/// host then draws that part plainly. Everything is read on first use and kept.
/// </summary>
// new: no original counterpart; stands in for the interface's loads for a host (hosts never see the readers)
// orig: InitStuff_ (deep6.c), LoadFonts_ (deep6.c)
public sealed class InterfaceAssets(IGameFiles files)
{
    private readonly Dictionary<string, TextureImage?> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FontImage?> _fonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PointerImage?> _pointers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TownPanorama?> _panoramas = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _problems = [];

    /// <summary>What could not be read, one line a file, in the order met.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>True if the game folder has the file.</summary>
    public bool Exists(string path) => files.Exists(path);

    /// <summary>
    /// A 24-bit picture of the game folder (a panel, a button's state, a portrait, an item's icon); with <paramref name="mask"/> (0xRRGGBB) the pixels of that
    /// colour are see-through, as the original's masked loads make them. Null if the file is missing or not such a picture.
    /// </summary>
    public TextureImage? Picture(string path, int? mask = null)
    {
        var key = mask is { } m ? $"{path}#{m:X6}" : path;
        if (!_pictures.TryGetValue(key, out var image))
        {
            image = Load(path, bytes =>
            {
                var picture = RgbPictureReader.Read(bytes, path, mask);
                return ModPictures.OfFile(files, path, new TextureImage(picture.Width, picture.Height, picture.Rgba));   // a mod's picture of its name
            });
            _pictures[key] = image;
        }
        return image;
    }

    /// <summary>
    /// A font of the game folder (<c>D6FNTnn.FNT</c>) coloured by a shade table (<c>.p16</c>, its full-brightness row: the row asm_DrawCharColor16_ draws with);
    /// without one, a colour font's bytes are grey levels (byte 1 the brightest) and a one-plane font's are white. Null if the font file is missing.
    /// </summary>
    // orig: asm_DrawCharColor16_ (_font.asm): ebp = gFontPal16 + 0x3E00 (row 31); bytes 0 and 0xFF draw nothing. asm_DrawChar1Plane16_: a set byte is the colour fg
    // orig: Font_LoadPal16_, MakeFontPalColor_ (font.c); our loader's own font images and palette conversion
    public FontImage? Font(string path, string? palette = null)
    {
        var key = $"{path}|{palette}";
        if (!_fonts.TryGetValue(key, out var image))
        {
            var shades = palette is null ? null : Load(palette, bytes => ShadeTableReader.Parse(bytes));
            image = Load(path, bytes => Strip(WithAdded(FontGlyphReader.Read(bytes, path), path), shades));
            _fonts[key] = image;
        }
        return image;
    }

    /// <summary>
    /// A language pack's letters built in the look of the game's fonts, by the font file's name (<c>D6FNT57.FNT</c>): each font of that name draws them past its
    /// own 128 glyphs (<see cref="GameFont.With"/>). None: the game's fonts as they are.
    /// </summary>
    // new: not in the original; a language pack's pixel fonts (rewrite/packaging/the project's design notes)
    public IReadOnlyDictionary<string, IReadOnlyDictionary<char, PixelGlyph>>? AddedGlyphs { get; init; }

    private GameFont WithAdded(GameFont font, string path)
    {
        if (AddedGlyphs?.GetValueOrDefault(path[(path.LastIndexOfAny(['/', '\\']) + 1)..]) is not { } added)
        {
            return font;
        }
        var with = font.With(added.Where(g => g.Value.Height == font.Height).ToDictionary(g => g.Key, g => g.Value.ToFontGlyph()), out var leftOut);
        leftOut += added.Count(g => g.Value.Height != font.Height);
        if (leftOut > 0)
        {
            _problems.Add($"{path}: {leftOut} built letters are not of this font's height ({font.Height} rows): they are drawn in HD");
        }
        return with;
    }

    /// <summary>
    /// A frame of a town's panorama movie (<c>townavi/townhubN.avi</c>) as the hub's 440 x 374 view shows it; null if the movie is missing or unreadable. The
    /// frames shown are kept (the view turns through at most 64).
    /// </summary>
    public TextureImage? Panorama(string path, int frame)
    {
        var key = $"{path}@{frame}";
        if (!_pictures.TryGetValue(key, out var image))
        {
            if (!_panoramas.TryGetValue(path, out var movie))
            {
                movie = Load(path, bytes => new TownPanorama(bytes, path));
                _panoramas[path] = movie;
            }
            try
            {
                image = movie is null ? null : new TextureImage(TownPanorama.ViewWidth, TownPanorama.ViewHeight, movie.View(frame));
            }
            catch (ContentFormatException e)
            {
                _problems.Add(e.Message);
                _panoramas[path] = null;
            }
            _pictures[key] = image;
        }
        return image;
    }

    /// <summary>
    /// A replacement skin's own image (not a file of the game): a bitmap of 24 bits (with <paramref name="mask"/>, that colour see-through) or of 32 bits with
    /// its alpha. Null and the reason in <paramref name="problem"/> if it is not one the reader takes.
    /// </summary>
    public static TextureImage? SkinImage(byte[] file, int? mask, out string problem)
    {
        problem = "";
        try
        {
            var picture = RgbPictureReader.Read(file, "skin image", mask);
            return new TextureImage(picture.Width, picture.Height, picture.Rgba);
        }
        catch (ContentFormatException e)
        {
            problem = e.Message;
            return null;
        }
    }

    /// <summary>
    /// The picture a file of 24 bits a pixel makes as the interface loads it (with <paramref name="mask"/> (0xRRGGBB), that colour see-through), its colours
    /// as the file has them; null when it is not such a bitmap (a picture of another format, or of 8 bits, whose colours a palette elsewhere gives).
    /// </summary>
    // new: not in the original; the keyboard-coded translation converter's reading of a translation's pictures (rewrite/packaging/the project's design notes)
    public static TextureImage? TrueColourPicture(byte[] file, string what, int? mask)
    {
        if (!RgbPictureReader.IsTrueColour(file))
        {
            return null;
        }
        try
        {
            var picture = RgbPictureReader.Read(file, what, mask);
            return new TextureImage(picture.Width, picture.Height, picture.Rgba);
        }
        catch (ContentFormatException)
        {
            return null;
        }
    }

    /// <summary>A mouse pointer's file; null if missing or unreadable.</summary>
    public PointerImage? Pointer(string path)
    {
        if (!_pointers.TryGetValue(path, out var image))
        {
            var pointer = Load(path, bytes => PointerReader.Read(bytes, path));
            var picture = pointer is null ? null : Picture(pointer.Picture, PointerReader.Key);
            image = pointer is null || picture is null ? null
                : new PointerImage(picture, pointer.HotX, pointer.HotY, pointer.FrameWidth, pointer.FrameHeight, pointer.Steps);
            _pointers[path] = image;
        }
        return image;
    }

    /// <summary>
    /// A 24-bit picture shown only where an 8-bit mask picture of the same size has one of <paramref name="values"/> (the spell page's grey over the
    /// schools a member has no points in); null if either file is missing or the sizes differ. Kept per set of values.
    /// </summary>
    // orig: D6_Bitmap_MultiMaskDraw16_ (bitmap.c) as DrawGreySpell_ (pcspell.c) calls it: a pixel of the picture where the mask's byte is marked in a
    // 256-entry table
    public TextureImage? MaskedPicture(string path, string maskPath, IReadOnlyCollection<int> values)
    {
        var key = $"{path}|{maskPath}|{string.Join(",", values.Order())}";
        if (!_pictures.TryGetValue(key, out var image))
        {
            var picture = Picture(path);
            var mask = Load(maskPath, bytes => IndexedPictureReader.Read(bytes, maskPath));
            image = null;
            if (picture is not null && mask is not null && mask.Width == picture.Width && mask.Height == picture.Height)
            {
                var rgba = picture.Rgba.ToArray();
                for (var i = 0; i < mask.Pixels.Length; i++)
                {
                    rgba[(4 * i) + 3] = values.Contains(mask.Pixels[i]) ? rgba[(4 * i) + 3] : (byte)0;
                }
                image = new TextureImage(picture.Width, picture.Height, rgba);
            }
            _pictures[key] = image;
        }
        return image;
    }

    /// <summary>
    /// An item icon's file name (<c>i_lsword</c>), by its index in the EXE's icon table (an item kind's icon, <c>Item</c> +0x2E); null when the index is out
    /// of the table or the game folder's EXE cannot be read. The table is read once.
    /// </summary>
    public string? ItemIconName(int icon)
    {
        _iconNames ??= Load(ExeName, bytes => (IReadOnlyList<string>)ItemExeTables.IconNames(ExeImage.Open(bytes))) ?? [];
        return (uint)icon < (uint)_iconNames.Count ? _iconNames[icon] : null;
    }

    /// <summary>A drag icon's file name (<c>I_chest</c>), by its number (a prop type's word +0x1E); null when out of the table or the EXE cannot be read.</summary>
    // orig: dragiconname (deep6.c)
    public string? DragIconName(int icon)
    {
        _dragIconNames ??= Load(ExeName, bytes => (IReadOnlyList<string>)ItemExeTables.DragIconNames(ExeImage.Open(bytes))) ?? [];
        return (uint)icon < (uint)_dragIconNames.Count ? _dragIconNames[icon] : null;
    }

    /// <summary>An item icon's size in the pack's cells (the icon table's bytes +4 and +5), (1, 1) when unknown.</summary>
    public (int Width, int Height) ItemIconCells(int icon)
    {
        _iconSizes ??= Load(ExeName, bytes => (IReadOnlyList<Core.Items.IconSize>)ItemExeTables.IconSizes(ExeImage.Open(bytes))) ?? [];
        return (uint)icon < (uint)_iconSizes.Count ? (Math.Max(1, (int)_iconSizes[icon].Width), Math.Max(1, (int)_iconSizes[icon].Height)) : (1, 1);
    }

    private const string ExeName = "deep6.exe";
    private IReadOnlyList<string>? _iconNames, _dragIconNames;
    private IReadOnlyList<Core.Items.IconSize>? _iconSizes;

    private T? Load<T>(string path, Func<byte[], T> read) where T : class
    {
        if (!files.Exists(path))
        {
            _problems.Add($"{path}: not in the game folder");
            return null;
        }
        try
        {
            return read(files.Read(path));
        }
        catch (ContentFormatException e)
        {
            _problems.Add(e.Message);
            return null;
        }
    }

    // the glyphs side by side in one picture, an empty column after each
    private static FontImage Strip(GameFont font, ShadeTable? shades)
    {
        const int FullBrightness = 31, Nothing = 255;
        var lefts = new int[font.Glyphs.Count];
        var widths = new int[font.Glyphs.Count];
        var width = 1;
        for (var c = 0; c < font.Glyphs.Count; c++)
        {
            (lefts[c], widths[c]) = (width, font.Glyphs[c].Width);
            // the font's own glyphs each have their column; a built letter's code past them only when it has a picture (the codes between hold none)
            width += c < GameFont.OwnGlyphs || font.Glyphs[c].Width > 0 ? font.Glyphs[c].Width + 1 : 0;
        }
        var rgba = new byte[width * font.Height * 4];
        // a one-plane font's 0xFF bytes are its shadow, drawn in the shadow's colour (asm_DrawChar1Plane16_), not the letters'
        var shadow = font.Kind == FontGlyphKind.OnePlane ? new byte[rgba.Length] : null;
        for (var c = 0; c < font.Glyphs.Count; c++)
        {
            var glyph = font.Glyphs[c];
            for (var y = 0; y < font.Height; y++)
            {
                for (var x = 0; x < glyph.Width; x++)
                {
                    var b = glyph.Pixels[(y * glyph.Width) + x];
                    var at = ((y * width) + lefts[c] + x) * 4;
                    if (shadow is not null && b == Nothing)
                    {
                        (shadow[at], shadow[at + 1], shadow[at + 2], shadow[at + 3]) = (255, 255, 255, 255);
                        continue;
                    }
                    if (b == 0 || (font.Kind == FontGlyphKind.Colour && b == Nothing))
                    {
                        continue;
                    }
                    if (font.Kind == FontGlyphKind.OnePlane)
                    {
                        (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 255, 255, 255);
                    }
                    else if (shades is not null)
                    {
                        Rgb565.Write(shades.Color(FullBrightness, b), 255, rgba, at);
                    }
                    else
                    {
                        var level = (byte)Math.Clamp(255 - (b * 4), 0, 255);
                        (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (level, level, level, 255);
                    }
                }
            }
        }
        return new FontImage(new TextureImage(width, font.Height, rgba), lefts, widths, font.Height, font.Spacing)
        {
            Shadow = shadow is null ? null : new TextureImage(width, font.Height, shadow),
        };
    }
}

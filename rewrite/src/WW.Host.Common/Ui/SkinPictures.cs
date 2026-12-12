using System.Globalization;
using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>A picture of a skin ready to draw: the image and the part of it the key names.</summary>
/// <param name="Image">The whole image.</param>
/// <param name="X">The part's first column.</param>
/// <param name="Y">The part's first row.</param>
/// <param name="Width">The part's width.</param>
/// <param name="Height">The part's height.</param>
// new: no original counterpart
internal sealed record SkinImage(TextureImage Image, int X, int Y, int Width, int Height)
{
    /// <summary>Rows down from where it is placed that it is drawn (a mana ball's bottom rows stay at the ball's bottom).</summary>
    public int OffsetY { get; init; }

    /// <summary>The size it is drawn at, when not its own (a large icon scaled into an item's cells); 0 for its own.</summary>
    public (int Width, int Height) DrawSize { get; init; }
}

/// <summary>
/// A skin's pictures, fonts and pointer resolved against the player's game folder and the skin's own image files. Each is read once and kept. A key
/// that names no picture, or a file that is missing or unreadable, gives null: the painter then draws that element plainly, and the first time a message on
/// the console says which key and why (<see cref="Missing"/> keeps them).
/// </summary>
// new: no original counterpart
// The buildings' and the book's pictures the original loads and frees around each screen are read here by the skin's keys, once (freeing has no counterpart):
// orig: LoadSMITButtons_, DoneSMITButtons_, DoneSmit_ (townsmit.c); the skin's ICLBUY ... ICEXIT and SHOPWEAP keys
// orig: LoadTEMPLEButtons_, DoneTEMPLEButtons_, DoneTemple_ (towntmpl.c); the skin's ICROLE ... ICDONAT and SHOPTMPL keys
// orig: LoadMAGEButtons_, DoneMAGEButtons_, DoneMage_ (townmage.c); the skin's ICENCHN and SHOPMAGI keys
// orig: LoadDOJOButtons_, DoneDOJOButtons_, DoneDojo_ (towndojo.c); the skin's SHOPDOJO and ball keys
// orig: DoneConFigBook_, ConFig_Draw_Backdrop_ (config.c); the book's pages by page (the key rows' frames are the skin's edges)
internal sealed class SkinPictures(Skin skin, InterfaceAssets game)
{
    private readonly Dictionary<string, SkinImage?> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FontImage?> _fonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<FontImage, string> _keys = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, TextureImage?> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<SkinImage, SkinImage> _shades = [];
    private readonly Dictionary<TextureImage, TextureImage> _ambers = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(int Width, int Height), SkinImage> _ghosts = [];
    private static readonly (byte R, byte G, byte B) GhostColour = (139, 141, 139);

    // Draw_ShadeIcon16_'s colour: 0x4182 in 5-6-5 (0x20C2 in 5-5-5), its levels widened as the other pictures' are
    private static readonly (byte R, byte G, byte B) ShadeColour = (66, 48, 16);

    /// <summary>The skin.</summary>
    public Skin Skin => skin;

    /// <summary>The keys that could not be drawn, with the reason, in the order met.</summary>
    public List<string> Missing { get; } = [];

    /// <summary>Whether the console is told of a missing picture (tests turn it off).</summary>
    public bool Report { get; init; } = true;

    /// <summary>A ghost of a size: one pixel in two in the ghost's grey, the bottom row's first pixel set; made once a size.</summary>
    // orig: D6_GhostArea_ (menu.c); as the original behaves: rows from the bottom, row k's pixels from k & 1 in steps of 2, the palette word at
    // gDefaultPal16 + 0x3E2E (the colour the inn's D6_GhostDraw_ shows in the captures)
    public SkinImage Ghost(int width, int height)
    {
        if (!_ghosts.TryGetValue((width, height), out var made))
        {
            var rgba = new byte[Math.Max(0, width) * Math.Max(0, height) * 4];
            for (var y = 0; y < height; y++)
            {
                for (var x = (height - 1 - y) & 1; x < width; x += 2)
                {
                    var i = ((y * width) + x) * 4;
                    (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (GhostColour.R, GhostColour.G, GhostColour.B, 255);
                }
            }
            made = new SkinImage(new TextureImage(Math.Max(0, width), Math.Max(0, height), rgba), 0, 0, Math.Max(0, width), Math.Max(0, height));
            _ghosts[(width, height)] = made;
        }
        return made;
    }

    /// <summary>
    /// The shade an icon is drawn over (<see cref="IconPart.Shade"/>): its shape grown by a pixel on every side, two pixels wider and taller, in the shade's
    /// colour; made once an icon.
    /// </summary>
    // orig: CreateShadeIcon16_ (menu.c): a mask (w + 2) x (h + 2) with the 3 x 3 block from (x, y) set for each non-black pixel (x, y) of the icon;
    // orig: Draw_ShadeIcon16_ (menu.c): the mask's set pixels drawn in the shade's colour
    public SkinImage Shade(SkinImage icon)
    {
        if (_shades.TryGetValue(icon, out var made))
        {
            return made;
        }
        var (width, height) = (icon.Width + 2, icon.Height + 2);
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < icon.Height; y++)
        {
            for (var x = 0; x < icon.Width; x++)
            {
                if (icon.Image.Rgba[((((icon.Y + y) * icon.Image.Width) + icon.X + x) * 4) + 3] == 0)
                {
                    continue;
                }
                for (var at = 0; at < 9; at++)
                {
                    var i = ((((y + (at / 3)) * width) + x + (at % 3)) * 4);
                    (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (ShadeColour.R, ShadeColour.G, ShadeColour.B, 255);
                }
            }
        }
        made = new SkinImage(new TextureImage(width, height, rgba), 0, 0, width, height) { OffsetY = icon.OffsetY };
        _shades[icon] = made;
        return made;
    }

    /// <summary>
    /// A picture in amber: each pixel's brightest channel becomes the amber's brightness, its alpha kept (a mod's finer picture too); made once an image. The
    /// stamina's bar in the enhanced look (the original's mana picture, which it shares).
    /// </summary>
    // new: our own colouring of the original's bar picture (hp5bar6), the user's choice of 2026-12-12 (GitHub issue #3)
    public SkinImage Amber(SkinImage picture) => picture with { Image = Amber(picture.Image) };

    private TextureImage Amber(TextureImage image)
    {
        if (_ambers.TryGetValue(image, out var made))
        {
            return made;
        }
        var rgba = new byte[image.Rgba.Length];
        for (var i = 0; i + 3 < rgba.Length; i += 4)
        {
            int bright = Math.Max(image.Rgba[i], Math.Max(image.Rgba[i + 1], image.Rgba[i + 2]));
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)bright, (byte)(bright * AmberGreen / 256), (byte)(bright * AmberBlue / 256), image.Rgba[i + 3]);
        }
        made = new TextureImage(image.Width, image.Height, rgba) { Detail = image.Detail is { } detail ? Amber(detail) : null };
        _ambers[image] = made;
        return made;
    }

    // the amber's green and blue for a red of 256: about (255, 176, 32), the glow of a lamp's flame
    private const int AmberGreen = 176, AmberBlue = 32;

    /// <summary>
    /// The picture of a key, with <paramref name="number"/> filled into a numbered file (<c>{0}</c>); for a movie (the town's panorama) <paramref name="number"/>
    /// is the town and <paramref name="frame"/> the frame. Null if it cannot be drawn.
    /// </summary>
    // orig: LoadHALLButtons_, LoadBANKButtons_ (townhall.c); our loader's own skin image cache and numbered pictures
    // orig: LoadPAWNButtons_ (townpawn.c); our loader's own skin image cache and numbered pictures
    // orig: LoadYARDButtons_ (townyard.c); our loader's own skin image cache and numbered pictures
    // orig: DoneHALLButtons_ (townhall.c); our loader's own skin image cache and numbered pictures
    // orig: DonePAWNButtons_ (townpawn.c); our loader's own skin image cache and numbered pictures
    // orig: DoneYARDButtons_ (townyard.c); our loader's own skin image cache and numbered pictures
    // orig: DoneTOWNButtons_ (townhub.c); our loader's own skin image cache and numbered pictures
    // orig: FreeItemIcons_, ReadPCPortrait_ (deep6.c); our loader's own skin image cache and numbered pictures
    // orig: ReadLPCPortrait_, DonePCPortrait_ (deep6.c); our loader's own skin image cache and numbered pictures
    // orig: DoneLPCPortrait_ (deep6.c); our loader's own skin image cache and numbered pictures
    public SkinImage? Picture(string key, int number = 0, int frame = 0)
    {
        if (key.Length == 0)
        {
            return null;
        }
        if (!skin.Pictures.TryGetValue(key, out var source))
        {
            Miss(key, "no picture of that key in the skin");
            return null;
        }
        var file = IconFile(source.File, key, number);
        if (file is null)
        {
            return null;
        }
        if (file != source.File)
        {
            if (source.CellsFallback.Length > 0 && !game.Exists(file))
            {
                // an icon with no pack picture: the large one scaled into the item's cells, as ItemIcon_DrawInv99_ does
                const int Cell = 27;
                var (across, down) = game.ItemIconCells(number);
                return Picture(source.CellsFallback, number) is { } large ? large with { DrawSize = (across * Cell, down * Cell) } : null;
            }
        }
        else if (file.Contains('{', StringComparison.Ordinal))
        {
            // orig: SetFileNum_ (deep6.c); our loader's own numbered portrait and bitmap filenames
            file = string.Format(CultureInfo.InvariantCulture, file, number);
        }
        if (source.Movie)
        {
            var movie = game.Panorama(file, frame);
            if (movie is null)
            {
                Miss($"{key}|{file}", $"{file} not in the game folder or not a panorama movie");
            }
            return movie is null ? null : Part(source, movie);
        }
        if (source.MaskFile.Length > 0)
        {
            // the picture where the mask has the values the number's bits pick
            var values = source.MaskValues.Where((_, bit) => (number & (1 << bit)) != 0).ToArray();
            var masked = game.MaskedPicture(file, source.MaskFile, values);
            if (masked is null)
            {
                Miss($"{key}|{file}", $"{file} or {source.MaskFile} not in the game folder or not pictures of one size");
            }
            return masked is null ? null : Part(source, masked);
        }
        var id = $"{key}|{file}";
        if (!_pictures.TryGetValue(id, out var picture))
        {
            var image = source.Image.Length > 0 ? Replacement(source) : source.Pointer ? game.Pointer(file)?.Picture : game.Picture(file, source.MaskColour);
            picture = image is null ? null : Part(source, image);
            _pictures[id] = picture;
            if (picture is null)
            {
                Miss(id, source.Image.Length > 0 ? $"{source.Image} not readable" : $"{file} not in the game folder or not a picture");
            }
        }
        if (source.Bottom && picture is { } whole)
        {
            // only the bottom rows, as many as the number (a mana ball filled to its level)
            var rows = Math.Clamp(number, 0, whole.Height);
            return rows == 0 ? null : whole with { Y = whole.Y + whole.Height - rows, Height = rows, OffsetY = whole.Height - rows };
        }
        return picture;
    }

    /// <summary>The font of a key; null if it cannot be drawn (the plain letters are used).</summary>
    // orig: Font_Free_ (font.c); our loader's own cached font lifetime
    // orig: UnloadFonts_ (deep6.c); our loader's own cached font lifetime
    public FontImage? Font(string key)
    {
        if (key.Length == 0)
        {
            return null;
        }
        if (!_fonts.TryGetValue(key, out var font))
        {
            font = skin.Fonts.TryGetValue(key, out var source) ? game.Font(source.File, source.Palette.Length > 0 ? source.Palette : null) : null;
            _fonts[key] = font;
            if (font is not null)
            {
                _keys[font] = key;
            }
            if (font is null)
            {
                Miss($"font {key}", source is null ? "no font of that key in the skin" : $"{source.File} not in the game folder or not a font");
            }
        }
        return font;
    }

    /// <summary>The skin key a font was loaded by (the HD text's role is the key's), or null for a font this skin did not load.</summary>
    public string? KeyOf(FontImage font) => _keys.GetValueOrDefault(font);

    /// <summary>
    /// The skin's mouse pointer; null for the system's. <paramref name="name"/> is the game's pointer by what a click does (<c>GamePointer</c>'s name); a
    /// name the skin has no pointer for, or whose file cannot be read, gives the skin's plain pointer.
    /// </summary>
    public PointerImage? Pointer(string name = "")
    {
        if (name.Length > 0 && skin.Pointers.TryGetValue(name, out var key) && PointerOf(key) is { } chosen)
        {
            return chosen;
        }
        return skin.Pointer.Length == 0 ? null : PointerOf(skin.Pointer);
    }

    // a picture's file with its icon placeholder filled from the game's table: an item's icon by its index in the EXE's icon table (icondata[]'s file names), a
    // drag icon by its number (the prop type's word +0x1E) in dragiconname; a file with neither is returned as it is, one whose number is not in the table gives null
    private string? IconFile(string file, string key, int number)
    {
        (string, string, Func<int, string?>?) kind = file.Contains(IconName, StringComparison.Ordinal) ? (IconName, "icon", game.ItemIconName)
            : file.Contains(DragIconName, StringComparison.Ordinal) ? (DragIconName, "drag icon", game.DragIconName) : ("", "", null);
        var (placeholder, what, table) = kind;
        if (table is null)
        {
            return file;
        }
        if (table(number) is { } name)
        {
            return file.Replace(placeholder, name, StringComparison.Ordinal);
        }
        Miss($"{key}|{what} {number}", $"no such {what} in the game's {what} table");
        return null;
    }

    // the {icon} in a picture's file: the item icon's file name; the {dragicon}: the drag icon's
    private const string IconName = "{icon}", DragIconName = "{dragicon}";

    private PointerImage? PointerOf(string key)
    {
        if (!skin.Pictures.TryGetValue(key, out var source))
        {
            Miss(key, "no picture of that key in the skin");
            return null;
        }
        var pointer = game.Pointer(source.File);
        if (pointer is null)
        {
            Miss(key, $"{source.File} not in the game folder or not a pointer");
        }
        return pointer;
    }

    // the part a source names of an image (all of it when its width is 0), clamped to the image
    private static SkinImage Part(PictureSource source, TextureImage image)
    {
        if (source.Width <= 0)
        {
            return new SkinImage(image, 0, 0, image.Width, image.Height);
        }
        var x = Math.Clamp(source.X, 0, image.Width);
        var y = Math.Clamp(source.Y, 0, image.Height);
        return new SkinImage(image, x, y, Math.Min(source.Width, image.Width - x), Math.Min(source.Height, image.Height - y));
    }

    // a replacement skin's own image file beside the skin: a 24-bit bitmap (its mask colour see-through) or a 32-bit one with alpha
    private TextureImage? Replacement(PictureSource source)
    {
        var path = Path.Combine(source.Folder, source.Image);
        if (!_images.TryGetValue(path, out var image))
        {
            image = null;
            try
            {
                image = InterfaceAssets.SkinImage(File.ReadAllBytes(path), source.MaskColour, out var problem);
                if (image is null)
                {
                    Miss(source.Image, problem);
                }
            }
            catch (IOException e)
            {
                Miss(source.Image, e.Message);
            }
            _images[path] = image;
        }
        return image;
    }

    private void Miss(string what, string why)
    {
        if (_missing.Add(what))
        {
            Missing.Add($"{what}: {why}");
            if (Report)
            {
                Console.WriteLine($"skin {skin.Name}: {what}: {why}; drawn plain");
            }
        }
    }
}

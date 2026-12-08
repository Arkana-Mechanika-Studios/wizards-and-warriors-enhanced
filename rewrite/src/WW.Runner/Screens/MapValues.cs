using WW.Content;
using WW.Content.Maps;
using WW.Content.Screens;
using WW.Core.Automap;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>The pictures the map's window draws over the map: the three flags off and on, and the viewer's arrow (16 frames of 7 x 7).</summary>
/// <param name="FlagsOff">Red, green and blue, not selected.</param>
/// <param name="FlagsOn">Red, green and blue, selected.</param>
/// <param name="Arrow">The arrow's strip.</param>
// orig: Automap_LoadMarkers_ (automap.c): maps/flag <colour> off.bmp and on.bmp; Levelmap_Draw_DirArrow_ (levelmap.c): dirarrow.bmp
public sealed record AutomapPictures(IReadOnlyList<RgbPicture> FlagsOff, IReadOnlyList<RgbPicture> FlagsOn, RgbPicture Arrow)
{
    private static IReadOnlyList<string> Colours => ["red", "green", "blue"];

    /// <summary>The pictures from the game's files, null where one is missing.</summary>
    /// <remarks>The flags' see-through pixels are those black in 5-6-5 bits (UNCERTAIN: Button_Draw_Trans_ is read as skipping colour 0); the arrow's are pure green.</remarks>
    // orig: Automap_UnloadMarkers_ (automap.c); our loader's own marker and arrow images
    // orig: jhpMap_InitDedrickSupport_, jhpMap_FreeDedrickSupport_ (jhpmap.c); our loader's own marker and arrow images
    public static AutomapPictures? Read(IGameFiles files)
    {
        string Flag(string colour, string state) => $"maps/flag {colour} {state}.bmp";
        if (!files.Exists("dirarrow.bmp") || Colours.Any(c => !files.Exists(Flag(c, "off")) || !files.Exists(Flag(c, "on"))))
        {
            return null;
        }
        RgbPicture Keyed(string name) => Blacked(RgbPictureReader.Read(files.Read(name), name));
        return new AutomapPictures([.. Colours.Select(c => Keyed(Flag(c, "off")))], [.. Colours.Select(c => Keyed(Flag(c, "on")))],
            RgbPictureReader.Read(files.Read("dirarrow.bmp"), "dirarrow.bmp", RgbPictureReader.Green));
    }

    // the pixels black in 5-6-5 bits made see-through
    private static RgbPicture Blacked(RgbPicture p)
    {
        var rgba = p.Rgba.ToArray();
        for (var i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i] < 8 && rgba[i + 1] < 4 && rgba[i + 2] < 8)
            {
                rgba[i + 3] = 0;
            }
        }
        return p with { Rgba = rgba };
    }
}

/// <summary>
/// The map book's values: the window's picture (the part's seen pixels scaled into the window, the markers' flags, the viewer's arrow; see-through where
/// nothing is drawn, so the page shows), the note's lines broken as the original breaks them and its cursor.
/// </summary>
// orig: Levelmap_DrawMapView_, Levelmap_Draw_, WrapMarkerText_ (levelmap.c); Automap_Draw_ (automap.c)
// orig: jhpMap_Draw_Bitmap_ (jhpmap.c); as the original behaves (scratch's automap-6)
internal static class MapValues
{
    // the note: font 3 (D6FNT40), lines of at most 123 pixels, 12 apart
    private const int NoteWidth = 123, ArrowSide = 7, FlagOffset = 7;
    private const char Cursor = (char)0x7F;

    // the radar's colours (s_mapColor_WHITE, s_mapColor_RED in 5-6-5)
    private const ushort RadarWhite = 0xFFFF, RadarRed = 0xF800;

    /// <summary>
    /// The values of <paramref name="book"/>: its window's picture over the part's pixels and palette with the radar's dots (<paramref name="radar"/>'s, taken
    /// once, when the book is first drawn: none where it is null), and its note in <paramref name="noteFont"/>.
    /// </summary>
    public static void Add(MapBook book, LevelMapFile? file, LevelAutomap? map, AutomapPictures? pictures, float heading, FontMetrics? noteFont,
        Dictionary<string, string> texts, Dictionary<string, TextureImage> images, Func<AutomapPart, IReadOnlyList<RadarDot>>? radar = null)
    {
        if (book.Part is { } part && file is not null && map is not null && pictures is not null)
        {
            var dots = Dots.GetValue(book, _ => radar?.Invoke(part) ?? []);
            images["map.view"] = Window(book, part, file, map.Parts.ToList().IndexOf(part), pictures, heading, dots);
        }
        var lines = Lines(book.Text, noteFont);
        for (var i = 0; i < lines.Count; i++)
        {
            texts[$"map.note.{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}"] = lines[i];
        }
        // the cursor: the font's glyph 127 two pixels after the last line's text (here the next character), while the text is typed and the blink is on
        if (book.CursorShown)
        {
            var last = Math.Max(lines.Count - 1, 0);
            texts[$"map.note.{last.ToString(System.Globalization.CultureInfo.InvariantCulture)}"] = (lines.Count > 0 ? lines[^1] : "") + Cursor;
        }
    }

    // the radar's dots of each book, recorded as it opens (the original's jhpMap_InitBigView_ while g_bMapRadar is on)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MapBook, IReadOnlyList<RadarDot>> Dots = [];

    // each book's last window picture and the array the next one is made in (the values are read every frame; a picture that did not change is given again, so
    // that a drawing keeps its copy and no large array is made a frame)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MapBook, WindowPictures> Windows = [];

    // a book's last window picture and the scratch array
    // new: no original counterpart
    private sealed class WindowPictures
    {
        public byte[] Scratch = [];
        public TextureImage? Last;
    }

    // the window: the map, the radar's dots, the flags, the arrow; the last picture when it is the same
    // orig: jhpMap_ClipRectToBlock_, jhpMap_FreeBigView_ (jhpmap.c); our renderer's own clipped map picture and temporary buffer
    private static TextureImage Window(MapBook book, AutomapPart part, LevelMapFile file, int index, AutomapPictures pictures, float heading, IReadOnlyList<RadarDot> dots)
    {
        var w = MapBook.Window.Right - MapBook.Window.Left;
        var h = MapBook.Window.Bottom - MapBook.Window.Top;
        var kept = Windows.GetValue(book, _ => new WindowPictures());
        if (kept.Scratch.Length != w * h * 4)
        {
            kept.Scratch = new byte[w * h * 4];
        }
        var rgba = kept.Scratch;
        Array.Clear(rgba);
        var source = book.DrawnSource;
        Pixels(part, file.Pixels(index), file.Palette(index), source, w, h, rgba);
        var scale = (float)((double)w / (source.Right - source.Left));
        var scaleY = (float)((double)h / (source.Bottom - source.Top));
        // the radar's dots: one pixel each, white or red, where the window's scale puts the dot's pixel
        // orig: Automap_Draw_ (automap.c); its loop over the dots (x the low word, y the high word but its top bit, red with that bit)
        foreach (var d in dots)
        {
            if (d.X - source.Left < 0 || d.Y - source.Top < 0)
            {
                continue;
            }
            var x = Core.X87.Chop(scale * 0.5 + Core.X87.Chop((double)(d.X - source.Left) * scale));
            var y = Core.X87.Chop(0.5 * scaleY + Core.X87.Chop((double)(d.Y - source.Top) * scaleY));
            if (x >= 0 && y >= 0 && x < w && y < h)
            {
                Rgb565.Write(d.Creature ? RadarRed : RadarWhite, 255, rgba, (y * w + x) * 4);
            }
        }
        // the markers in slot order, the selected one's flag on
        for (var i = 0; i < AutomapPart.Markers; i++)
        {
            if (part.MarkerSlots[i] is not { } m || m.X - source.Left < 0 || m.Y - source.Top < 0)
            {
                continue;
            }
            var x = Core.X87.Chop(scale * 0.5 + Core.X87.Chop((double)(m.X - source.Left) * scale)) - FlagOffset;
            var y = Core.X87.Chop(0.5 * scaleY + Core.X87.Chop((double)(m.Y - source.Top) * scaleY)) - FlagOffset;
            var flag = (i == book.Selected ? pictures.FlagsOn : pictures.FlagsOff)[Math.Clamp(m.Colour, 0, 2)];
            Blit(flag, 0, flag.Width, x, y, w, h, rgba);
        }
        // the arrow at the member's pixel, its frame by the view's heading
        var (sx, sy) = book.MapToScreen(book.PlayerAt.X, book.PlayerAt.Y, source);
        sx -= MapBook.Window.Left;
        sy -= MapBook.Window.Top;
        if (sx + 4 >= 0 && sx - 3 < w && sy + 4 >= 0 && sy - 3 < h)
        {
            var frame = ((((int)heading & 0x3FF) + 32) & 0x3FF) >> 6;
            Blit(pictures.Arrow, frame * ArrowSide, ArrowSide, sx - 3, sy - 3, w, h, rgba);
        }
        if (kept.Last is { } last && last.Width == w && last.Height == h && last.Rgba.AsSpan().SequenceEqual(rgba))
        {
            return last;
        }
        kept.Last = new TextureImage(w, h, (byte[])rgba.Clone());
        return kept.Last;
    }

    // the part's seen pixels: each window pixel's place in the picture stepped by float additions, the pixel there drawn when seen
    // orig: jhpMap_Draw_Bitmap_ (jhpmap.c)
    // orig: jhpMap_Handle555_ (jhpmap.c); our renderer's own palette expansion into RGBA
    private static void Pixels(AutomapPart part, ReadOnlySpan<byte> pixels, ReadOnlySpan<ushort> palette, ScreenArea source, int w, int h, byte[] rgba)
    {
        var dx = (float)(source.Right - source.Left) / w;
        var dy = (float)(source.Bottom - source.Top) / h;
        var fy = (float)source.Top;
        for (var y = 0; y < h; y++, fy += dy)
        {
            if (fy < 0f || part.Height <= fy)
            {
                continue;
            }
            var fx = (float)source.Left;
            for (var x = 0; x < w; x++, fx += dx)
            {
                if (fx >= 0f && part.Width > fx && part.Seen((int)fx, (int)fy))
                {
                    Rgb565.Write(palette[pixels[(int)fy * part.Width + (int)fx]], 255, rgba, (y * w + x) * 4);
                }
            }
        }
    }

    // columns [from, from + width) of a picture drawn at (x, y) of the window, clipped to it, its see-through pixels left
    private static void Blit(RgbPicture p, int from, int width, int x, int y, int w, int h, byte[] rgba)
    {
        for (var row = 0; row < p.Height; row++)
        {
            for (var col = 0; col < width; col++)
            {
                var (tx, ty) = (x + col, y + row);
                var at = (row * p.Width + from + col) * 4;
                if (tx >= 0 && ty >= 0 && tx < w && ty < h && p.Rgba[at + 3] != 0)
                {
                    p.Rgba.AsSpan(at, 4).CopyTo(rgba.AsSpan((ty * w + tx) * 4));
                }
            }
        }
    }

    /// <summary>The note's lines: spaces at a line's start skipped, as many characters as fit in 123 pixels, broken back at the last space where the text goes on.</summary>
    // orig: WrapMarkerText_ (levelmap.c); Font_StrMax_ of font 3
    public static List<string> Lines(string text, FontMetrics? font)
    {
        var lines = new List<string>();
        var i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && text[i] == ' ')
            {
                i++;
            }
            var rest = text[i..];
            var n = Fit(rest, font);
            if (n < rest.Length)
            {
                var back = n;
                while (back > 0 && rest[back - 1] != ' ')
                {
                    back--;
                }
                n = back > 0 ? back : n;
            }
            if (n <= 0)
            {
                break;
            }
            lines.Add(rest[..n]);
            i += n;
        }
        return lines;
    }

    // how many characters of the text fit in the note's width (without the font's widths: all)
    private static int Fit(string text, FontMetrics? font) => font?.StrMax(text, 0, NoteWidth) ?? text.Length;
}

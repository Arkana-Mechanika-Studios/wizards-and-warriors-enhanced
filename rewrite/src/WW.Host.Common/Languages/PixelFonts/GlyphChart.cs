using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// Pictures of a font's letters for judging them (a pack's <c>pixel-fonts/charts/</c>): each letter as the game draws it (a colour font in its palette's
/// colours on a dark ground, a one-plane font's letters dark and its outline lighter on parchment), four times its pixels, in cells with a frame; or a line of
/// text as the game lays it out (each glyph's width and the font's spacing).
/// </summary>
// new: not in the original; Darklands Restoration's FontPackMaker.Chart, from the font as this program draws it
public static class GlyphChart
{
    /// <summary>The letters a row of a chart.</summary>
    public const int PerRow = 16;

    private const int Scale = 4;

    private static readonly (byte R, byte G, byte B) Ink = (32, 24, 16), Outline = (150, 128, 96);

    /// <summary>A chart of <paramref name="codes"/> in <paramref name="font"/>, as a PNG file's bytes.</summary>
    public static byte[] Draw(FontImage font, IReadOnlyList<char> codes)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(codes);
        var cell = (codes.Select(c => font.Widths[font.Glyph(c)]).DefaultIfEmpty(1).Max() + 2) * Scale;
        var cellHeight = (font.Height + 2) * Scale;
        var rows = Math.Max(1, (codes.Count + PerRow - 1) / PerRow);
        var picture = new Picture(PerRow * cell, rows * cellHeight, Ground(font));
        for (var i = 0; i < codes.Count; i++)
        {
            var (x0, y0) = (i % PerRow * cell, i / PerRow * cellHeight);
            picture.Frame(x0, y0, cell, cellHeight);
            Glyph(picture, font, codes[i], x0 + Scale, y0 + Scale, Scale);
        }
        return PngWriter.Encode(picture.Width, picture.Height, picture.Rgba);
    }

    /// <summary>A line of text in <paramref name="font"/> as the game lays it out, <paramref name="scale"/> times its pixels, as a PNG file's bytes.</summary>
    public static byte[] Line(FontImage font, string text, int scale)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        var picture = new Picture((font.Width(text) + 4) * scale, (font.Height + 4) * scale, Ground(font));
        var pen = 2;
        foreach (var c in text)
        {
            Glyph(picture, font, c, pen * scale, 2 * scale, scale);
            pen += font.Widths[font.Glyph(c)] + font.Spacing;
        }
        return PngWriter.Encode(picture.Width, picture.Height, picture.Rgba);
    }

    // a one-plane font (its letters white, for the host to tint) on parchment, a colour font on a dark ground
    private static (byte R, byte G, byte B) Ground(FontImage font) => font.Shadow is null && !IsWhite(font) ? ((byte)40, (byte)34, (byte)30) : ((byte)232, (byte)220, (byte)192);

    private static bool IsWhite(FontImage font)
    {
        var p = font.Picture.Rgba;
        for (var i = 0; i < p.Length; i += 4)
        {
            if (p[i + 3] != 0 && (p[i] != 255 || p[i + 1] != 255 || p[i + 2] != 255))
            {
                return false;
            }
        }
        return true;
    }

    // a glyph's pixels at the place, each scale x scale: a colour font's own colours, a one-plane font's letter dark and its outline a lighter brown
    private static void Glyph(Picture picture, FontImage font, char c, int left, int top, int scale)
    {
        var glyph = font.Glyph(c);
        var white = IsWhite(font);
        for (var y = 0; y < font.Height; y++)
        {
            for (var x = 0; x < font.Widths[glyph]; x++)
            {
                var at = ((y * font.Picture.Width) + font.Left[glyph] + x) * 4;
                var p = font.Picture.Rgba;
                (byte, byte, byte)? colour = p[at + 3] != 0 ? white ? Ink : (p[at], p[at + 1], p[at + 2])
                    : font.Shadow is { } shadow && shadow.Rgba[at + 3] != 0 ? Outline : null;
                if (colour is { } rgb)
                {
                    picture.Fill(left + (x * scale), top + (y * scale), scale, scale, rgb);
                }
            }
        }
    }

    // an RGBA picture filled with a ground colour
    // new: a chart's RGBA picture while it is drawn
    private sealed class Picture
    {
        public Picture(int width, int height, (byte R, byte G, byte B) ground)
        {
            (Width, Height, Rgba) = (width, height, new byte[width * height * 4]);
            Fill(0, 0, width, height, ground);
        }

        public int Width { get; }

        public int Height { get; }

        public byte[] Rgba { get; }

        public void Fill(int x0, int y0, int w, int h, (byte R, byte G, byte B) colour)
        {
            for (var y = Math.Max(0, y0); y < Math.Min(Height, y0 + h); y++)
            {
                for (var x = Math.Max(0, x0); x < Math.Min(Width, x0 + w); x++)
                {
                    var at = ((y * Width) + x) * 4;
                    (Rgba[at], Rgba[at + 1], Rgba[at + 2], Rgba[at + 3]) = (colour.R, colour.G, colour.B, 255);
                }
            }
        }

        // a cell's frame: its top row and left column
        public void Frame(int x0, int y0, int w, int h)
        {
            Fill(x0, y0, w, 1, (120, 110, 90));
            Fill(x0, y0, 1, h, (120, 110, 90));
        }
    }
}

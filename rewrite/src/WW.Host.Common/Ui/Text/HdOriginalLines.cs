using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>
/// "HD original": the player's own bitmap glyphs, made on their machine at run time (nothing of the game is shipped).
/// A line is composed at the font's own pixels exactly as the bitmap path lays it, scaled up edge-aware (Scale2x three times: 8x; the glyphs' diagonals
/// become smooth steps, straight edges stay sharp), then averaged down to the canvas's window pixels (4 x 4 samples a pixel), and drawn 1:1 in the bitmap
/// line's place. The colours, the baked shadows and outlines, the widths, the spacing and the line breaks are the original's. Each line is made once and
/// kept (a bounded cache: emptied when it grows past a few thousand lines).
/// </summary>
// new: not in the original (the original draws its bitmap fonts 1:1 at 640 x 480: Font_DrawString_, font.c)
internal sealed class HdOriginalLines
{
    private const int MostLines = 4096;
    private readonly Dictionary<(FontImage Font, string Line, bool Shadow, int Width, int Height), TextureImage> _made = [];

    /// <summary>Draws a line of the font's glyph strip (<paramref name="strip"/>: its picture or its outline plane) with its top left at (x, y).</summary>
    public void Draw(ICanvas canvas, UiPlacement place, FontImage font, TextureImage strip, string line, float x, int y, (byte R, byte G, byte B) tint, float narrow = 1f)
    {
        if (line.Length == 0)
        {
            return;
        }
        // one pixel of room round the line, so the smoothing has edges to work on; narrowed across (a language pack's line wider than its box) at the window's pixels
        var (w, h) = (font.Width(line) + 2, font.Height + 2);
        Draw(canvas, font, strip, line, place.ToCanvas(x - narrow, y - 1, x + ((w - 1) * narrow), y - 1 + h), tint);
    }

    /// <summary>
    /// The same at a canvas place (its glyphs' top left, canvas pixels; each of the font's pixels <see cref="UiPlacement.Scale"/> canvas pixels): an HD
    /// line's symbol the face has no letter for (the original's arrows, its caret), drawn from the original font.
    /// </summary>
    public void DrawAt(ICanvas canvas, UiPlacement place, FontImage font, TextureImage strip, string line, float x, float y, (byte R, byte G, byte B) tint)
    {
        if (line.Length == 0)
        {
            return;
        }
        var (w, h, s) = (font.Width(line) + 2, font.Height + 2, place.Scale);
        Draw(canvas, font, strip, line, (x - s, y - s, x - s + (w * s), y - s + (h * s)), tint);
    }

    // the line smoothed into a canvas rectangle (its one pixel of room included), made once a size
    private void Draw(ICanvas canvas, FontImage font, TextureImage strip, string line, (float X0, float Y0, float X1, float Y1) at, (byte R, byte G, byte B) tint)
    {
        var (w, h) = (font.Width(line) + 2, font.Height + 2);
        var (x0, y0, x1, y1) = at;
        var density = canvas.Density;
        var (left, top) = (MathF.Round(x0 * density), MathF.Round(y0 * density));
        var (ow, oh) = ((int)MathF.Round(x1 * density) - (int)left, (int)MathF.Round(y1 * density) - (int)top);
        if (ow <= 0 || oh <= 0)
        {
            return;
        }
        var key = (font, line, strip != font.Picture, ow, oh);
        if (!_made.TryGetValue(key, out var picture))
        {
            if (_made.Count >= MostLines)
            {
                _made.Clear();
            }
            var big = Compose(font, strip, line, w, h);
            for (var i = 0; i < 3; i++)
            {
                big = Scale2x(big, w << i, h << i);
            }
            picture = Down(big, w * 8, h * 8, ow, oh);
            _made[key] = picture;
        }
        canvas.Image(picture, 0, 0, ow, oh, left / density, top / density, (left + ow) / density, (top + oh) / density, tint, Sampling.Nearest);
    }

    // the line at the font's own pixels (one RGBA word a pixel), as SkinWriter lays its glyphs
    private static uint[] Compose(FontImage font, TextureImage strip, string line, int w, int h)
    {
        var px = new uint[w * h];
        var pen = 1;
        foreach (var c in line)
        {
            var glyph = font.Glyph(c);
            for (var gy = 0; gy < font.Height; gy++)
            {
                for (var gx = 0; gx < font.Widths[glyph]; gx++)
                {
                    var i = ((gy * strip.Width) + font.Left[glyph] + gx) * 4;
                    px[((gy + 1) * w) + pen + gx] = strip.Rgba[i] | ((uint)strip.Rgba[i + 1] << 8) | ((uint)strip.Rgba[i + 2] << 16) | ((uint)strip.Rgba[i + 3] << 24);
                }
            }
            pen += font.Widths[glyph] + font.Spacing;
        }
        return px;
    }

    // Scale2x (EPX): each pixel becomes four, a corner taking a neighbour's colour where two neighbours agree and the others differ
    private static uint[] Scale2x(uint[] a, int w, int h)
    {
        var o = new uint[w * h * 4];
        uint At(int x, int y) => a[(Math.Clamp(y, 0, h - 1) * w) + Math.Clamp(x, 0, w - 1)];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (p, up, right, left, down) = (At(x, y), At(x, y - 1), At(x + 1, y), At(x - 1, y), At(x, y + 1));
                var row = 2 * y * 2 * w;
                o[row + (2 * x)] = left == up && left != down && up != right ? up : p;
                o[row + (2 * x) + 1] = up == right && up != left && right != down ? right : p;
                o[row + (2 * w) + (2 * x)] = down == left && down != right && left != up ? left : p;
                o[row + (2 * w) + (2 * x) + 1] = right == down && right != up && down != left ? down : p;
            }
        }
        return o;
    }

    // the 8x line averaged down to the window's pixels (4 x 4 samples a pixel, weighted by alpha so the edges keep the glyph's colour)
    private static TextureImage Down(uint[] big, int bw, int bh, int ow, int oh)
    {
        var rgba = new byte[ow * oh * 4];
        for (var y = 0; y < oh; y++)
        {
            for (var x = 0; x < ow; x++)
            {
                float r = 0, g = 0, b = 0, al = 0;
                for (var sy = 0; sy < 4; sy++)
                {
                    for (var sx = 0; sx < 4; sx++)
                    {
                        var by = Math.Min(bh - 1, (int)((y + ((sy + 0.5f) / 4)) * bh / oh));
                        var bx = Math.Min(bw - 1, (int)((x + ((sx + 0.5f) / 4)) * bw / ow));
                        var c = big[(by * bw) + bx];
                        var ca = (c >> 24) / 255f;
                        (r, g, b, al) = (r + ((c & 0xFF) * ca), g + (((c >> 8) & 0xFF) * ca), b + (((c >> 16) & 0xFF) * ca), al + ca);
                    }
                }
                var i = ((y * ow) + x) * 4;
                if (al > 0)
                {
                    (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(r / al), (byte)(g / al), (byte)(b / al), (byte)(al / 16 * 255));
                }
            }
        }
        return new TextureImage(ow, oh, rgba);
    }
}

using WW.Fonts;
using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>
/// A 2D surface the overlay and the screens are drawn on, in its own pixels (top left 0, 0): the software picture (<see cref="FramebufferCanvas"/>) or the GPU's
/// quads (<c>GpuCanvas</c>). The painters say what to draw; each canvas draws it its own way.
/// </summary>
// new: no original counterpart; the one drawing interface of the host's 2D painters
// The original's canvas fills and blits (menu.c) draw its 640 x 480 picture pixel by pixel; the product's own renderer does this through this interface
// (its fills, shades, pictures and letters), drawn by the GPU or the software canvas:
// orig: MyClip_, D6_Canvas_Line_, D6_Canvas_OutLArea_, D6_Canvas_ClearZBuffer_ (menu.c): our renderer's own
// orig: D6_Canvas_FillArea_, D6_Canvas_FillArea16_, D6_Canvas_FillPattern16_ (menu.c): our renderer's own fills
// orig: D6_Canvas_ShadeArea16_, D6_Canvas_WhiteArea16_, D6_Canvas_ColorArea16_ (menu.c): our renderer's own shades
// orig: D6_Canvas_SaveArea_, D6_Bitmap_DrawArea16_, D6_Bitmap_XDrawArea16_ (menu.c): our renderer's own pictures
// orig: D6_Bitmap_ScaleDrawArea8PalLight_, D6_Bitmap_DrawArea8PalLight_ (menu.c): our renderer's own pictures
// orig: D6_Bitmap_ScaleXDrawArea8PalLight_, D6_Bitmap_XDrawArea8PalLight_ (menu.c): our renderer's own pictures
// orig: D6_Bitmap_Draw16_, D6_Bitmap_XDraw16_, D6_Bitmap_ScaleXDraw16_, DrawBmp16_ (menu.c): our own pictures
internal interface ICanvas
{
    /// <summary>Width in the canvas's pixels.</summary>
    int Width { get; }

    /// <summary>Height in the canvas's pixels.</summary>
    int Height { get; }

    /// <summary>Fills the whole canvas with one colour.</summary>
    void Clear((byte R, byte G, byte B) colour);

    /// <summary>Fills a rectangle, both corners included.</summary>
    void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour);

    /// <summary>Darkens a rectangle towards a colour (three parts of the colour to one of what is there), so text reads over the scene.</summary>
    void Shade(int x, int y, int width, int height, (byte R, byte G, byte B) colour);

    /// <summary>Takes an amount off each colour of what is drawn in a rectangle, both corners included, down to black (a fade to black's step).</summary>
    void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount);

    /// <summary>Darkens what is drawn in a rectangle, both corners included, to <paramref name="keep"/> of its colour (0 black, 1 unchanged: a fade from black's step).</summary>
    void Dim(int x0, int y0, int x1, int y1, float keep);

    /// <summary>Writes text with the stand-in font (<see cref="PixelFont"/>), its top left at a pixel; letters beyond the canvas are cut.</summary>
    void Write(string text, int x, int y, (byte R, byte G, byte B) colour);

    /// <summary>
    /// Draws the part (<paramref name="sx"/>, <paramref name="sy"/>, <paramref name="sw"/> x <paramref name="sh"/>) of a picture over the canvas rectangle
    /// [x0, x1) x [y0, y1) (canvas pixels, fractions allowed), its colours multiplied by <paramref name="tint"/> (white leaves them), see-through where its alpha
    /// is 0; <paramref name="sampling"/> says how it is filtered when enlarged (a canvas that has no upscaler draws
    /// <see cref="Sampling.Fsr"/> sharp). The filter reads the part's own texels only, never its neighbours in the picture.
    /// </summary>
    void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling);

    /// <summary>
    /// Draws the whole of a picture whose pixels change from frame to frame (a movie's picture, one image filled again for each frame) over the canvas
    /// rectangle [x0, x1) x [y0, y1); a canvas that keeps a copy of each picture it draws refreshes this one's instead of keeping a copy a frame.
    /// </summary>
    void Frame(TextureImage picture, float x0, float y0, float x1, float y1, Sampling sampling) =>
        Image(picture, 0, 0, picture.Width, picture.Height, x0, y0, x1, y1, (255, 255, 255), sampling);

    /// <summary>Window pixels across one canvas pixel (1 for the software picture; the GPU canvas's is its scale): the HD text is rasterised at window pixels.</summary>
    float Density => 1;

    /// <summary>
    /// Draws a run of HD interface text (laid out by <see cref="TextLayout"/>: the canvas decides nothing) at the canvas's window pixels: the shared glyph
    /// atlas's quads (<see cref="GlyphAtlas"/>), each 1:1, through <see cref="Image"/> with the nearest texel. A canvas with its own glyph machinery draws the
    /// same glyphs at the same pens.
    /// </summary>
    void Text(TextRun run)
    {
        foreach (var q in GlyphAtlas.Shared.Quads(run, Density))
        {
            Image(q.Page.Image, q.SX, q.SY, q.SW, q.SH, q.X0, q.Y0, q.X1, q.Y1, q.Colour, Sampling.Nearest);
        }
    }

    /// <summary>
    /// The steered member's body, as the renderer draws it this frame (a small view of its model), into this rectangle; a canvas without a 3D renderer
    /// behind it draws nothing there.
    /// </summary>
    void Body(float x0, float y0, float x1, float y1)
    {
    }

    /// <summary>The world as the scene's camera sees it, small, into this rectangle (the sheet's view of the world); a canvas without a 3D renderer draws nothing.</summary>
    void View(float x0, float y0, float x1, float y1)
    {
    }

    /// <summary>
    /// A screen's 3D picture named <paramref name="name"/> (a <c>PanelValues.Models</c> entry: a building's keeper, a member's model), as the renderer draws
    /// it this frame, into this rectangle; a canvas without a 3D renderer behind it draws nothing there (the screen's backdrop shows).
    /// </summary>
    void Model(string name, Runner.Screens.ScreenModel model, float x0, float y0, float x1, float y1)
    {
    }
}

/// <summary>How a canvas filters a picture it draws larger (or smaller) than its texels.</summary>
// new: no original counterpart (the original draws its 640 x 480 picture 1:1; the host's display settings)
internal enum Sampling
{
    /// <summary>The nearest texel: blocks at any scale, uneven at a fractional one.</summary>
    Nearest,

    /// <summary>Bilinear: even, soft at every scale.</summary>
    Smooth,

    /// <summary>Sharp-bilinear (<see cref="SharpBilinear"/>): each texel's colour flat, the step between two texels blended over one window pixel.</summary>
    Sharp,


    /// <summary>AMD FidelityFX Super Resolution 1, EASU then RCAS (GPU only; others draw it sharp).</summary>
    Fsr,
}

/// <summary>
/// Sharp-bilinear's sampling position: the picture sampled bilinearly at a moved position. Inside a texel the position stays at its middle (the texel's
/// colour, as the nearest texel gives it); only within 0.5 / k texels of a texel's edge does it cross the edge, k times as fast, so the step between two
/// texels is blended over one window pixel. k is the scale itself (window pixels a texel, at least 1); libretro's sharp-bilinear shaders take its whole
/// part, which is the two-step form (enlarge by the largest whole factor with the nearest texel, the rest bilinearly): below 2x that is 1, plain bilinear,
/// no sharper than smooth where it matters most (1280 x 720 draws the interface at 1.5x). At a whole-number scale both are the nearest texel. The GPU's shader
/// (Shaders/canvas.hlsli, SharpTexel) does the same sum.
/// </summary>
// new: no original counterpart; written from the definition of libretro's pixel-art-scaling/sharp-bilinear (Themaister, public domain), k unrounded
internal static class SharpBilinear
{
    /// <summary>The texel position (texel centres at n + 0.5) to sample bilinearly instead of <paramref name="texel"/>, at <paramref name="pixelsPerTexel"/>.</summary>
    public static float Remap(float texel, float pixelsPerTexel)
    {
        var k = MathF.Max(1f, pixelsPerTexel);
        var centre = MathF.Floor(texel) + 0.5f;
        var offset = texel - centre;                         // -0.5 to 0.5
        var region = 0.5f - (0.5f / k);                      // the texel's flat middle, either side
        return centre + ((offset - Math.Clamp(offset, -region, region)) * k);
    }
}

/// <summary>The canvas of the software picture: every call writes the picture's pixels.</summary>
/// <param name="picture">The picture drawn on.</param>
// new: no original counterpart; the pixel loops the painters had, behind the canvas interface
internal sealed class FramebufferCanvas(Framebuffer picture) : ICanvas
{
    /// <inheritdoc />
    public int Width => picture.Width;

    /// <inheritdoc />
    public int Height => picture.Height;

    /// <inheritdoc />
    public void Clear((byte R, byte G, byte B) colour) => picture.Clear(colour.R, colour.G, colour.B);

    /// <inheritdoc />
    public void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour)
    {
        for (var y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
        {
            for (var x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
            {
                Plot(x, y, colour);
            }
        }
    }

    /// <inheritdoc />
    public void Shade(int x0, int y0, int width, int height, (byte R, byte G, byte B) colour)
    {
        var rgba = picture.Rgba;
        for (var y = Math.Max(0, y0); y < Math.Min(Height, y0 + height); y++)
        {
            for (var x = Math.Max(0, x0); x < Math.Min(Width, x0 + width); x++)
            {
                var i = ((y * Width) + x) * 4;
                rgba[i] = (byte)((rgba[i] + colour.R * 3) / 4);
                rgba[i + 1] = (byte)((rgba[i + 1] + colour.G * 3) / 4);
                rgba[i + 2] = (byte)((rgba[i + 2] + colour.B * 3) / 4);
            }
        }
    }

    /// <inheritdoc />
    public void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount) =>
        Each(x0, y0, x1, y1, (rgba, i) => (rgba[i], rgba[i + 1], rgba[i + 2]) =
            ((byte)Math.Max(0, rgba[i] - amount.R), (byte)Math.Max(0, rgba[i + 1] - amount.G), (byte)Math.Max(0, rgba[i + 2] - amount.B)));

    /// <inheritdoc />
    public void Dim(int x0, int y0, int x1, int y1, float keep) =>
        Each(x0, y0, x1, y1, (rgba, i) => (rgba[i], rgba[i + 1], rgba[i + 2]) = ((byte)(rgba[i] * keep), (byte)(rgba[i + 1] * keep), (byte)(rgba[i + 2] * keep)));

    // a change of every pixel of a rectangle (both corners included) inside the picture, by its first byte's index
    private void Each(int x0, int y0, int x1, int y1, Action<byte[], int> change)
    {
        for (var y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
        {
            for (var x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
            {
                change(picture.Rgba, ((y * Width) + x) * 4);
            }
        }
    }

    /// <inheritdoc />
    public void Write(string text, int x, int y, (byte R, byte G, byte B) colour)
    {
        foreach (var c in text)
        {
            var columns = PixelFont.Glyph(c);
            for (var col = 0; col < PixelFont.Width; col++)
            {
                for (var row = 0; row < PixelFont.Height; row++)
                {
                    if ((columns[col] >> row & 1) != 0)
                    {
                        Plot(x + col, y + row, colour);
                    }
                }
            }
            x += PixelFont.Advance;
        }
    }

    /// <inheritdoc />
    /// <remarks>The software canvas has no upscaler: <see cref="Sampling.Fsr"/> is drawn <see cref="Sampling.Sharp"/>.</remarks>
    public void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling)
    {
        if (sw <= 0 || sh <= 0 || x1 <= x0 || y1 <= y0)
        {
            return;
        }
        var (left, top) = ((int)MathF.Ceiling(x0 - 0.5f), (int)MathF.Ceiling(y0 - 0.5f));
        var (right, bottom) = ((int)MathF.Ceiling(x1 - 0.5f), (int)MathF.Ceiling(y1 - 0.5f));
        var (columns, rows) = ((Math.Max(0, left), Math.Min(Width, right)), (Math.Max(0, top), Math.Min(Height, bottom)));
        if (columns.Item1 >= columns.Item2 || rows.Item1 >= rows.Item2)
        {
            return;
        }
        if (sampling == Sampling.Nearest)
        {
            Nearest(image, sx, sy, sw, sh, x0, y0, x1, y1, tint, columns, rows);
            return;
        }
        // bilinear (smooth) or sharp-bilinear: each canvas column's and row's two texels of the part and the second one's weight
        var (pixelsPerTexelX, pixelsPerTexelY) = ((x1 - x0) / sw, (y1 - y0) / sh);
        var across = Taps(columns, x0, sw, pixelsPerTexelX, sampling);
        var down = Taps(rows, y0, sh, pixelsPerTexelY, sampling);
        var (source, rgba) = (image.Rgba, picture.Rgba);
        for (var y = rows.Item1; y < rows.Item2; y++)
        {
            var (ty0, ty1, wy) = down[y - rows.Item1];
            var (row0, row1) = ((sy + ty0) * image.Width, (sy + ty1) * image.Width);
            for (var x = columns.Item1; x < columns.Item2; x++)
            {
                var (tx0, tx1, wx) = across[x - columns.Item1];
                // the four texels by their weights, the colour weighted by alpha too (a see-through texel's colour does not bleed in)
                int a = (row0 + sx + tx0) * 4, b = (row0 + sx + tx1) * 4, c = (row1 + sx + tx0) * 4, d = (row1 + sx + tx1) * 4;
                float wa = (1 - wx) * (1 - wy) * source[a + 3], wb = wx * (1 - wy) * source[b + 3], wc = (1 - wx) * wy * source[c + 3], wd = wx * wy * source[d + 3];
                var alpha = wa + wb + wc + wd;            // 0 to 255
                if (alpha < 0.5f)
                {
                    continue;
                }
                var to = ((y * Width) + x) * 4;
                for (var k = 0; k < 3; k++)
                {
                    var colour = ((source[a + k] * wa) + (source[b + k] * wb) + (source[c + k] * wc) + (source[d + k] * wd)) / alpha;
                    var tinted = colour * (k == 0 ? tint.R : k == 1 ? tint.G : tint.B) / 255f;
                    rgba[to + k] = (byte)Math.Clamp(((tinted * alpha) + (rgba[to + k] * (255 - alpha))) / 255f + 0.5f, 0, 255);
                }
                rgba[to + 3] = 255;
            }
        }
    }

    // each canvas pixel of a span (first, end) its two texels of a part sw texels long drawn from canvas position x0, pixelsPerTexel apart, and the second's weight
    private static (int T0, int T1, float W)[] Taps((int First, int End) span, float x0, int sw, float pixelsPerTexel, Sampling sampling)
    {
        var taps = new (int, int, float)[span.End - span.First];
        for (var p = span.First; p < span.End; p++)
        {
            var texel = (p + 0.5f - x0) / pixelsPerTexel;
            if (sampling != Sampling.Smooth)
            {
                texel = SharpBilinear.Remap(texel, pixelsPerTexel);
            }
            var u = Math.Clamp(texel - 0.5f, 0, sw - 1);
            var t0 = Math.Min((int)u, sw - 1);
            taps[p - span.First] = (t0, Math.Min(t0 + 1, sw - 1), u - t0);
        }
        return taps;
    }

    // the nearest texel of the part under each pixel's centre
    private void Nearest(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint,
        (int First, int End) columns, (int First, int End) rows)
    {
        var source = image.Rgba;
        var rgba = picture.Rgba;
        for (var y = rows.First; y < rows.End; y++)
        {
            var ty = sy + Math.Min(sh - 1, (int)((y + 0.5f - y0) * sh / (y1 - y0)));
            for (var x = columns.First; x < columns.End; x++)
            {
                var tx = sx + Math.Min(sw - 1, (int)((x + 0.5f - x0) * sw / (x1 - x0)));
                var from = ((ty * image.Width) + tx) * 4;
                var alpha = source[from + 3];
                if (alpha == 0)
                {
                    continue;
                }
                var to = ((y * Width) + x) * 4;
                for (var c = 0; c < 3; c++)
                {
                    var tinted = source[from + c] * (c == 0 ? tint.R : c == 1 ? tint.G : tint.B) / 255;
                    rgba[to + c] = (byte)(((tinted * alpha) + (rgba[to + c] * (255 - alpha))) / 255);
                }
                rgba[to + 3] = 255;
            }
        }
    }

    private void Plot(int x, int y, (byte R, byte G, byte B) c)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return;
        }
        var i = ((y * Width) + x) * 4;
        picture.Rgba[i] = c.R;
        picture.Rgba[i + 1] = c.G;
        picture.Rgba[i + 2] = c.B;
        picture.Rgba[i + 3] = 255;
    }
}

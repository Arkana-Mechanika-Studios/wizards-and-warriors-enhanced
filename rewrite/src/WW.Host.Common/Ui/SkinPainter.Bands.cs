using System.Runtime.CompilerServices;
using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

// The window's sides beside a 4:3 screen (a building, a menu, the load screen, the character creation, the sheet): the screen's own largest picture
// enlarged to cover the window, blurred and darkened, drawn only outside the screen, with a thin dark edge along the screen's sides. Black with the setting off.
// new: no original counterpart; the original's screen fills its 640 x 480 display
internal sealed partial class SkinPainter
{
    // the blur: the picture reduced to at most 48 columns, then enlarged 8 times between its texels (smooth on every canvas, the software one samples the
    // nearest texel); the darkening's tint; the edge's width in canvas pixels
    private const int BlurColumns = 48, BlurEnlarge = 8, EdgeWidth = 2;
    private static readonly (byte R, byte G, byte B) BandTint = (96, 96, 96), Edge = (16, 14, 12);
    private readonly ConditionalWeakTable<TextureImage, Dictionary<(int, int, int, int), TextureImage>> _blurred = [];

    /// <summary>The sides beside a 4:3 screen show its picture blurred (the display settings' side bands, live); off, they stay black.</summary>
    public bool BlurredBands { get; set; }

    // the bands beside the screen's place on the canvas, from the screen's largest picture; nothing when the screen fills the canvas
    private void Bands(ICanvas canvas, UiPlacement place, Shown shown, (byte R, byte G, byte B) background)
    {
        var (x0, y0, x1, y1) = place.ToCanvas(0, 0, place.Columns, UiPlacement.ScreenHeight);
        var (left, top, right, bottom) = ((int)MathF.Floor(x0), (int)MathF.Floor(y0), (int)MathF.Ceiling(x1), (int)MathF.Ceiling(y1));
        if (!BlurredBands || place.Anchored || (left < 1 && top < 1 && right >= canvas.Width && bottom >= canvas.Height) || Largest(shown) is not { } picture)
        {
            return;
        }
        var small = Blurred(picture);
        var whole = (0, 0, canvas.Width, canvas.Height);
        foreach (var rect in new[] { (0, 0, left, canvas.Height), (right, 0, canvas.Width, canvas.Height), (left, 0, right, top), (left, bottom, right, canvas.Height) })
        {
            Cover(canvas, small, whole, rect);
        }
        // the band's texels reach past it: what lies under the screen's own place is the screen's background again
        canvas.Fill(Math.Max(0, left), Math.Max(0, top), Math.Min(canvas.Width, right) - 1, Math.Min(canvas.Height, bottom) - 1, background);
        if (left >= EdgeWidth)
        {
            canvas.Fill(left - EdgeWidth, Math.Max(0, top), left - 1, Math.Min(canvas.Height, bottom) - 1, Edge);
            canvas.Fill(right, Math.Max(0, top), right + EdgeWidth - 1, Math.Min(canvas.Height, bottom) - 1, Edge);
        }
        if (top >= EdgeWidth)
        {
            canvas.Fill(Math.Max(0, left), top - EdgeWidth, Math.Min(canvas.Width, right) - 1, top - 1, Edge);
            canvas.Fill(Math.Max(0, left), bottom, Math.Min(canvas.Width, right) - 1, bottom + EdgeWidth - 1, Edge);
        }
    }

    // the small picture enlarged to cover the canvas rectangle <over> (centred), drawn into <rect> only, tinted; the part of the picture that covers rect is
    // drawn from whole texels (the texel rows and columns that cover it, or with <inside> those inside it)
    private static void Cover(ICanvas canvas, TextureImage small, (int X0, int Y0, int X1, int Y1) over, (int X0, int Y0, int X1, int Y1) rect, bool inside = false)
    {
        var (width, height) = (over.X1 - over.X0, over.Y1 - over.Y0);
        var scale = Math.Max(width / (float)small.Width, height / (float)small.Height);
        var (ox, oy) = (over.X0 + ((width - (small.Width * scale)) / 2), over.Y0 + ((height - (small.Height * scale)) / 2));
        var (bx0, by0, bx1, by1) = rect;
        if (bx1 <= bx0 || by1 <= by0)
        {
            return;
        }
        var (sx0, sy0) = ((int)MathF.Floor((bx0 - ox) / scale), (int)MathF.Floor((by0 - oy) / scale));
        var (sx1, sy1) = ((int)MathF.Ceiling((bx1 - ox) / scale), (int)MathF.Ceiling((by1 - oy) / scale));
        if (inside)
        {
            // only the texels inside rect (a sliver under a texel wide is left): nothing drawn past rect
            (sx0, sy0, sx1, sy1) = ((int)MathF.Ceiling((bx0 - ox) / scale), (int)MathF.Ceiling((by0 - oy) / scale), (int)MathF.Floor((bx1 - ox) / scale), (int)MathF.Floor((by1 - oy) / scale));
        }
        (sx0, sy0, sx1, sy1) = (Math.Clamp(sx0, 0, small.Width - 1), Math.Clamp(sy0, 0, small.Height - 1), Math.Clamp(sx1, sx0 + 1, small.Width), Math.Clamp(sy1, sy0 + 1, small.Height));
        canvas.Image(small, sx0, sy0, sx1 - sx0, sy1 - sy0, ox + (sx0 * scale), oy + (sy0 * scale), ox + (sx1 * scale), oy + (sy1 * scale), BandTint, Sampling.Smooth);
    }

    // the screen's largest picture: its backdrop's, its set's, or its view's (the town's panorama frame)
    private SkinImage? Largest(Shown shown)
    {
        var skin = Pictures.Skin.Screen(shown.Name);
        var (set, frame) = (_set, _frame);
        (_set, _frame) = (shown.Set, shown.Picture);
        var images = skin.Backdrop.Concat(Set(skin, shown)).Select(p => Pictures.Picture(p.Picture)).ToList();
        foreach (var e in shown.Elements.Where(e => e.Kind == nameof(HostApi.ScreenElementKind.View)))
        {
            if (skin.Rule(e.Command, e.Argument, e.Kind, shown.Set, e.Variant) is { Up.Length: > 0 } rule)
            {
                images.Add(Pictures.Picture(rule.Up, shown.Set + 1, shown.Picture));
            }
        }
        (_set, _frame) = (set, frame);
        return images.OfType<SkinImage>().Where(i => i.Width > 0 && i.Height > 0).MaxBy(i => i.Width * i.Height);
    }

    // the picture's part reduced by whole boxes of texels (each the mean of its box) to at most BlurColumns columns; kept per picture
    private TextureImage Blurred(SkinImage part)
    {
        var key = (part.X, part.Y, part.Width, part.Height);
        var kept = _blurred.GetOrCreateValue(part.Image);
        if (kept.TryGetValue(key, out var small))
        {
            return small;
        }
        var box = Math.Max(1, (part.Width + BlurColumns - 1) / BlurColumns);
        var (width, height) = (Math.Max(1, part.Width / box), Math.Max(1, part.Height / box));
        var rgba = new byte[width * height * 4];
        var source = part.Image;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (r, g, b, n) = (0, 0, 0, 0);
                for (var dy = 0; dy < box; dy++)
                {
                    for (var dx = 0; dx < box; dx++)
                    {
                        var at = (((part.Y + (y * box) + dy) * source.Width) + part.X + (x * box) + dx) * 4;
                        if (at + 3 < source.Rgba.Length && source.Rgba[at + 3] > 0)
                        {
                            (r, g, b, n) = (r + source.Rgba[at], g + source.Rgba[at + 1], b + source.Rgba[at + 2], n + 1);
                        }
                    }
                }
                var to = ((y * width) + x) * 4;
                n = Math.Max(1, n);
                (rgba[to], rgba[to + 1], rgba[to + 2], rgba[to + 3]) = ((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
            }
        }
        small = Enlarged(width, height, rgba);
        kept[key] = small;
        return small;
    }

    // a small picture enlarged BlurEnlarge times, each new texel read between the four nearest (bilinear)
    private static TextureImage Enlarged(int width, int height, byte[] rgba)
    {
        var (w, h) = (width * BlurEnlarge, height * BlurEnlarge);
        var enlarged = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            var fy = Math.Clamp(((y + 0.5f) / BlurEnlarge) - 0.5f, 0, height - 1);
            var (y0, ty) = ((int)fy, fy - (int)fy);
            var y1 = Math.Min(y0 + 1, height - 1);
            for (var x = 0; x < w; x++)
            {
                var fx = Math.Clamp(((x + 0.5f) / BlurEnlarge) - 0.5f, 0, width - 1);
                var (x0, tx) = ((int)fx, fx - (int)fx);
                var x1 = Math.Min(x0 + 1, width - 1);
                for (var c = 0; c < 3; c++)
                {
                    float At(int ax, int ay) => rgba[(((ay * width) + ax) * 4) + c];
                    var top = At(x0, y0) + ((At(x1, y0) - At(x0, y0)) * tx);
                    var bottom = At(x0, y1) + ((At(x1, y1) - At(x0, y1)) * tx);
                    enlarged[(((y * w) + x) * 4) + c] = (byte)(top + ((bottom - top) * ty));
                }
                enlarged[(((y * w) + x) * 4) + 3] = 255;
            }
        }
        return new TextureImage(w, h, enlarged);
    }
}

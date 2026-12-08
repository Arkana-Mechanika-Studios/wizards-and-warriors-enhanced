using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>A page of the glyph atlas: white texels whose alpha is a glyph's coverage, and a version that grows each time a glyph is added to it.</summary>
// new: no original counterpart; the project's design notes (the glyph atlas)
internal sealed class GlyphPage(int size)
{
    /// <summary>The page's picture (RGBA: white, alpha the coverage).</summary>
    public TextureImage Image { get; } = new(size, size, new byte[size * size * 4]);

    /// <summary>Grows each time the page's pixels change (a GPU copy is made again when it differs).</summary>
    public int Version { get; set; }
}

/// <summary>One glyph of a run as a canvas draws it: the atlas page's part and the canvas rectangle it covers (1:1 at the canvas's window pixels), its colour.</summary>
/// <param name="Page">The atlas page.</param>
/// <param name="SX">The part's left in the page.</param>
/// <param name="SY">Its top.</param>
/// <param name="SW">Its width.</param>
/// <param name="SH">Its height.</param>
/// <param name="X0">The canvas rectangle's left.</param>
/// <param name="Y0">Its top.</param>
/// <param name="X1">Its right (excluded).</param>
/// <param name="Y1">Its bottom (excluded).</param>
/// <param name="Colour">The colour the white texels take.</param>
// new: no original counterpart
internal readonly record struct GlyphQuad(GlyphPage Page, int SX, int SY, int SW, int SH, float X0, float Y0, float X1, float Y1, (byte R, byte G, byte B) Colour);

/// <summary>
/// The glyphs of the HD interface text, rasterised at the window's pixels and kept in pages: a glyph at one pixel
/// size, squeeze and quarter-pixel pen position, plain (the fill), grown by a disc (an outline) or moved down and right and merged (a drop shadow, sharp and
/// opaque as the original's). Coverage gets a contrast curve (coverage^0.8: light text on the dark interface reads thin otherwise). Both canvases (the
/// software and the GPU) draw the same quads from it, so their pictures agree but for blending's rounding. Shared by every canvas; when its pages are full
/// (a few window sizes' glyphs) it starts afresh. Thread-safe.
/// </summary>
// new: no original counterpart; the rasterising half of the HD text (the layout's half is TextLayout)
internal sealed class GlyphAtlas
{
    private const int PageSize = 1024;
    private const int MaxPages = 6;
    private const int Bins = 4;                 // quarter-pixel pen positions
    private const float Contrast = 0.8f;
    private readonly Dictionary<Key, Entry> _entries = [];
    private readonly List<GlyphPage> _pages = [];
    private readonly List<Shelf> _shelves = [];
    private readonly object _lock = new();
    private int _used;                          // pages in use (the rest emptied by a fresh start)

    /// <summary>The atlas every canvas draws from.</summary>
    public static GlyphAtlas Shared { get; } = new();

    // a glyph's entry: what was rasterised (face, size and squeeze in quarter pixels and 64ths, pen bin, glyph, layer and its width or depth)
    // new: no original counterpart
    private readonly record struct Key(TextFace Face, int Size, int Squeeze, int Bin, int Glyph, Layer Layer, int Effect);

    // where a rasterised glyph lies in a page and its box from the pen on the baseline (window pixels)
    // new: no original counterpart
    private sealed record Entry(GlyphPage? Page, int X, int Y, int Width, int Height, int Left, int Top);

    // a shelf of a page: its top, height and how far it is filled
    // new: no original counterpart
    private sealed class Shelf(GlyphPage page, int top, int height)
    {
        public GlyphPage Page { get; } = page;
        public int Top { get; } = top;
        public int Height { get; } = height;
        public int Filled { get; set; }
    }

    // a glyph's layers, drawn in this order
    // new: no original counterpart
    private enum Layer
    {
        Shadow,
        Outline,
        Fill,
    }

    /// <summary>
    /// The quads that draw a run on a canvas whose pixel is <paramref name="density"/> window pixels: the shadow's, then the outline's, then the fill's,
    /// each glyph's box on whole window pixels (the pen's fraction by its quarter-pixel bin), cut to the run's clip.
    /// </summary>
    public List<GlyphQuad> Quads(TextRun run, float density)
    {
        var quads = new List<GlyphQuad>();
        var paint = run.Paint;
        var size = Math.Max(1, (int)MathF.Round(run.Size * density * 4));
        var squeeze = (int)MathF.Round(run.Squeeze * 64);
        var baseline = (int)MathF.Round(run.Baseline.Y * density);
        var clip = ((int)MathF.Round(run.Clip.Left * density), (int)MathF.Round(run.Clip.Top * density),
            (int)MathF.Round(run.Clip.Right * density), (int)MathF.Round(run.Clip.Bottom * density));
        lock (_lock)
        {
            if (paint.Shadow is { } shadow)
            {
                Layered(quads, run, density, size, squeeze, baseline, clip, Layer.Shadow, Math.Max(1, (int)MathF.Round(paint.ShadowDepth * density)), shadow);
            }
            if (paint.Outline is { } outline)
            {
                Layered(quads, run, density, size, squeeze, baseline, clip, Layer.Outline, Math.Max(4, (int)MathF.Round(paint.OutlineWidth * density * 4)), outline);
            }
            if (paint.Fill is { } fill)
            {
                Layered(quads, run, density, size, squeeze, baseline, clip, Layer.Fill, 0, fill);
            }
        }
        return quads;
    }

    /// <summary>
    /// The window-pixel rectangle a run's ink covers before its clip (every layer), or null when it has no ink: the test that no letter is cut.
    /// </summary>
    public (int Left, int Top, int Right, int Bottom)? Ink(TextRun run, float density)
    {
        var unclipped = run with { Clip = (float.MinValue / 4, float.MinValue / 4, float.MaxValue / 4, float.MaxValue / 4) };
        var quads = Quads(unclipped, density);
        if (quads.Count == 0)
        {
            return null;
        }
        return ((int)MathF.Round(quads.Min(q => q.X0) * density), (int)MathF.Round(quads.Min(q => q.Y0) * density),
            (int)MathF.Round(quads.Max(q => q.X1) * density), (int)MathF.Round(quads.Max(q => q.Y1) * density));
    }

    // one layer of every glyph of the run
    private void Layered(List<GlyphQuad> quads, TextRun run, float density, int size, int squeeze, int baseline, (int L, int T, int R, int B) clip,
        Layer layer, int effect, (byte R, byte G, byte B) colour)
    {
        for (var i = 0; i < run.Glyphs.Count; i++)
        {
            var pen = (run.Baseline.X + run.Pens[i]) * density;
            var whole = (int)MathF.Floor(pen);
            var bin = Math.Min(Bins - 1, (int)((pen - whole) * Bins));
            var entry = Get(new Key(run.Face, size, squeeze, bin, run.Glyphs[i], layer, effect));
            if (entry.Page is null)
            {
                continue;
            }
            // the glyph's window pixels, cut to the clip
            var (x0, y0) = (whole + entry.Left, baseline + entry.Top);
            var (x1, y1) = (x0 + entry.Width, y0 + entry.Height);
            var (cx0, cy0, cx1, cy1) = (Math.Max(x0, clip.L), Math.Max(y0, clip.T), Math.Min(x1, clip.R), Math.Min(y1, clip.B));
            if (cx1 <= cx0 || cy1 <= cy0)
            {
                continue;
            }
            quads.Add(new GlyphQuad(entry.Page, entry.X + (cx0 - x0), entry.Y + (cy0 - y0), cx1 - cx0, cy1 - cy0,
                cx0 / density, cy0 / density, cx1 / density, cy1 / density, colour));
        }
    }

    // a glyph's entry, rasterised and packed the first time
    private Entry Get(Key key)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            return entry;
        }
        var scaleY = key.Size / 4f / key.Face.UnitsPerEm;
        var (left, top, w, h, coverage) = key.Face.Rasterise(key.Glyph, scaleY * key.Squeeze / 64f, scaleY, key.Bin / (float)Bins);
        var cover = new float[coverage.Length];
        for (var k = 0; k < cover.Length; k++)
        {
            cover[k] = coverage[k] / 255f;
        }
        if (w > 0 && key.Layer == Layer.Outline)
        {
            var r = key.Effect / 4f;
            var pad = (int)MathF.Ceiling(r) + 1;
            (cover, w, h) = (GlyphEffects.Dilate(cover, w, h, r, pad), w + (2 * pad), h + (2 * pad));
            (left, top) = (left - pad, top - pad);
        }
        else if (w > 0 && key.Layer == Layer.Shadow)
        {
            (cover, w, h) = (GlyphEffects.Extrude(cover, w, h, key.Effect), w + key.Effect, h + key.Effect);
        }
        entry = w > 0 ? Pack(cover, w, h, left, top) : new Entry(null, 0, 0, 0, 0, 0, 0);
        _entries[key] = entry;
        return entry;
    }

    // a glyph's coverage put in a page (a shelf of its height, or a new shelf, or a new page; all pages full: the atlas starts afresh)
    private Entry Pack(float[] cover, int w, int h, int left, int top)
    {
        var shelf = _shelves.FirstOrDefault(s => s.Height >= h && s.Height <= h + (h / 3) + 2 && s.Filled + w + 1 <= PageSize);
        if (shelf is null)
        {
            var last = _shelves.LastOrDefault();
            var next = last is null ? 0 : last.Top + last.Height + 1;
            if (last is null || next + h > PageSize)
            {
                if (_used == MaxPages)
                {
                    // every page full: start afresh in the same pages (their GPU copies are made again from their new versions)
                    _entries.Clear();
                    _shelves.Clear();
                    foreach (var p in _pages)
                    {
                        Array.Clear(p.Image.Rgba);
                        p.Version++;
                    }
                    _used = 0;
                }
                if (_used == _pages.Count)
                {
                    _pages.Add(new GlyphPage(PageSize));
                }
                _used++;
                next = 0;
            }
            shelf = new Shelf(_pages[_used - 1], next, Math.Min(h + (h / 6) + 1, PageSize - next));
            _shelves.Add(shelf);
        }
        var (x, y) = (shelf.Filled, shelf.Top);
        shelf.Filled += w + 1;
        var rgba = shelf.Page.Image.Rgba;
        for (var j = 0; j < h; j++)
        {
            for (var i = 0; i < w; i++)
            {
                var at = ((((y + j) * PageSize) + x + i) * 4);
                var a = MathF.Pow(Math.Clamp(cover[(j * w) + i], 0, 1), Contrast);
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 255, 255, (byte)MathF.Round(a * 255));
            }
        }
        shelf.Page.Version++;
        return new Entry(shelf.Page, x, y, w, h, left, top);
    }
}

/// <summary>The outline's and the drop shadow's coverage made from a glyph's.</summary>
// new: no original counterpart; the effects of the project's design notes (the original's shadows, measured)
internal static class GlyphEffects
{
    /// <summary>Coverage grown by a disc of radius <paramref name="r"/> pixels, into a picture <paramref name="pad"/> pixels larger on every side.</summary>
    public static float[] Dilate(float[] cover, int w, int h, float r, int pad)
    {
        var (ow, oh) = (w + (2 * pad), h + (2 * pad));
        var result = new float[ow * oh];
        var ri = (int)MathF.Ceiling(r);
        for (var y = 0; y < oh; y++)
        {
            for (var x = 0; x < ow; x++)
            {
                var best = 0f;
                for (var dy = -ri; dy <= ri; dy++)
                {
                    for (var dx = -ri; dx <= ri; dx++)
                    {
                        var (sx, sy) = (x - pad + dx, y - pad + dy);
                        if (sx < 0 || sy < 0 || sx >= w || sy >= h)
                        {
                            continue;
                        }
                        var weight = Math.Clamp(r + 0.5f - MathF.Sqrt((dx * dx) + (dy * dy)), 0, 1);
                        best = MathF.Max(best, cover[(sy * w) + sx] * weight);
                    }
                }
                result[(y * ow) + x] = best;
            }
        }
        return result;
    }

    /// <summary>
    /// The coverage moved 1 to <paramref name="depth"/> pixels diagonally down and right and merged (the original's baked shadow, one original pixel deep,
    /// scaled; the diagonal alone, as the samples the user approved drew it), into a picture <paramref name="depth"/> pixels wider and taller.
    /// </summary>
    public static float[] Extrude(float[] cover, int w, int h, int depth)
    {
        var (ow, oh) = (w + depth, h + depth);
        var result = new float[ow * oh];
        for (var d = 1; d <= depth; d++)
        {
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var at = ((y + d) * ow) + x + d;
                    result[at] = MathF.Max(result[at], cover[(y * w) + x]);
                }
            }
        }
        return result;
    }
}

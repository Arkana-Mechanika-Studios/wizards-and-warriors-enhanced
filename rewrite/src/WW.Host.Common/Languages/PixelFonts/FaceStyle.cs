using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// How one of the game's font faces draws its letters, read from its own glyphs, so that a letter made for it looks like its own: where its letters sit
/// (<see cref="FaceMetrics"/>), how thick its strokes are, whether a ring of one colour outlines its letters (the titles' and the shadowed one-plane fonts'),
/// whether its small letters are capitals, and the colour each pixel of a stroke takes by where it lies in the stroke (a bevel's light left edge, a
/// gradient's row, an anti-aliased edge). <see cref="Paint"/> gives a letter's mask (the strokes, 1 set) those colours and the ring.
/// </summary>
// new: not in the original; the font builder's reading of a face (Darklands Restoration's fonts are one-colour, so its builder has no such step)
internal sealed class FaceStyle
{
    private const int FirstPrintable = 33, LastPrintable = 126, Far = 3;

    // the colour tables by how much of a pixel's neighbourhood they key on: the most precise first
    private readonly Dictionary<long, Dictionary<byte, int>>[] _colours = [.. Enumerable.Range(0, 6).Select(_ => new Dictionary<long, Dictionary<byte, int>>())];

    private FaceStyle(GameFontFace font)
    {
        Height = font.Height;
        Glyphs = Enumerable.Range(0, Math.Min(font.Glyphs.Count, 128)).Where(c => font.Glyphs[c].Width > 0)
            .ToDictionary(c => (char)c, c => font.Glyphs[c].Copy());
        Outline = OutlineOf(Glyphs.Where(g => char.IsAsciiLetter(g.Key)).Select(g => g.Value));
        Metrics = FaceMetrics.Of(c => Glyphs.TryGetValue(c, out var g) ? Body(g) : null, Height);
        CapsOnly = Enumerable.Range('a', 26).All(c => Glyphs.TryGetValue((char)c, out var lower) && Glyphs.TryGetValue(char.ToUpperInvariant((char)c), out var upper)
            && lower.Same(upper));
        SmallCaps = !CapsOnly && "bdhkl".All(c => Glyphs.TryGetValue(c, out var g) && Body(g).InkRows().Top >= Metrics.XTop);
        Stem = Mode(Runs("lIHnmui", horizontal: true, Metrics.XTop + 1, Metrics.Baseline - 1), 1);
        Bar = Math.Min(Mode(Runs("EFZze", horizontal: false, 0, Height - 1).Where(r => r < Metrics.CapRows - 2), 1), Math.Max(1, Metrics.CapRows / 4));
        var capitals = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Where(Glyphs.ContainsKey).Select(c => Glyphs[c]).Where(g => g.InkColumns().Left >= 0).ToList();
        LeftBearing = Median(capitals.Select(g => g.InkColumns().Left), 0);
        RightBearing = Median(capitals.Select(g => g.Width - 1 - g.InkColumns().Right), 1);
        CapWidth = Median("HNUO".Where(Glyphs.ContainsKey).Select(c => Body(Glyphs[c]).InkColumns()).Select(c => c.Right - c.Left + 1), 5);
        var printable = Glyphs.Where(g => g.Key >= FirstPrintable && g.Key <= LastPrintable).Select(g => g.Value).ToList();
        var fills = Outlined || Stem > 2 ? [] : Fills(printable);
        foreach (var glyph in printable)
        {
            Learn(glyph, fills);
        }
    }

    /// <summary>The face of a game font.</summary>
    public static FaceStyle Of(GameFontFace font) => new(font ?? throw new ArgumentNullException(nameof(font)));

    /// <summary>The face's line height.</summary>
    public int Height { get; }

    /// <summary>The face's own glyphs (codes 0 to 127 that have a picture).</summary>
    public IReadOnlyDictionary<char, PixelGlyph> Glyphs { get; }

    /// <summary>The byte of the ring round its letters (255 a shadowed one-plane font's, a colour of a title font's); 0 for a face without one.</summary>
    public byte Outline { get; }

    /// <summary>Whether a ring of <see cref="Outline"/> outlines its letters.</summary>
    public bool Outlined => Outline != 0;

    /// <summary>Where its letters' strokes sit.</summary>
    public FaceMetrics Metrics { get; }

    /// <summary>Its small letters are its capitals (the titles' face).</summary>
    public bool CapsOnly { get; }

    /// <summary>Its small letters are small capitals (no ascenders: b, d, h, k, l stand no taller than x).</summary>
    public bool SmallCaps { get; }

    /// <summary>The usual width of an upright stroke, in pixels.</summary>
    public int Stem { get; }

    /// <summary>The usual height of a crossing stroke (E's arms), in pixels.</summary>
    public int Bar { get; }

    /// <summary>The usual empty columns left of a capital.</summary>
    public int LeftBearing { get; }

    /// <summary>The usual empty columns right of a capital.</summary>
    public int RightBearing { get; }

    /// <summary>The usual width of a capital's strokes (H, N, U, O).</summary>
    public int CapWidth { get; }

    /// <summary>Whether a byte is a pixel of a letter's strokes (not nothing, not the ring).</summary>
    public bool IsBody(byte b) => b != 0 && b != Outline;

    /// <summary>A glyph's strokes as a mask (1 set).</summary>
    public PixelGlyph Body(PixelGlyph glyph)
    {
        var mask = new PixelGlyph(glyph.Width, glyph.Height);
        for (var i = 0; i < glyph.Pixels.Length; i++)
        {
            mask.Pixels[i] = IsBody(glyph.Pixels[i]) ? (byte)1 : (byte)0;
        }
        return mask;
    }

    /// <summary>A letter's mask in the face's colours, with its ring when the face has one (within the glyph's bounds).</summary>
    public PixelGlyph Paint(PixelGlyph mask)
    {
        var glyph = new PixelGlyph(mask.Width, mask.Height);
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                glyph[x, y] = mask[x, y] != 0 ? Colour(mask, x, y) : (byte)0;
            }
        }
        Ring(glyph, mask);
        return glyph;
    }

    /// <summary>
    /// <paramref name="glyph"/> with the strokes of <paramref name="added"/> (a mask of the same size) put on it in the face's colours, each with its ring where
    /// the glyph has nothing; a <paramref name="mark"/>'s strokes (an accent) in the colour of the inside of the face's strokes.
    /// </summary>
    public PixelGlyph Augment(PixelGlyph glyph, PixelGlyph added, bool mark = false)
    {
        var body = Body(glyph);
        for (var i = 0; i < body.Pixels.Length; i++)
        {
            body.Pixels[i] |= added.Pixels[i];
        }
        var result = glyph.Copy();
        for (var y = 0; y < glyph.Height; y++)
        {
            for (var x = 0; x < glyph.Width; x++)
            {
                if (added[x, y] != 0 && !IsBody(glyph[x, y]))
                {
                    result[x, y] = Colour(body, x, y, mark);
                }
            }
        }
        Ring(result, added);
        return result;
    }

    /// <summary><paramref name="glyph"/> keeping only the strokes <paramref name="kept"/> marks (a mask), its ring drawn again round them.</summary>
    public PixelGlyph Keep(PixelGlyph glyph, PixelGlyph kept)
    {
        var result = new PixelGlyph(glyph.Width, glyph.Height);
        for (var i = 0; i < glyph.Pixels.Length; i++)
        {
            result.Pixels[i] = kept.Pixels[i] != 0 && IsBody(glyph.Pixels[i]) ? glyph.Pixels[i] : (byte)0;
        }
        Ring(result, Body(result));
        return result;
    }

    /// <summary>
    /// A letter's mask placed as the face places its capitals: its strokes' columns cut out, with the face's empty columns left and right of them and room for
    /// the ring.
    /// </summary>
    public PixelGlyph Place(PixelGlyph mask)
    {
        var (left, right) = mask.InkColumns();
        if (left < 0)
        {
            return new PixelGlyph(Math.Max(1, LeftBearing + RightBearing + 1), mask.Height);
        }
        var ring = Outlined ? 1 : 0;
        var placed = new PixelGlyph(LeftBearing + ring + (right - left + 1) + ring + RightBearing, mask.Height);
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = left; x <= right; x++)
            {
                placed[LeftBearing + ring + x - left, y] = mask[x, y];
            }
        }
        return placed;
    }

    // the ring: every empty pixel next to (or corner to corner with) a stroke of the mask
    private void Ring(PixelGlyph glyph, PixelGlyph mask)
    {
        if (!Outlined)
        {
            return;
        }
        for (var y = 0; y < glyph.Height; y++)
        {
            for (var x = 0; x < glyph.Width; x++)
            {
                if (glyph[x, y] == 0 && Near(mask, x, y))
                {
                    glyph[x, y] = Outline;
                }
            }
        }
    }

    private static bool Near(PixelGlyph mask, int x, int y)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (mask[x + dx, y + dy] != 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- the colours by where a pixel lies in its stroke

    // how far a stroke goes on from (x, y) in each direction, up to Far: (left, right, up, down)
    private static (int L, int R, int U, int D) Reach(PixelGlyph mask, int x, int y)
    {
        int Go(int dx, int dy)
        {
            var n = 0;
            while (n < Far && mask[x + (dx * (n + 1)), y + (dy * (n + 1))] != 0)
            {
                n++;
            }
            return n;
        }
        return (Go(-1, 0), Go(1, 0), Go(0, -1), Go(0, 1));
    }

    private static long[] Keys(PixelGlyph mask, int x, int y)
    {
        var (l, r, u, d) = Reach(mask, x, y);
        var (across, down) = (Math.Min(l, r), Math.Min(u, d));
        return [(((((y * 4L) + l) * 4 + r) * 4 + u) * 4) + d, (((l * 4L) + r) * 4 + u) * 4 + d, ((y * 4L) + across) * 4 + down, (across * 4L) + down, y, 0];
    }

    // the colours a face of thin strokes fills its letters' counters with (O's inside): never at a stroke's edge, so never a stroke's colour
    private static HashSet<byte> Fills(IEnumerable<PixelGlyph> glyphs)
    {
        var (edge, inner) = (new HashSet<byte>(), new HashSet<byte>());
        foreach (var g in glyphs)
        {
            for (var y = 0; y < g.Height; y++)
            {
                for (var x = 0; x < g.Width; x++)
                {
                    if (g[x, y] != 0)
                    {
                        (g[x + 1, y] == 0 || g[x - 1, y] == 0 || g[x, y + 1] == 0 || g[x, y - 1] == 0 ? edge : inner).Add(g[x, y]);
                    }
                }
            }
        }
        inner.ExceptWith(edge);
        return inner;
    }

    private void Learn(PixelGlyph glyph, HashSet<byte> fills)
    {
        var mask = Body(glyph);
        for (var y = 0; y < glyph.Height; y++)
        {
            for (var x = 0; x < glyph.Width; x++)
            {
                if (mask[x, y] == 0 || fills.Contains(glyph[x, y]))
                {
                    continue;
                }
                var keys = Keys(mask, x, y);
                for (var level = 0; level < keys.Length; level++)
                {
                    var counts = _colours[level].TryGetValue(keys[level], out var c) ? c : _colours[level][keys[level]] = [];
                    counts[glyph[x, y]] = counts.GetValueOrDefault(glyph[x, y]) + 1;
                }
            }
        }
    }

    // the colour the face's own strokes most often have where this pixel lies (the most precise key the face has seen often enough; the lower byte on a
    // tie); a pixel of a mark (an accent: thin, apart from the letters' strokes) takes the colour of the inside of the face's strokes at its row (the
    // nearest row of the letters' strokes)
    private byte Colour(PixelGlyph mask, int x, int y, bool mark = false)
    {
        var keys = mark ? Inside(Math.Clamp(y, Metrics.CapTop, Metrics.Descender)) : Keys(mask, x, y);
        for (var level = mark ? 2 : 0; level < keys.Length; level++)
        {
            if (_colours[level].TryGetValue(keys[level], out var counts) && (counts.Values.Sum() >= Seen || level >= 4))
            {
                return counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key).First().Key;
            }
        }
        return 1;
    }

    // a key seen fewer times than this is too rare to tell a colour (a coarser key tells it)
    private const int Seen = 6;

    // the keys of a pixel inside a stroke (a stroke on each side of it, across and down) at row y; the levels keyed on all four reaches are not used
    private static long[] Inside(int y) => [-1, -1, ((y * 4L) + 1) * 4 + 1, (1 * 4L) + 1, y, 0];

    // ---------------------------------------------------------------- the face's measures

    // the ring's byte: one colour that holds nearly all of the letters' edge pixels while the others' pixels hardly ever touch the empty background
    private static byte OutlineOf(IEnumerable<PixelGlyph> letters)
    {
        var edge = new Dictionary<byte, int>();
        var inner = new Dictionary<byte, int>();
        foreach (var g in letters)
        {
            for (var y = 0; y < g.Height; y++)
            {
                for (var x = 0; x < g.Width; x++)
                {
                    if (g[x, y] != 0)
                    {
                        var counts = g[x + 1, y] == 0 || g[x - 1, y] == 0 || g[x, y + 1] == 0 || g[x, y - 1] == 0 ? edge : inner;
                        counts[g[x, y]] = counts.GetValueOrDefault(g[x, y]) + 1;
                    }
                }
            }
        }
        if (edge.Count == 0)
        {
            return 0;
        }
        var (ring, count) = edge.OrderByDescending(p => p.Value).ThenBy(p => p.Key).First();
        var others = edge.Where(p => p.Key != ring).Sum(p => p.Value);
        var othersInside = inner.Where(p => p.Key != ring).Sum(p => p.Value);
        var share = count / (double)edge.Values.Sum();
        return othersInside > 0 && share >= 0.9 && others < 0.05 * (others + othersInside) ? ring : (byte)0;
    }

    // the lengths of the strokes' runs across (or down) the given letters, within the rows from first to last
    private IEnumerable<int> Runs(string letters, bool horizontal, int first, int last)
    {
        foreach (var c in letters.Where(Glyphs.ContainsKey))
        {
            var mask = Body(Glyphs[c]);
            var (outer, inner) = horizontal ? (mask.Height, mask.Width) : (mask.Width, mask.Height);
            for (var a = 0; a < outer; a++)
            {
                if (horizontal && (a < first || a > last))
                {
                    continue;
                }
                var run = 0;
                for (var b = 0; b <= inner; b++)
                {
                    var on = b < inner && (horizontal ? mask[b, a] : mask[a, b]) != 0;
                    if (on)
                    {
                        run++;
                    }
                    else if (run > 0)
                    {
                        yield return run;
                        run = 0;
                    }
                }
            }
        }
    }

    private static int Mode(IEnumerable<int> values, int fallback) =>
        values.GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).DefaultIfEmpty(fallback).First();

    private static int Median(IEnumerable<int> values, int fallback)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? fallback : sorted[sorted.Count / 2];
    }
}

/// <summary>Where a face's letters' strokes sit, in its rows: the capitals' top and baseline, the small letters' top, the descenders' last row.</summary>
/// <param name="Height">The line height.</param>
/// <param name="CapTop">A capital's first row (H).</param>
/// <param name="Baseline">The last row of a letter without a descender (H).</param>
/// <param name="XTop">A small letter's first row (x).</param>
/// <param name="Descender">The last row a descender reaches (g, j, p, q, y); the baseline when none goes lower.</param>
// new: not in the original; Darklands Restoration's PixelFontBuilder.Metrics, on a face's strokes (a ring left out)
internal readonly record struct FaceMetrics(int Height, int CapTop, int Baseline, int XTop, int Descender)
{
    /// <summary>The rows of a capital.</summary>
    public int CapRows => Baseline - CapTop + 1;

    /// <summary>The rows of a small letter.</summary>
    public int XRows => Baseline - XTop + 1;

    /// <summary>The metrics of a face whose strokes <paramref name="body"/> gives by letter (null: the face lacks it).</summary>
    public static FaceMetrics Of(Func<char, PixelGlyph?> body, int height)
    {
        int Top(char c, int fallback) => body(c) is { } g && g.InkRows().Top >= 0 ? g.InkRows().Top : fallback;
        int Bottom(char c, int fallback) => body(c) is { } g && g.InkRows().Bottom >= 0 ? g.InkRows().Bottom : fallback;
        var baseline = Bottom('H', height - 2);
        var descender = new[] { 'g', 'j', 'p', 'q', 'y' }.Max(c => Bottom(c, baseline));
        var capTop = Top('H', 0);
        return new FaceMetrics(height, capTop, baseline, Math.Clamp(Top('x', capTop), capTop, baseline), Math.Max(baseline, descender));
    }
}

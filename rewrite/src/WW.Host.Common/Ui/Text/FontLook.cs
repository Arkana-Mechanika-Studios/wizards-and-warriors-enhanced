using System.Runtime.CompilerServices;
using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>
/// What an original bitmap font looks like, measured once from its own glyph strip, so the HD text keeps its size, colour and effects: the capitals' rows
/// (the HD face's capital height and baseline), the fill (the letters' face colour: the brighter half of the ink's pixels, floored so no row fades), the
/// dark edge baked into a colour font (down and right of the ink: a drop shadow; all round: an outline; its colour the dark pixels' mean), an outline
/// plane that fills the glyphs' cells (font 54's plate), capitals in the lowercase places (fonts 03 and 54) and small capitals there (26).
/// the project's design notes (the fade, the cut and the shadows, measured).
/// </summary>
// new: no original counterpart; measured from the original's D6FNTnn.FNT glyphs as InterfaceAssets makes them
internal sealed class FontLook
{
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private static readonly ConditionalWeakTable<FontImage, FontLook> Measured = [];

    /// <summary>The font's look, measured on first use.</summary>
    public static FontLook Of(FontImage font) => Measured.GetValue(font, f => new FontLook(f));

    /// <summary>The capitals' top row (of the font's line).</summary>
    public int CapTop { get; }

    /// <summary>The capitals' bottom row: the baseline is under it.</summary>
    public int CapBottom { get; }

    /// <summary>The capital H's rows.</summary>
    public int CapRows => CapBottom - CapTop + 1;

    /// <summary>The font has capitals in the lowercase places: texts are drawn in capitals.</summary>
    public bool CapsOnly { get; }

    /// <summary>The font has small capitals in the lowercase places: the face's small capitals are used.</summary>
    public bool SmallCaps { get; }

    /// <summary>The letters' face colour (before the style's tint).</summary>
    public (byte R, byte G, byte B) Fill { get; }

    /// <summary>The baked dark edge all round, or null.</summary>
    public (byte R, byte G, byte B)? Outline { get; }

    /// <summary>The baked dark edge down and right (a drop shadow one original pixel deep), or null.</summary>
    public (byte R, byte G, byte B)? Shadow { get; }

    /// <summary>The rows of the plate the outline plane draws behind a line (font 54), or null when the plane is an outline (font 49) or there is none.</summary>
    public (int Top, int Bottom)? Plate { get; }

    /// <summary>The columns of a glyph's cell its ink covers (a colour font's baked edge included), or null for a glyph without ink.</summary>
    public (int First, int Last)? Ink(char c)
    {
        lock (_ink)
        {
            if (!_ink.TryGetValue(c, out var ink))
            {
                var p = _font.Picture;
                var columns = c < _font.Widths.Count ? Enumerable.Range(0, _font.Widths[c])
                    .Where(x => Enumerable.Range(0, _font.Height).Any(y => p.Rgba[(((y * p.Width) + _font.Left[c] + x) * 4) + 3] > 0)).ToList() : [];
                ink = columns.Count > 0 ? (columns[0], columns[^1]) : null;
                _ink[c] = ink;
            }
            return ink;
        }
    }

    private readonly FontImage _font;
    private readonly Dictionary<char, (int First, int Last)?> _ink = [];

    private FontLook(FontImage font)
    {
        _font = font;
        var p = font.Picture;
        bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < p.Width && y < font.Height && p.Rgba[(((y * p.Width) + x) * 4) + 3] > 0;
        float Lum(int x, int y) => (0.3f * p.Rgba[((y * p.Width) + x) * 4]) + (0.59f * p.Rgba[(((y * p.Width) + x) * 4) + 1]) + (0.11f * p.Rgba[(((y * p.Width) + x) * 4) + 2]);
        var cells = Letters.Where(c => c < font.Widths.Count)
            .SelectMany(c => Enumerable.Range(font.Left[c], font.Widths[c]).SelectMany(x => Enumerable.Range(0, font.Height).Select(y => (x, y))))
            .Where(q => Opaque(q.x, q.y)).ToList();
        var bright = cells.Count == 0 ? 0 : cells.Select(q => Lum(q.x, q.y)).OrderBy(l => l).ElementAt((int)(cells.Count * 0.9));
        // the ink: opaque and not the dark edge (a colour font's edge is under 35 % of its bright ink)
        bool Ink(int x, int y) => Opaque(x, y) && (font.Shadow is not null || Lum(x, y) >= 0.35f * bright);
        var dark = font.Shadow is null ? cells.Where(q => !Ink(q.x, q.y)).ToList() : [];
        if (dark.Count >= Math.Max(1, cells.Count / 10))
        {
            // most dark pixels down and right of the ink: a drop shadow; up and left too: an outline
            var downRight = dark.Count(q => Ink(q.x - 1, q.y) || Ink(q.x, q.y - 1) || Ink(q.x - 1, q.y - 1));
            var upLeft = dark.Count(q => Ink(q.x + 1, q.y) || Ink(q.x, q.y + 1) || Ink(q.x + 1, q.y + 1));
            byte Mean(int k) => (byte)dark.Average(q => p.Rgba[(((q.y * p.Width) + q.x) * 4) + k]);
            if (downRight >= dark.Count / 2)
            {
                (byte, byte, byte) colour = (Mean(0), Mean(1), Mean(2));
                if (upLeft > dark.Count * 0.6)
                {
                    Outline = colour;
                }
                else
                {
                    Shadow = colour;
                }
            }
        }
        // the capitals: H's ink rows
        var rows = Enumerable.Range(0, font.Height).Where(y => Enumerable.Range(font.Left['H'], font.Widths['H']).Any(x => Ink(x, y))).ToList();
        (CapTop, CapBottom) = rows.Count > 0 ? (rows.Min(), rows.Max()) : (0, font.Height - 1);
        Fill = FillOf(cells.Where(q => Ink(q.x, q.y)).Select(q => (Lum(q.x, q.y), q.x, q.y)).ToList(), p, Outline is not null || Shadow is not null);
        Plate = PlateOf(font, Opaque);
        // the letters' top rows, their edges included (as the samples measured them: 26's lowercase reads as small capitals then)
        int TopRow(char c) => Enumerable.Range(0, font.Height).FirstOrDefault(y => Enumerable.Range(font.Left[c], font.Widths[c]).Any(x => Opaque(x, y)), -1);
        CapsOnly = Same(font, 'a', 'A', Opaque) && Same(font, 'e', 'E', Opaque)
            || (TopRow('a') == TopRow('A') && TopRow('e') == TopRow('E') && TopRow('n') == TopRow('N'));
        SmallCaps = !CapsOnly && TopRow('h') == TopRow('n') && TopRow('n') > TopRow('N');
    }

    // the letters' face: with a dark edge, the brighter half of the ink (the edge is drawn apart; a colour font's bevel is darker); without one, all the
    // ink (a font whose darker shades are its letters' own, as the parchment pages' red); lifted to at least 70 % of the brightest ink's luminance
    private static (byte, byte, byte) FillOf(List<(float L, int X, int Y)> ink, TextureImage p, bool edged)
    {
        if (ink.Count == 0)
        {
            return (255, 255, 255);
        }
        var top = edged ? ink.OrderByDescending(t => t.L).Take(Math.Max(1, ink.Count / 2)).ToList() : ink;
        float Mean(int k) => (float)top.Average(t => p.Rgba[(((t.Y * p.Width) + t.X) * 4) + k]);
        var (r, g, b) = (Mean(0), Mean(1), Mean(2));
        var lum = (0.3f * r) + (0.59f * g) + (0.11f * b);
        var floor = 0.7f * ink.Max(t => t.L);
        var k = lum > 0 && lum < floor ? floor / lum : 1;
        return ((byte)MathF.Min(255, r * k), (byte)MathF.Min(255, g * k), (byte)MathF.Min(255, b * k));
    }

    // the outline plane: a plate if it fills most of the glyphs' cells
    private static (int, int)? PlateOf(FontImage font, Func<int, int, bool> opaque)
    {
        if (font.Shadow is not { } plane)
        {
            return null;
        }
        int on = 0, all = 0, top = font.Height, bottom = -1;
        foreach (var c in Letters)
        {
            for (var y = 0; y < font.Height; y++)
            {
                for (var x = font.Left[c]; x < font.Left[c] + font.Widths[c]; x++)
                {
                    all++;
                    if (plane.Rgba[(((y * plane.Width) + x) * 4) + 3] > 0 || opaque(x, y))
                    {
                        on++;
                        (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
                    }
                }
            }
        }
        return on > 0.7 * all ? (top, bottom) : null;
    }

    // two glyphs drawn alike
    private static bool Same(FontImage font, char a, char b, Func<int, int, bool> opaque)
    {
        if (font.Widths[a] != font.Widths[b])
        {
            return false;
        }
        for (var y = 0; y < font.Height; y++)
        {
            for (var x = 0; x < font.Widths[a]; x++)
            {
                if (opaque(font.Left[a] + x, y) != opaque(font.Left[b] + x, y))
                {
                    return false;
                }
            }
        }
        return true;
    }
}

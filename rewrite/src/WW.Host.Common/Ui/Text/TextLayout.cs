using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>How the interface's text is drawn (the setting <c>display.text</c>).</summary>
// new: no original counterpart (the original draws its bitmap fonts 1:1 at 640 x 480)
internal enum TextMode
{
    /// <summary>Drawn afresh at the window's pixels in the font set's faces (<c>hd</c>, the default).</summary>
    Hd,

    /// <summary>The player's own bitmap glyphs, smoothed at the window's pixels (<c>hdOriginal</c>, the original look's).</summary>
    HdOriginal,

    /// <summary>The original's bitmap glyphs scaled as the interface's pictures (<c>original</c>).</summary>
    Original,
}

/// <summary>Where a line goes and how much room it has, in the 640 x 480 screen's pixels.</summary>
/// <param name="X">The anchor: the line's left (Left), its centre (Centre) or its right (Right).</param>
/// <param name="Top">The line's top (the bitmap font's first row).</param>
/// <param name="Align">Left, Centre or Right.</param>
/// <param name="Room">The box's room for the line (0: the original line's own width).</param>
/// <param name="Box">The element's box (right and bottom included): the clip, with the line's own room.</param>
// new: no original counterpart
internal readonly record struct LineFit(float X, int Top, string Align, float Room, (int Left, int Top, int Right, int Bottom) Box)
{
    /// <summary>The last characters (a cursor) set after the line: the line is aligned and fitted without them, so it stands still while they blink.</summary>
    public int Tail { get; init; }

    /// <summary>The capitals centred in the box from top to bottom, and the size no larger than lets the descenders stay inside it (our own menus' rows).</summary>
    public bool Centred { get; init; }

    /// <summary>The room is the box's alone, not bounded by the bitmap line's width (a line broken at the HD widths, a box sized to its HD line).</summary>
    public bool Free { get; init; }

    /// <summary>
    /// A language pack's words: too wide for the room, the line is only narrowed across to it (its size kept, no least squeeze), never cut, so the whole
    /// translation stays in its box (LanguageCheck's width warning).
    /// </summary>
    public bool Whole { get; init; }

    /// <summary>A factor on the role's size (the skin's <c>hdSize</c>).</summary>
    public float Size { get; init; } = 1;
}

/// <summary>A line laid out in HD: its runs (a colour part each), or the plate behind it (an outline plane's layer), and what its fit did.</summary>
/// <param name="Runs">The runs, in the line's order.</param>
/// <param name="Plate">The plate's canvas rectangle (both corners included) and colour, or null.</param>
/// <param name="Shrink">The size the fit chose, a factor of the role's (at least 0.85).</param>
/// <param name="Squeeze">The horizontal squeeze it chose (at least 0.9, unless the line is a language pack's: <see cref="LineFit.Whole"/>).</param>
/// <param name="Shown">The characters drawn (fewer than the line's when the fit cut it).</param>
/// <param name="Width">The line's width in canvas pixels.</param>
/// <param name="Room">The room it was fitted to, canvas pixels.</param>
// new: no original counterpart
internal sealed record LaidLine(IReadOnlyList<TextRun> Runs, (int X0, int Y0, int X1, int Y1, (byte R, byte G, byte B) Colour)? Plate, float Shrink, float Squeeze,
    string Shown, float Width, float Room)
{
    /// <summary>
    /// The characters the face has no letter for (the original's arrows, its caret: codes below the space and 127), drawn as the original font's own glyph
    /// pictures: each its character, its glyph's left and top (canvas pixels) and colour.
    /// </summary>
    public IReadOnlyList<(char C, float X, float Y, (byte R, byte G, byte B) Colour)> Symbols { get; init; } = [];
}

/// <summary>
/// The HD text's layout, host-neutral: a line of the original's (already broken as the original breaks it)
/// in a role's face, sized so its capitals are the original font's capital height (times the role's factor), its baseline on the original's, placed by the
/// style's alignment, fitted to its room (the box's, but no wider than the original line's own width times the role's room factor): too wide, the size
/// shrinks down to 85 %, then the line is squeezed down to 90 %, then (Centre and Right) cut a letter at a time as the original cuts (a language pack's
/// line is only squeezed, as far as its room needs: <see cref="LineFit.Whole"/>); painted with the
/// original font's measured fill, outline and drop shadow (<see cref="FontLook"/>). A canvas draws the runs; no host lays out anything.
/// </summary>
// new: no original counterpart; the original lays its bitmap glyphs out in Font_DrawString_ (font.c), which SkinWriter's Original mode keeps
internal static class TextLayout
{
    private const float LeastShrink = 0.85f, LeastSqueeze = 0.9f;
    private const float WholeMargin = 3f;               // of the 640 x 480 screen's pixels, each side of a pack's centred line narrowed to its box (a twelfth of a small box)
    private const float OutlineWidth = 1f;              // of an original pixel, as the original font's edge (on the parchment pages the edge is what reads)

    /// <summary>
    /// The line <paramref name="parts"/> (its colour runs) in <paramref name="font"/>'s role, or null when the set has no role for <paramref name="fontKey"/>
    /// (the bitmap font draws it). <paramref name="outlineLayer"/>: the font's outline plane's layer (a plate, or an outline alone) in the parts' colour.
    /// </summary>
    public static LaidLine? Line(FontSet set, string fontKey, FontImage font, IReadOnlyList<(string Text, (byte R, byte G, byte B) Colour)> parts, LineFit fit,
        UiPlacement place, bool outlineLayer)
    {
        if (set.Of(fontKey)?.For(string.Concat(parts.Select(p => p.Text))) is not { } role)
        {
            return null;
        }
        var look = FontLook.Of(font);
        var s = place.Scale;
        var m = Measured(role, look, font, string.Concat(parts.Select(p => p.Text)), fit.Size * VerticalFit(role, look, fit), s);
        var (text, glyphs, pens, symbols) = (m.Text, m.Glyphs, m.Pens, m.Symbols);
        var main = Math.Max(0, glyphs.Length - fit.Tail);
        var bitmap = Math.Max(1, font.Width(text.AsSpan(0, main)) - font.Spacing);
        var room = (fit.Free ? (fit.Room > 0 ? fit.Room : bitmap)
            : MathF.Min(MathF.Max(fit.Room > 0 ? fit.Room : bitmap, fit.Align.Equals("Left", StringComparison.OrdinalIgnoreCase) ? bitmap : 0), bitmap * role.Room)) * s;
        var scale = m.Scale;
        var (shrink, squeeze) = (1f, 1f);
        // a pack's centred line (a button's, a plate's) that would reach into its box's margin is narrowed to the box less a margin each side, not edge to
        // edge; a column's left or right line keeps its edge (v14e)
        var margin = fit.Whole && fit.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? 2 * MathF.Min(WholeMargin * s, room / 12) : 0;
        if (pens[main] * scale > room - margin)
        {
            room -= margin;
        }
        if (pens[main] * scale > room)
        {
            shrink = fit.Whole ? 1f : MathF.Max(LeastShrink, room / (pens[main] * scale));
            if (pens[main] * scale * shrink > room)
            {
                squeeze = fit.Whole ? room / (pens[main] * scale) : MathF.Max(LeastSqueeze, room / (pens[main] * scale * shrink));
            }
        }
        scale *= shrink;
        var shown = main;
        while (!fit.Whole && shown > 1 && pens[shown] * scale * squeeze > room + 0.5f && !fit.Align.Equals("Left", StringComparison.OrdinalIgnoreCase))
        {
            shown--;                                   // still too wide: cut a letter at a time, as the original cuts (PlotScrollName_)
        }
        var width = (shown < main ? pens[shown] - TrailingKern(role.Face, glyphs, shown) : pens[main]) * scale * squeeze;
        var drawn = shown < main ? shown : glyphs.Length;      // the tail (a cursor) after a whole line
        var (anchor, _) = At(place, fit, fit.X, fit.Top);
        // a pack's line narrowed to its room fills it: centred in the box (the room is the box less the same margin each side), whatever the alignment
        var left = fit.Whole && squeeze < 1 ? At(place, fit, (fit.Box.Left + fit.Box.Right + 1) / 2f, fit.Top).X - (width / 2)
            : fit.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? anchor - (width / 2)
            : fit.Align.Equals("Right", StringComparison.OrdinalIgnoreCase) ? anchor - width : anchor;
        var baseline = fit.Centred
            ? At(place, fit, fit.X, (fit.Box.Top + fit.Box.Bottom + 1) / 2f).Y + (role.Face.CapUnits * scale / 2)
            : At(place, fit, fit.X, fit.Top + look.CapBottom + 1).Y;
        var clip = Clip(place, fit, font, left, room, MathF.Max(width, pens[drawn] * scale * squeeze));
        clip.Bottom = MathF.Max(clip.Bottom, baseline + (role.Face.Descent * scale) + (2 * s));    // the face's descenders and their shadow, whatever the box
        if (outlineLayer && look.Plate is { } plate)
        {
            // the outline plane fills the glyphs' cells (font 54): a plate behind the HD line, an original pixel wider each side
            var (_, top) = At(place, fit, fit.X, fit.Top + plate.Top);
            var (_, bottom) = At(place, fit, fit.X, fit.Top + plate.Bottom + 1);
            return new LaidLine([], ((int)MathF.Round(left - s), (int)MathF.Round(top), (int)MathF.Round(left + width + s) - 1, (int)MathF.Round(bottom) - 1,
                parts[0].Colour), shrink, squeeze, text[..shown], width, room);
        }
        var paint = new Paint(look, s, outlineLayer);
        var at = new Pen(role.Face, scale * squeeze, (left, baseline), clip, squeeze);
        var (runs, marks) = Runs(parts, m, drawn, at, paint, font, look, s);
        return new LaidLine(runs, null, shrink, squeeze, text[..shown], width, room) { Symbols = marks };
    }

    /// <summary>
    /// A line's width in the 640 x 480 screen's pixels at its role's size (times <paramref name="size"/>), before any fit: what a box is sized to and a line
    /// is broken by in HD; null when the set has no role for <paramref name="fontKey"/>.
    /// </summary>
    public static float? Width(FontSet set, string fontKey, FontImage font, string text, float size = 1)
    {
        if (set.Of(fontKey)?.For(text) is not { } role)
        {
            return null;
        }
        var m = Measured(role, FontLook.Of(font), font, text, size, 1);
        return m.Pens[^1] * m.Scale;
    }

    /// <summary>
    /// The size factor (on the role's) that makes the HD capitals <paramref name="capRows"/> of the 640 x 480 screen's pixels high, and the rows a line of it
    /// needs from the capitals' top to the descenders' bottom; null when the set has no role for <paramref name="fontKey"/>.
    /// </summary>
    public static (float Size, float Rows)? CapSized(FontSet set, string fontKey, FontImage font, int capRows)
    {
        if (set.Of(fontKey) is not { } role)
        {
            return null;
        }
        var look = FontLook.Of(font);
        return (capRows / (look.CapRows * role.Size), capRows * (role.Face.CapUnits + (2f * role.Face.Descent)) / role.Face.CapUnits);
    }

    // a point of the line on the canvas, placed by its box's top left corner's region as the box itself is (UiPlacement.ToCanvas of a rectangle): a box
    // that reaches from a panel into the view (the world's tooltips by the mode balls, play test 2) keeps its letters on it
    private static (float X, float Y) At(UiPlacement place, LineFit fit, float x, float y)
    {
        var (_, _, cx, cy) = place.ToCanvas(fit.Box.Left, fit.Box.Top, x, y);
        return (cx, cy);
    }

    // how a run is painted: the fill and the font's edges, or (the outline plane's layer) an outline alone in the part's colour
    // new: no original counterpart (the HD text's own layout)
    private readonly record struct Paint(FontLook Look, float S, bool OutlineLayer)
    {
        public TextPaint Of((byte R, byte G, byte B) colour) => OutlineLayer
            ? new TextPaint(null, colour, OutlineWidth * S)
            : new TextPaint(Tinted(Look.Fill, colour), Look.Outline, OutlineWidth * S, Look.Shadow, S);
    }

    // where a line's glyphs go: the face, canvas pixels a font unit across, the first pen, the clip, the squeeze
    // new: no original counterpart (the HD text's own layout)
    private readonly record struct Pen(TextFace Face, float Across, (float X, float Y) Baseline, (float, float, float, float) Clip, float Squeeze);

    // the runs of a line's first `drawn` characters, one a colour part (a symbol leaves its run: it is drawn from the original font; the small capitals
    // made of capitals are a run of their own, at their smaller size), and the symbols' places
    private static (List<TextRun>, List<(char, float, float, (byte, byte, byte))>) Runs(IReadOnlyList<(string Text, (byte R, byte G, byte B) Colour)> parts,
        MeasuredLine m, int drawn, Pen at, Paint paint, FontImage font, FontLook look, float s)
    {
        var (text, glyphs, pens, symbols) = (m.Text, m.Glyphs, m.Pens, m.Symbols);
        var runs = new List<TextRun>();
        var marks = new List<(char, float, float, (byte, byte, byte))>();
        var start = 0;
        foreach (var (part, colour) in parts)
        {
            var end = Math.Min(drawn, start + part.Length);
            var letters = Enumerable.Range(start, Math.Max(0, end - start)).Where(i => !symbols[i]).ToList();
            if (letters.Count > 0 && part.Trim().Length > 0)
            {
                foreach (var group in Groups(letters, i => m.Made[i]))
                {
                    var size = at.Across / at.Squeeze * at.Face.UnitsPerEm * (m.Made[group[0]] ? at.Face.SmallCapitalHeight : 1);
                    runs.Add(new TextRun(string.Concat(group.Select(i => text[i])), at.Face, size, at.Baseline,
                        [.. group.Select(i => glyphs[i])], [.. group.Select(i => pens[i] * at.Across)], paint.Of(colour), at.Clip, at.Squeeze));
                }
            }
            foreach (var i in Enumerable.Range(start, Math.Max(0, end - start)).Where(i => symbols[i]))
            {
                // the original's glyph at its own size, in the middle of the room the line gives it, its rows on the line's as the bitmap's
                var slot = (pens[i + 1] - pens[i]) * at.Across;
                marks.Add((text[i], at.Baseline.X + (pens[i] * at.Across) + ((slot - (font.Widths[font.Glyph(text[i])] * s)) / 2),
                    at.Baseline.Y - ((look.CapBottom + 1) * s), colour));
            }
            start += part.Length;
        }
        return (runs, marks);
    }

    // the size factor that keeps a centred line's capitals and descenders inside its box (1 when not centred or when they fit)
    private static float VerticalFit(FontRole role, FontLook look, LineFit fit)
    {
        if (!fit.Centred)
        {
            return 1;
        }
        var height = fit.Box.Bottom - fit.Box.Top + 1 - 4;           // inside the box's border (a pixel each side) and clear of the letters' shadow
        var need = look.CapRows * role.Size * fit.Size * (role.Face.CapUnits + (2 * role.Face.Descent)) / role.Face.CapUnits;
        return need > height ? height / need : 1;
    }

    // the indices split where `apart` changes (one run: all of them)
    private static IEnumerable<List<int>> Groups(List<int> indices, Func<int, bool> apart)
    {
        var group = new List<int>();
        foreach (var i in indices)
        {
            if (group.Count > 0 && apart(i) != apart(group[0]))
            {
                yield return group;
                group = [];
            }
            group.Add(i);
        }
        yield return group;
    }

    // a line measured: its text, glyphs, pens (font units), symbols, the small capitals made of capitals, canvas pixels a font unit
    // new: no original counterpart (the HD text's own layout)
    private readonly record struct MeasuredLine(string Text, int[] Glyphs, float[] Pens, bool[] Symbols, bool[] Made, float Scale);

    // a line measured: its text (capitals for a capitals-only font), glyphs and pens (font units; a symbol's advance its bitmap glyph's; a small capital
    // made of a capital its capital's advance at the small capitals' height, unkerned), which characters are symbols and which such small capitals, and
    // canvas pixels a font unit at the role's size times `size`
    private static MeasuredLine Measured(FontRole role, FontLook look, FontImage font, string text, float size, float s)
    {
        if (look.CapsOnly)
        {
            text = text.ToUpperInvariant();
        }
        var face = role.Face;
        // a character neither the face nor the original font (or a pack's letters built in its look) has is the original's '?' (as the bitmap path draws it)
        text = string.Concat(text.Select(c => !font.Has(c) && !face.Has(c) ? '?' : c));
        var scale = look.CapRows * s * role.Size * size / face.CapUnits;
        var symbols = text.Select(c => c < ' ' || c == '\u007f' || !face.Has(c)).ToArray();
        var glyphs = face.Glyphs(text, look.SmallCaps, out var made);
        var letters = face.Pens(glyphs);
        var pens = new float[glyphs.Length + 1];
        for (var i = 0; i < glyphs.Length; i++)
        {
            var c = text[i];
            var unkerned = i + 1 < glyphs.Length && (symbols[i + 1] || made[i] || made[i + 1]);
            pens[i + 1] = pens[i] + (symbols[i]
                ? (font.Has(c) ? font.Widths[c] + font.Spacing : 0) * s / scale
                : made[i] ? face.Advance(glyphs[i]) * face.SmallCapitalHeight
                : letters[i + 1] - letters[i] - (unkerned ? face.Kern(glyphs[i], glyphs[i + 1]) : 0));
        }
        return new MeasuredLine(text, glyphs, pens, symbols, made, scale);
    }

    // the kerning after the last glyph shown (the pens include it; a cut line ends at the glyph's advance)
    private static float TrailingKern(TextFace face, int[] glyphs, int shown) => shown < glyphs.Length ? face.Kern(glyphs[shown - 1], glyphs[shown]) : 0;

    // the clip: the element's box and the line's own room across (a Left line the original lets overflow keeps its width), the box down, with a quarter
    // of the line's height on every side for the face's ascenders, descenders and overhangs
    private static (float Left, float Top, float Right, float Bottom) Clip(UiPlacement place, LineFit fit, FontImage font, float left, float room, float width)
    {
        var quarter = (font.Height + 3) / 4;
        var (bl, bt) = At(place, fit, fit.Box.Left - 1, Math.Min(fit.Box.Top, fit.Top) - quarter);
        var (br, bb) = At(place, fit, fit.Box.Right + 2, Math.Max(fit.Box.Bottom + 1, fit.Top + font.Height) + quarter);
        var margin = quarter * place.Scale;
        return (MathF.Min(bl, left - margin), bt, MathF.Max(br, left + MathF.Max(room, width) + margin), bb);
    }

    // the original font's fill times the style's tint
    private static (byte, byte, byte) Tinted((byte R, byte G, byte B) fill, (byte R, byte G, byte B) tint) =>
        ((byte)(fill.R * tint.R / 255), (byte)(fill.G * tint.G / 255), (byte)(fill.B * tint.B / 255));
}

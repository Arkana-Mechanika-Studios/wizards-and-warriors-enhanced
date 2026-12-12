using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// The Latin letters and the punctuation the font builder makes from a face's own glyphs rather than from a base letter and a mark: ligatures side by side
/// (Æ, Œ), a stroke, slash or bar across a letter (Ł, Ø, Đ, Ħ), a dotless ı, ¿ and ¡ turned from ? and !, doubled or joined signs (« » … — „), a middle dot
/// and a degree sign. Each new stroke takes the face's colours and ring.
/// </summary>
// new: not in the original; Darklands Restoration's PixelFontBuilder.AddSpecials, on this game's coloured and outlined glyphs
internal static class GlyphSpecials
{
    /// <summary>The letters and signs made from <paramref name="glyphs"/> (the face's and those made so far), by code.</summary>
    public static IEnumerable<(char Letter, PixelGlyph? Glyph)> Made(IReadOnlyDictionary<char, PixelGlyph> glyphs, FaceStyle face)
    {
        PixelGlyph? Get(char c) => glyphs.GetValueOrDefault(c);
        var m = face.Metrics;
        yield return ('Æ', Join(Get('A'), Get('E'), face));
        yield return ('æ', Join(Get('a'), Get('e'), face));
        yield return ('Œ', Join(Get('O'), Get('E'), face));
        yield return ('œ', Join(Get('o'), Get('e'), face));
        yield return ('ł', Across(Get('l'), face, (m.XTop + m.Baseline) / 2, slant: true));
        yield return ('Ł', Across(Get('L'), face, (m.CapTop + m.Baseline) / 2, slant: true));
        yield return ('ø', Slash(Get('o'), face));
        yield return ('Ø', Slash(Get('O'), face));
        yield return ('đ', Across(Get('d'), face, Math.Max(m.CapTop, m.XTop - 1), slant: false));
        yield return ('Đ', Across(Get('D'), face, (m.CapTop + m.Baseline) / 2, slant: false, atLeft: true));
        yield return ('Ð', Get('Đ')?.Copy());
        yield return ('ð', Get('đ')?.Copy());
        yield return ('ħ', Across(Get('h'), face, Math.Max(m.CapTop, m.XTop - 1), slant: false, atLeft: true));
        yield return ('Ħ', Across(Get('H'), face, m.CapTop + 1, slant: false, atLeft: true));
        yield return ('ı', Dotless(Get('i'), face));
        yield return ('¿', Turned(Get('?'), face));
        yield return ('¡', Turned(Get('!'), face));
        yield return ('«', Join(Get('<'), Get('<'), face, overlap: 0));
        yield return ('»', Join(Get('>'), Get('>'), face, overlap: 0));
        yield return ('…', Join(Join(Get('.'), Get('.'), face, overlap: 0), Get('.'), face, overlap: 0));
        yield return ('–', Get('-')?.Copy());
        yield return ('—', Join(Get('-'), Get('-'), face, overlap: 1));
        yield return ('‘', Get('\'')?.Copy());
        yield return ('’', Get('\'')?.Copy());
        yield return ('‚', Get(',')?.Copy());
        yield return ('“', Get('"')?.Copy());
        yield return ('”', Get('"')?.Copy());
        yield return ('„', Join(Get(','), Get(','), face, overlap: 0));
        yield return ('·', Middle(Get('.'), face));
        yield return ('°', Degree(face));
        yield return ('Ĳ', Join(Get('I'), Get('J'), face, overlap: 0));
        yield return ('ĳ', Join(Get('i'), Get('j'), face, overlap: 0));
        yield return ('Ŀ', Join(Get('L'), Get('·'), face, overlap: 0));
        yield return ('ŀ', Join(Get('l'), Get('·'), face, overlap: 0));
        yield return ('Ŧ', Across(Get('T'), face, (m.CapTop + m.Baseline) / 2, slant: false));
        yield return ('ŧ', Across(Get('t'), face, Math.Min(m.Baseline - 1, m.XTop + 1), slant: false));
        yield return ('ĸ', Dotless(Get('k'), face));                       // kra: the k without its ascender
        yield return ('ŉ', Join(Get('\''), Get('n'), face, overlap: 0));    // an n with an apostrophe before it
        yield return (' ', Get(' ')?.Copy());
    }

    /// <summary>Two glyphs side by side, the second over the first's last <paramref name="overlap"/> columns (a stroke wins over the ring, the ring over nothing).</summary>
    public static PixelGlyph? Join(PixelGlyph? a, PixelGlyph? b, FaceStyle face, int overlap = 1)
    {
        if (a is null || b is null)
        {
            return null;
        }
        var (_, aRight) = a.InkColumns();
        var (bLeft, _) = b.InkColumns();
        var start = Math.Max(0, aRight + 1 - overlap) - Math.Max(0, bLeft);
        var joined = new PixelGlyph(Math.Max(a.Width, start + b.Width), a.Height);
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < joined.Width; x++)
            {
                var (p, q) = (a[x, y], b[x - start, y]);
                joined[x, y] = face.IsBody(q) ? q : face.IsBody(p) ? p : p != 0 ? p : q;
            }
        }
        return joined;
    }

    // a bar (or a short slanted stroke) across the letter's stem at a row: three stems wide, on the stem with the most strokes (its left or its right side)
    private static PixelGlyph? Across(PixelGlyph? letter, FaceStyle face, int row, bool slant, bool atLeft = false)
    {
        if (letter is null || face.Body(letter) is not { } body || body.InkRows().Top < 0)
        {
            return null;
        }
        var stem = Enumerable.Range(0, body.Width).OrderByDescending(x => Enumerable.Range(0, body.Height).Count(y => body[x, y] != 0)).ThenBy(x => x).First();
        var (left, right) = (stem, Math.Min(body.Width - 1, stem + face.Stem - 1));
        var reach = Math.Max(1, face.Stem);
        var pad = Math.Max(0, reach + (face.Outlined ? 1 : 0) - left);
        var wide = letter.Widened(Math.Max(letter.Width + pad, right + pad + reach + 1 + (face.Outlined ? 1 : 0)), pad);
        var added = new PixelGlyph(wide.Width, wide.Height);
        for (var x = left + pad - reach; x <= right + pad + (atLeft && !slant ? 0 : reach); x++)
        {
            var y = slant ? row + (x < left + pad ? 1 : x > right + pad ? -1 : 0) : row;
            for (var t = 0; t < Math.Clamp(face.Bar, 1, 2); t++)
            {
                added[x, y + t] = 1;
            }
        }
        return face.Augment(wide, added);
    }

    // a slash from the letter's bottom left to its top right
    private static PixelGlyph? Slash(PixelGlyph? letter, FaceStyle face)
    {
        if (letter is null)
        {
            return null;
        }
        var body = face.Body(letter);
        var (top, bottom) = body.InkRows();
        var (left, right) = body.InkColumns();
        var added = new PixelGlyph(letter.Width, letter.Height);
        for (var y = top; y <= bottom && top >= 0; y++)
        {
            var x = left + ((right - left) * (bottom - y) / Math.Max(1, bottom - top));
            for (var t = 0; t < Math.Max(1, face.Stem / 2); t++)
            {
                added[x + t, y] = 1;
            }
        }
        return face.Augment(letter, added);
    }

    /// <summary>The letter without the strokes above the small letters' top (i's dot).</summary>
    public static PixelGlyph? Dotless(PixelGlyph? i, FaceStyle face)
    {
        if (i is null)
        {
            return null;
        }
        var body = face.Body(i);
        for (var y = 0; y < face.Metrics.XTop; y++)
        {
            body.SetRow(y, new byte[body.Width]);
        }
        return face.Keep(i, body);
    }

    // a sign turned half round (¿ from ?, ¡ from !), its strokes moved down to end on the descender's row, in the face's colours
    private static PixelGlyph? Turned(PixelGlyph? sign, FaceStyle face)
    {
        if (sign is null)
        {
            return null;
        }
        var body = face.Body(sign).Turned(0);
        var bottom = body.InkRows().Bottom;
        return bottom < 0 ? null : face.Paint(body.Moved(face.Metrics.Descender - bottom));
    }

    // the full stop's strokes moved up to the middle of the small letters
    private static PixelGlyph? Middle(PixelGlyph? dot, FaceStyle face)
    {
        if (dot is null || face.Body(dot) is not { } body || body.InkRows() is not { Top: >= 0 } rows)
        {
            return null;
        }
        var down = ((face.Metrics.XTop + face.Metrics.Baseline) / 2) - ((rows.Top + rows.Bottom) / 2);
        return face.Paint(body.Moved(down));
    }

    // a small ring at the capitals' top, as large as the strokes are thick
    private static PixelGlyph Degree(FaceStyle face)
    {
        var s = Math.Clamp(face.Stem, 1, 2);
        var mask = new PixelGlyph(3 * s, face.Height);
        foreach (var (x, y) in new[] { (1, 0), (0, 1), (2, 1), (1, 2) })
        {
            for (var d = 0; d < s * s; d++)
            {
                mask[(x * s) + (d % s), face.Metrics.CapTop + (y * s) + (d / s)] = 1;
            }
        }
        return face.Paint(face.Place(mask));
    }
}

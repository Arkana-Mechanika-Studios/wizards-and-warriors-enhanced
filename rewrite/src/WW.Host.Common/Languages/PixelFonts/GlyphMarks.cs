using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// The diacritics the font builder puts on a face's own letter (<see cref="PixelFontBuilder"/>): each in two rows where the letter leaves room above it, else in
/// one; drawn wider and taller in a face of thick strokes; a letter with no room above (a capital) gives up rows of its own first. Marks below (cedilla,
/// ogonek) take the rows under the letter. The mark takes the face's colours and ring (<see cref="FaceStyle.Augment"/>).
/// </summary>
// new: not in the original; Darklands Restoration's Fonts/Marks.cs (our drawings, in the game's sizes), fitted to this game's coloured and outlined faces
internal static class GlyphMarks
{
    // new: Darklands Restoration's Marks entry: a mark's two-row and one-row shapes
    private sealed record Mark(string[] Two, string[] One, bool Below, bool AtRight = false);

    private static readonly IReadOnlyDictionary<char, Mark> All = new Dictionary<char, Mark>
    {
        ['̀'] = new(["#.", ".#"], ["#."], false),             // grave
        ['́'] = new([".#", "#."], [".#"], false),             // acute (also the Greek tonos)
        ['̂'] = new([".#.", "#.#"], ["###"], false),          // circumflex
        ['̃'] = new([".#.#", "#.#."], ["####"], false),       // tilde
        ['̄'] = new(["###"], ["###"], false),                 // macron
        ['̆'] = new(["#..#", ".##."], ["##"], false),         // breve
        ['̇'] = new(["#"], ["#"], false),                     // dot
        ['̈'] = new(["#.#"], ["#.#"], false),                 // diaeresis
        ['̊'] = new(["##", "##"], ["##"], false),             // ring
        ['̋'] = new([".#.#", "#.#."], [".#.#"], false),       // double acute
        ['̌'] = new(["#.#", ".#."], [".#."], false),          // caron
        ['̧'] = new([".#", "#."], ["#"], true),               // cedilla
        ['̦'] = new(["#", "#"], ["#"], true),                 // comma below (Romanian ș ț: not the cedilla's hook)
        ['̨'] = new(["#.", ".#"], ["#"], true, AtRight: true), // ogonek
    };

    // the letters whose own dot gives way to a mark above them
    private const string Dotted = "ij";

    /// <summary><paramref name="glyph"/> with <paramref name="mark"/> (a combining character) on it; null for a mark not drawn here or a letter without strokes.</summary>
    public static PixelGlyph? Compose(PixelGlyph glyph, char mark, char baseLetter, FaceStyle face)
    {
        if (!All.TryGetValue(mark, out var shape) || face.Body(glyph).InkRows().Top < 0)
        {
            return null;
        }
        var g = glyph;
        if (!shape.Below && Dotted.Contains(baseLetter))
        {
            g = face.Keep(g, Below(face.Body(g), face.Metrics.XTop));
        }
        var (sx, sy) = (Math.Clamp(face.Stem, 1, 2), Math.Clamp(face.Bar, 1, 2));
        // a mark's two-row shape before its one-row shape: one-row accents scaled up would all look alike
        string[][] choices = sx * sy > 1 ? [Scaled(shape.Two, sx, sy), shape.Two, Scaled(shape.One, sx, sy), shape.One] : [shape.Two, shape.One];
        return shape.Below ? Under(g, choices, shape.AtRight, face) : Over(g, choices, face.Metrics.CapRows >= 9 ? shape.Two : shape.One, face);
    }

    // a mark above: the first choice that fits over the letter (with a row between them in a large face when there is room); else the least (its two-row
    // shape in a large face, its one-row shape in a small one, as Darklands' fonts of 7 and 8 rows), the letter giving up the rows it lacks
    private static PixelGlyph Over(PixelGlyph g, string[][] choices, string[] least, FaceStyle face)
    {
        var top = g.InkRows().Top;
        var gap = !face.Outlined && face.Metrics.CapRows >= 9 ? 1 : 0;
        foreach (var rows in choices)
        {
            foreach (var space in gap > 0 ? new[] { gap, 0 } : [0])
            {
                if (rows.Length + space <= top)
                {
                    return Stamp(g, rows, Anchor(g, face, rows, false), top - space - rows.Length, face);
                }
            }
        }
        var squeezed = Squeezed(g, least.Length - top);
        return Stamp(squeezed, least, Anchor(squeezed, face, least, false), squeezed.InkRows().Top - least.Length, face);
    }

    // a mark below: the first choice that fits under the letter; else the smallest on the letter's last row
    private static PixelGlyph Under(PixelGlyph g, string[][] choices, bool atRight, FaceStyle face)
    {
        var bottom = g.InkRows().Bottom;
        var room = g.Height - 1 - bottom;
        if (room < 1)
        {
            // a face with no row under its letters (the smallest): the letter gives up its middle row and goes up one, so the mark shows
            g = Squeezed(g, 1).Moved(-1);
            (bottom, room) = (bottom - 1, 1);
        }
        var rows = choices.FirstOrDefault(c => c.Length <= room) ?? choices[^1];
        return Stamp(g, rows, Anchor(g, face, rows, atRight), room >= 1 ? bottom + 1 : bottom, face);
    }

    // the column a mark's middle goes on: the middle of the letter's strokes, or their right end (an ogonek)
    private static int Anchor(PixelGlyph g, FaceStyle face, string[] rows, bool atRight)
    {
        var (left, right) = face.Body(g).InkColumns();
        return atRight ? right - ((rows.Max(r => r.Length) - 1) / 2) : (left + right + 1) / 2;
    }

    // the letter's rows from its top to its bottom made fewer by count (the rows most like their neighbours given up), the baseline kept
    private static PixelGlyph Squeezed(PixelGlyph g, int count)
    {
        var (top, bottom) = g.InkRows();
        if (count <= 0 || bottom - top + 1 - count < 1)
        {
            return g;
        }
        var rows = Enumerable.Range(top, bottom - top + 1).Select(g.Row).ToList();
        var kept = RowFit.Squeeze(rows, rows.Count - count);
        var squeezed = new PixelGlyph(g.Width, g.Height);
        for (var r = 0; r < kept.Count; r++)
        {
            squeezed.SetRow(top + count + r, kept[r]);
        }
        return squeezed;
    }

    // a mark's rows with every pixel made sx x sy
    private static string[] Scaled(string[] rows, int sx, int sy) =>
        [.. rows.SelectMany(r => Enumerable.Repeat(string.Concat(r.Select(c => new string(c, sx))), sy))];

    // the strokes from row y down
    private static PixelGlyph Below(PixelGlyph mask, int y)
    {
        var kept = mask.Copy();
        for (var row = 0; row < y; row++)
        {
            kept.SetRow(row, new byte[mask.Width]);
        }
        return kept;
    }

    // the mark's rows put down with their middle column on anchor from row y0 (the glyph widened when the mark is wider than it), in the face's colours
    private static PixelGlyph Stamp(PixelGlyph g, string[] rows, int anchor, int y0, FaceStyle face)
    {
        var width = rows.Max(r => r.Length);
        var x0 = anchor - ((width - 1) / 2);
        var shift = Math.Max(0, -x0 + (face.Outlined ? 1 : 0));
        var needed = Math.Max(g.Width + shift, x0 + shift + width + (face.Outlined ? 1 : 0));
        var target = needed > g.Width || shift > 0 ? g.Widened(needed, shift) : g;
        var added = new PixelGlyph(target.Width, target.Height);
        for (var r = 0; r < rows.Length; r++)
        {
            for (var x = 0; x < rows[r].Length; x++)
            {
                if (rows[r][x] == '#')
                {
                    added[x0 + shift + x, y0 + r] = 1;
                }
            }
        }
        return face.Augment(target, added, mark: true);
    }
}

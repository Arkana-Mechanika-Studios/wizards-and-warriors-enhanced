using System.Text;

using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// Our own pixel drawings of the letters no face of the game has a look-alike for (<c>pixel-glyphs.txt</c> beside this file: a few Latin; the Russian ones
/// only for the converter's letter guess, <see cref="PixelFontBuilder.Russian"/>),
/// each fitted to a face (<see cref="Fit"/>): its rows stretched or squeezed to the face's capitals or small letters, widened to the face's letters, its
/// strokes made as thick as the face's, then given the face's colours and ring.
/// </summary>
// new: not in the original; Darklands Restoration's PixelFontBuilder designs and Fit, for faces of every size
internal static class GlyphDesigns
{
    /// <summary>A drawing: a capital (six rows and a descender row) or a small letter (an ascender row, four rows, a descender row).</summary>
    // new: Darklands Restoration's glyph design (its PixelGlyphs.txt entry)
    public sealed record Design(bool Upper, byte[][] Rows)
    {
        /// <summary>Pixels across.</summary>
        public int Width => Rows[0].Length;
    }

    private const string Resource = "WW.Host.Common.Languages.PixelFonts.pixel-glyphs.txt";

    // the usual width of a capital's drawing
    private const double DrawnCapWidth = 5;

    /// <summary>Every drawing, by its letter.</summary>
    public static IReadOnlyDictionary<char, Design> All => Drawn.Value;

    private static readonly Lazy<Dictionary<char, Design>> Drawn = new(Read);

    /// <summary>
    /// A drawing fitted to <paramref name="face"/> as a mask of the face's height: a capital to its capitals' rows, a small letter to its small letters' (a
    /// capital's drawing <paramref name="asSmall"/>: to the small letters' rows, for a face of small capitals); null when the face has no room.
    /// </summary>
    public static PixelGlyph? Fit(Design design, FaceStyle face, bool asSmall)
    {
        var m = face.Metrics;
        var kx = WidthScale(face);
        var rows = design.Rows.Select(r => Wider(r, kx)).ToList();
        var mask = new PixelGlyph(rows[0].Length, m.Height);
        if (design.Upper)
        {
            var (top, count) = asSmall ? (m.XTop, m.XRows) : (m.CapTop, m.CapRows);
            var body = RowFit.Fit(rows[..6], count);
            Put(mask, body, top);
            Outward(mask, rows[6], body[^1], m.Baseline + 1, m.Descender, down: true);
        }
        else
        {
            var body = RowFit.Fit(rows[1..5], m.XRows);
            Put(mask, body, m.XTop);
            Outward(mask, rows[0], body[0], m.XTop - 1, m.CapTop, down: false);
            Outward(mask, rows[5], body[^1], m.Baseline + 1, m.Descender, down: true);
        }
        Thicken(mask, face.Stem, horizontal: true);
        Thicken(mask, face.Bar, horizontal: false);
        return mask.InkRows().Top < 0 ? null : face.Paint(face.Place(mask));
    }

    // how many columns a drawing's column becomes: the whole number that brings a capital's drawing nearest the face's capitals once its strokes are thick
    private static int WidthScale(FaceStyle face) =>
        Enumerable.Range(1, 3).OrderBy(k => Math.Abs((DrawnCapWidth * k) + Math.Max(0, face.Stem - k) - face.CapWidth)).ThenByDescending(k => k).First();

    private static byte[] Wider(byte[] row, int k) => [.. row.SelectMany(b => Enumerable.Repeat(b, k))];

    private static void Put(PixelGlyph mask, List<byte[]> rows, int top)
    {
        for (var r = 0; r < rows.Count; r++)
        {
            mask.SetRow(top + r, rows[r]);
        }
    }

    // an ascender (or descender) row next to the letter, and where the face has more such rows, only the strokes that go on from the letter's own row
    // continue into them (a stem lengthens; a bar stays one row)
    private static void Outward(PixelGlyph mask, byte[] row, byte[] letter, int first, int last, bool down)
    {
        if ((down ? first > last : first < last) || row.All(b => b == 0) || first < 0 || first >= mask.Height)
        {
            return;
        }
        mask.SetRow(first, row);
        var stems = row.Select((on, x) => (byte)(on != 0 && x < letter.Length && letter[x] != 0 ? 1 : 0)).ToArray();
        for (var y = down ? first + 1 : first - 1; down ? y <= last : y >= last; y += down ? 1 : -1)
        {
            mask.SetRow(y, stems);
        }
    }

    // every run of strokes across (or down) shorter than thickness made that long, onward where that leaves a gap before the next stroke, else back
    private static void Thicken(PixelGlyph mask, int thickness, bool horizontal)
    {
        if (thickness <= 1)
        {
            return;
        }
        var (outer, inner) = horizontal ? (mask.Height, mask.Width) : (mask.Width, mask.Height);
        bool On(int a, int b) => (horizontal ? mask[b, a] : mask[a, b]) != 0;
        void Set(int a, int b)
        {
            if (b >= 0 && b < inner)
            {
                mask[horizontal ? b : a, horizontal ? a : b] = 1;
            }
        }
        for (var a = 0; a < outer; a++)
        {
            var runs = new List<(int Start, int Length)>();
            for (var b = 0; b < inner; b++)
            {
                if (On(a, b) && (b == 0 || !On(a, b - 1)))
                {
                    var end = b;
                    while (end + 1 < inner && On(a, end + 1))
                    {
                        end++;
                    }
                    runs.Add((b, end - b + 1));
                }
            }
            foreach (var (start, length) in runs.Where(r => r.Length < thickness))
            {
                for (var n = 0; n < thickness - length; n++)
                {
                    var after = start + length + n;
                    var before = start - 1 - n;
                    if (after < inner && !On(a, after + 1))
                    {
                        Set(a, after);
                    }
                    else if (before >= 0 && !On(a, before - 1))
                    {
                        Set(a, before);
                    }
                }
            }
        }
    }

    private static Dictionary<char, Design> Read()
    {
        using var stream = typeof(GlyphDesigns).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("the pixel glyphs are not embedded");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var designs = new Dictionary<char, Design>();
        (char Letter, bool Upper)? current = null;
        var rows = new List<byte[]>();
        void End()
        {
            if (current is { } c)
            {
                if (rows.Count != (c.Upper ? 7 : 6) || rows.Any(r => r.Length != rows[0].Length))
                {
                    throw new InvalidDataException($"pixel glyph {c.Letter}: {rows.Count} rows of unequal or wrong size");
                }
                designs[c.Letter] = new Design(c.Upper, [.. rows]);
            }
            current = null;
            rows.Clear();
        }
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            // a comment is "# ..." (a glyph's row has no space)
            if (line.StartsWith("# ", StringComparison.Ordinal) || line.Trim().Length == 0)
            {
                continue;
            }
            if (line.StartsWith("@ ", StringComparison.Ordinal))
            {
                End();
                var parts = line.Split(' ');
                current = (parts[1][0], parts[2] == "upper");
                continue;
            }
            rows.Add([.. line.Trim().Select(c => (byte)(c == '#' ? 1 : 0))]);
        }
        End();
        return designs;
    }
}

/// <summary>A drawing's rows made as many as a face's: given up while too many (the row most like its neighbour), repeated evenly while too few.</summary>
// new: not in the original; Darklands Restoration's PixelFontBuilder.Squeeze, and an even stretch for the game's taller faces
internal static class RowFit
{
    /// <summary><paramref name="rows"/> made <paramref name="count"/> rows.</summary>
    public static List<byte[]> Fit(IReadOnlyList<byte[]> rows, int count) => count <= rows.Count + 1 ? Squeeze(rows, count) : Stretch(rows, count);

    /// <summary>
    /// <paramref name="rows"/> made <paramref name="count"/> rows: a row most like its neighbour given up while there are too many, the middle row doubled while
    /// too few.
    /// </summary>
    public static List<byte[]> Squeeze(IReadOnlyList<byte[]> rows, int count)
    {
        var list = rows.ToList();
        while (list.Count > count && list.Count > 1)
        {
            var (best, cost) = (list.Count / 2, int.MaxValue);
            for (var r = 1; r < list.Count - 1; r++)
            {
                var d = Math.Min(Distance(list[r], list[r - 1]), Distance(list[r], list[r + 1]));
                if (d < cost)
                {
                    (best, cost) = (r, d);
                }
            }
            list.RemoveAt(best);
        }
        while (list.Count < count && list.Count > 0)
        {
            list.Insert(list.Count / 2, (byte[])list[list.Count / 2].Clone());
        }
        return list;
    }

    // each of count rows the drawing's row its middle falls in
    private static List<byte[]> Stretch(IReadOnlyList<byte[]> rows, int count) =>
        [.. Enumerable.Range(0, count).Select(t => (byte[])rows[Math.Min(rows.Count - 1, (int)((t + 0.5) * rows.Count / count))].Clone())];

    private static int Distance(byte[] a, byte[] b) => a.Zip(b).Count(p => p.First != p.Second);
}

namespace WW.Host.Common.Ui;

/// <summary>The subtitle of the moment over a movie: its lines (the cues showing, the later cue's above) and the HD font set they are drawn in.</summary>
/// <param name="Lines">The lines, top to bottom, as the pack wrote them (the layout breaks a line too wide for the picture).</param>
/// <param name="Fonts">The font set (the language pack's own, else the shipped one): its <c>body</c> role draws the lines.</param>
// new: not in the original
internal sealed record MovieCaption(IReadOnlyList<string> Lines, FontSet Fonts);

/// <summary>
/// The subtitle's layout over a movie's picture, host-neutral as the interface's HD text: the
/// lines in the font set's <c>body</c> face, their capitals 1/22 of the picture's height (at least 14 window pixels), centred, the last line's baseline at
/// 92 % of the picture's height, inside a safe area of 5 % at each side; a line too wide is broken at spaces, then narrowed down to 85 %; white letters
/// with a dark outline and shadow over a band of black at half strength. A canvas draws the band and the runs; no host lays out anything.
/// </summary>
// new: not in the original; its text is the HD text's (TextRun, drawn by ICanvas.Text on every canvas)
internal static class SubtitleLayout
{
    private const float CapShare = 1 / 22f, LeastCapPixels = 14, BaselineShare = 0.92f, SafeShare = 0.05f, LeastShrink = 0.85f;
    private const float LineStep = 1.75f;           // a line's step down, in capital heights (the capitals, the descenders, a gap)
    private const float BandMargin = 0.6f;          // the band's room above the first line's capitals and below the last line's descenders, in capital heights
    private const float BandKeep = 0.5f;            // what the band keeps of the picture under it (half black)
    private const float OutlineShare = 1 / 9f, ShadowShare = 1 / 7f;   // the outline's width and the shadow's depth, of a capital height
    private static readonly (byte, byte, byte) Fill = (250, 246, 232), Edge = (0, 0, 0);

    /// <summary>The subtitle laid out: the band behind it (canvas pixels, both corners included) and its runs.</summary>
    /// <param name="Band">The band's rectangle.</param>
    /// <param name="Runs">A run a line, top to bottom.</param>
    /// <param name="BandKeep">What the band keeps of the picture under it.</param>
    // new: the layout's result
    public sealed record Laid((int X0, int Y0, int X1, int Y1) Band, IReadOnlyList<TextRun> Runs, float BandKeep);

    /// <summary>
    /// <paramref name="caption"/> laid over the picture's rectangle (<paramref name="left"/>, <paramref name="top"/>, <paramref name="width"/> x
    /// <paramref name="height"/>, canvas pixels) on a canvas whose pixel is <paramref name="density"/> window pixels; null when it has no line to show.
    /// </summary>
    public static Laid? Lay(MovieCaption caption, float left, float top, float width, float height, float density)
    {
        var role = Body(caption.Fonts);
        var cap = MathF.Max(height * CapShare, LeastCapPixels / MathF.Max(density, 0.01f));
        var room = width * (1 - (2 * SafeShare));
        var lines = caption.Lines.SelectMany(l => Broken(role, l, cap, room)).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0)
        {
            return null;
        }
        var clip = (left, top, left + width, top + height);
        var paint = new TextPaint(Fill, Edge, cap * OutlineShare, Edge, cap * ShadowShare);
        var lastBaseline = top + (height * BaselineShare);
        var runs = new List<TextRun>();
        for (var i = 0; i < lines.Count; i++)
        {
            var face = role.For(lines[i]).Face;
            var glyphs = face.Glyphs(lines[i], smallCaps: false);
            var pens = face.Pens(glyphs);
            var across = cap / face.CapUnits;
            // too wide still (a word longer than the room): narrowed, down to 85 %, then left to the clip
            var squeeze = MathF.Max(LeastShrink, MathF.Min(1, room / MathF.Max(1, pens[^1] * across)));
            var lineWidth = pens[^1] * across * squeeze;
            var baseline = lastBaseline - ((lines.Count - 1 - i) * cap * LineStep);
            runs.Add(new TextRun(lines[i], face, across * face.UnitsPerEm, (left + ((width - lineWidth) / 2), baseline), glyphs,
                [.. pens.Take(glyphs.Length).Select(p => p * across * squeeze)], paint, clip, squeeze));
        }
        var descent = Body(caption.Fonts).Face.Descent * cap / Body(caption.Fonts).Face.CapUnits;
        var bandTop = runs[0].Baseline.Y - cap - (cap * BandMargin);
        var bandBottom = lastBaseline + descent + (cap * BandMargin);
        var band = ((int)MathF.Floor(left), (int)MathF.Floor(MathF.Max(top, bandTop)), (int)MathF.Ceiling(left + width) - 1,
            (int)MathF.Ceiling(MathF.Min(top + height, bandBottom)) - 1);
        return new Laid(band, runs, BandKeep);
    }

    /// <summary>
    /// How many lines each of <paramref name="lines"/> takes over a picture of <paramref name="width"/> x <paramref name="height"/> pixels once broken at
    /// spaces (the pack check's count: more than three cover the picture).
    /// </summary>
    public static int LineCount(FontSet fonts, IReadOnlyList<string> lines, float width, float height)
    {
        var role = Body(fonts);
        var cap = MathF.Max(height * CapShare, LeastCapPixels);
        return lines.Sum(l => Broken(role, l, cap, width * (1 - (2 * SafeShare))).Count);
    }

    // the font set's body role, else the shipped set's
    private static FontRole Body(FontSet fonts) => fonts.Role("body") ?? FontSet.Default.Role("body")!;

    // a line broken at spaces so that each part fits the room at the capital height `cap` (a word wider than the room stays alone on its line)
    private static List<string> Broken(FontRole role, string line, float cap, float room)
    {
        var parts = new List<string>();
        var current = "";
        foreach (var word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var tried = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && Width(role, tried, cap) > room)
            {
                parts.Add(current);
                tried = word;
            }
            current = tried;
        }
        parts.Add(current);
        return parts;
    }

    // a text's width at the capital height `cap`, canvas pixels
    private static float Width(FontRole role, string text, float cap)
    {
        var face = role.For(text).Face;
        return face.Pens(face.Glyphs(text, smallCaps: false))[^1] * cap / face.CapUnits;
    }
}

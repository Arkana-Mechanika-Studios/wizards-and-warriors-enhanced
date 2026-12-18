using System.Runtime.InteropServices;
using StbTrueTypeSharp;
using WW.Launcher.Drawing;

namespace WW.Host.Common.Ui;

/// <summary>
/// One TrueType face of a font set (a weight of EB Garamond): its file's name (what a host that draws with its own font machinery loads), its metrics, and
/// its glyphs measured and rasterised by stb_truetype (StbTrueTypeSharp, as the launcher). Glyphs are named by their index in the face, after the font
/// set's OpenType features (<see cref="OpenTypeSingles"/>); advances and kerning (the <c>kern</c> table and GPOS pair kerning) are unhinted, so a line
/// measures the same at every size.
/// </summary>
// new: no original counterpart; the HD interface text's faces
internal sealed unsafe class TextFace
{
    private readonly StbTrueType.stbtt_fontinfo _info = new();
    private readonly GCHandle _pin;
    private readonly IReadOnlyDictionary<int, int> _features;
    private readonly IReadOnlyDictionary<int, int> _smallCaps;

    /// <summary>A face from a font file's bytes, with the features every text takes and the small capitals' feature.</summary>
    public TextFace(string name, byte[] file, IReadOnlyCollection<string> features, string smallCaps)
    {
        Name = name;
        _pin = GCHandle.Alloc(file, GCHandleType.Pinned);
        var data = (byte*)_pin.AddrOfPinnedObject();
        if (StbTrueType.stbtt_InitFont(_info, data, StbTrueType.stbtt_GetFontOffsetForIndex(data, 0)) == 0)
        {
            _pin.Free();
            throw new InvalidDataException($"{name}: not a TrueType font");
        }
        int x0, y0, x1, y1, ascent, descent, gap;
        StbTrueType.stbtt_GetCodepointBox(_info, 'H', &x0, &y0, &x1, &y1);
        CapUnits = y1 - y0;
        StbTrueType.stbtt_GetFontVMetrics(_info, &ascent, &descent, &gap);
        Descent = -descent;
        UnitsPerEm = (int)MathF.Round(1 / StbTrueType.stbtt_ScaleForMappingEmToPixels(_info, 1));
        _features = OpenTypeSingles.Of(file, features);
        _smallCaps = smallCaps.Length > 0 ? OpenTypeSingles.Of(file, [.. features, smallCaps]) : _features;
        // the small capitals' height against the capitals' (the feature's x against H), for the small letters the feature has no small capital of
        var x = StbTrueType.stbtt_FindGlyphIndex(_info, 'x');
        SmallCapitalHeight = _smallCaps.TryGetValue(x, out var xsc) && xsc != x && StbTrueType.stbtt_GetGlyphBox(_info, xsc, &x0, &y0, &x1, &y1) != 0 && CapUnits > 0
            ? (float)y1 / CapUnits : DefaultSmallCapitalHeight;
    }

    // a face without small capitals of its own: the small letters drawn as capitals this high (EB Garamond's are 0.73 of its capitals)
    private const float DefaultSmallCapitalHeight = 0.75f;

    /// <summary>
    /// The small capitals' height as a factor of the capitals': a small letter the small capitals' feature lacks (EB Garamond has none for Cyrillic) is
    /// drawn as its capital at this size, so a line of small capitals keeps its style in every script.
    /// </summary>
    // new: v14e (issue #1: a Cyrillic pack's shop strip showed plain small letters where the English shows small capitals)
    public float SmallCapitalHeight { get; }

    /// <summary>The font file's name (a host with its own font machinery loads the same file).</summary>
    public string Name { get; }

    /// <summary>The capital H's height in font units.</summary>
    public int CapUnits { get; }

    /// <summary>The face's descent below the baseline in font units (positive).</summary>
    public int Descent { get; }

    /// <summary>Font units per em.</summary>
    public int UnitsPerEm { get; }

    /// <summary>Whether the face has a glyph of its own for a character.</summary>
    public bool Has(char c) => StbTrueType.stbtt_FindGlyphIndex(_info, c) != 0;

    /// <summary>The glyphs of a text, one per character, after the features (and the small capitals' where <paramref name="smallCaps"/>).</summary>
    public int[] Glyphs(string text, bool smallCaps) => Glyphs(text, smallCaps, out _);

    /// <summary>
    /// The glyphs of a text, one per character, after the features (and the small capitals' where <paramref name="smallCaps"/>); <paramref name="made"/>
    /// marks each small letter the small capitals' feature lacks, given as its capital's glyph, to be drawn at <see cref="SmallCapitalHeight"/>.
    /// </summary>
    public int[] Glyphs(string text, bool smallCaps, out bool[] made)
    {
        var map = smallCaps ? _smallCaps : _features;
        var glyphs = new int[text.Length];
        made = new bool[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            var g = StbTrueType.stbtt_FindGlyphIndex(_info, text[i]);
            var capital = char.ToUpperInvariant(text[i]);
            if (smallCaps && !_smallCaps.ContainsKey(g) && capital != text[i] && StbTrueType.stbtt_FindGlyphIndex(_info, capital) is var c and not 0)
            {
                (g, made[i]) = (c, true);         // a small capital made of the capital: no small capital of the feature's (Cyrillic)
            }
            glyphs[i] = map.TryGetValue(g, out var swapped) ? swapped : g;
        }
        return glyphs;
    }

    /// <summary>A glyph's advance in font units.</summary>
    public int Advance(int glyph)
    {
        int advance, bearing;
        StbTrueType.stbtt_GetGlyphHMetrics(_info, glyph, &advance, &bearing);
        return advance;
    }

    /// <summary>The kerning between two glyphs in font units.</summary>
    public int Kern(int left, int right) => StbTrueType.stbtt_GetGlyphKernAdvance(_info, left, right);

    /// <summary>
    /// The pen positions of glyphs from the first's (font units), the last entry the line's width: each glyph's advance and the kerning with the next.
    /// </summary>
    public float[] Pens(IReadOnlyList<int> glyphs)
    {
        var pens = new float[glyphs.Count + 1];
        for (var i = 0; i < glyphs.Count; i++)
        {
            pens[i + 1] = pens[i] + Advance(glyphs[i]) + (i + 1 < glyphs.Count ? Kern(glyphs[i], glyphs[i + 1]) : 0);
        }
        return pens;
    }

    /// <summary>
    /// A glyph's coverage at <paramref name="scaleX"/> by <paramref name="scaleY"/> pixels a font unit and a horizontal pen shift of a pixel's fraction:
    /// its box from the pen on the baseline (pixels, y down) and one byte a pixel (0 none, 255 full); an empty glyph (a space) is 0 x 0.
    /// </summary>
    public (int Left, int Top, int Width, int Height, byte[] Coverage) Rasterise(int glyph, float scaleX, float scaleY, float shift)
    {
        int x0, y0, x1, y1;
        StbTrueType.stbtt_GetGlyphBitmapBoxSubpixel(_info, glyph, scaleX, scaleY, shift, 0, &x0, &y0, &x1, &y1);
        var (w, h) = (x1 - x0, y1 - y0);
        if (w <= 0 || h <= 0)
        {
            return (0, 0, 0, 0, []);
        }
        var coverage = new byte[w * h];
        fixed (byte* output = coverage)
        {
            StbTrueType.stbtt_MakeGlyphBitmapSubpixel(_info, output, w, h, w, scaleX, scaleY, shift, 0, glyph);
        }
        return (x0, y0, w, h, coverage);
    }
}

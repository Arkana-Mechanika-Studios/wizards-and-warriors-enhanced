using System.Runtime.InteropServices;
using StbTrueTypeSharp;

namespace WW.Launcher;

// new: TrueTypeFont, after Darklands Restoration's launcher drawing code (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>A TrueType font file, kept pinned for the rasteriser.</summary>
internal sealed unsafe class TrueTypeFont : IDisposable
{
    private readonly GCHandle _pin;

    public TrueTypeFont(byte[] file)
    {
        _pin = GCHandle.Alloc(file, GCHandleType.Pinned);
        var data = (byte*)_pin.AddrOfPinnedObject();
        Info = new StbTrueType.stbtt_fontinfo();
        if (StbTrueType.stbtt_InitFont(Info, data, StbTrueType.stbtt_GetFontOffsetForIndex(data, 0)) == 0)
        {
            _pin.Free();
            throw new InvalidDataException("not a TrueType font");
        }
    }

    public StbTrueType.stbtt_fontinfo Info { get; }

    /// <summary>Another font whose glyphs this one uses for <see cref="BorrowedCharacters"/> (a letter form this font lacks), or null.</summary>
    public TrueTypeFont? Lender { get; init; }

    /// <summary>The characters drawn from <see cref="Lender"/>.</summary>
    public string BorrowedCharacters { get; init; } = "";

    /// <summary>
    /// For a face of capitals and small capitals (Cinzel: its lowercase places hold small capitals), the font whose capitals draw the letters this one lacks
    /// (Cyrillic, Greek) in the same style: a capital as a capital, a small letter as its capital at this font's small capitals' height; or null.
    /// </summary>
    // new: v14e (issue #1: the tabs and the Play button fell back to the plain text face in mixed case in a Cyrillic pack)
    public TrueTypeFont? SmallCapitalsLender { get; init; }

    public bool Has(int codepoint) => StbTrueType.stbtt_FindGlyphIndex(Info, codepoint) != 0;

    /// <summary>The top of a character's outline above the baseline, in font units (0 when the font lacks it).</summary>
    public int Top(char c)
    {
        int x0, y0, x1, y1;
        return StbTrueType.stbtt_GetCodepointBox(Info, c, &x0, &y0, &x1, &y1) != 0 ? y1 : 0;
    }

    /// <summary>The font units in an em.</summary>
    public float UnitsPerEm => 1 / StbTrueType.stbtt_ScaleForMappingEmToPixels(Info, 1);

    public void Dispose()
    {
        if (_pin.IsAllocated)
        {
            _pin.Free();
        }
    }
}

// new: TextFace, after Darklands Restoration's launcher drawing code (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// A font at one size (in pixels per em, as CSS sizes fonts), with a fallback font for the characters it lacks.
/// Glyphs are rasterised once and kept.
/// </summary>
internal sealed unsafe class TextFace
{
    private readonly TrueTypeFont _font;
    private readonly TextFace? _fallback;
    private readonly float _scale;
    private readonly float _scaleX;
    private readonly float _pixelsPerEm;
    private readonly float _across;
    private TextFace? _lender;
    private readonly (TextFace Capitals, TextFace Small)? _smallCapitals;
    private readonly Dictionary<int, Glyph> _glyphs = [];
    private readonly Dictionary<int, TextFace> _narrowed = [];

    // new: Glyph, after Darklands Restoration's launcher drawing code (the user's own code, GPL-3): rewrite/PROVENANCE.md
    private sealed record Glyph(int Advance, int OffsetX, int OffsetY, int Width, int Height, byte[] Coverage);

    /// <summary>The font at <paramref name="pixelsPerEm"/>; <paramref name="across"/> below 1 narrows its glyphs across (their height kept).</summary>
    public TextFace(TrueTypeFont font, float pixelsPerEm, TextFace? fallback, float across = 1f)
    {
        _font = font;
        _fallback = fallback;
        _pixelsPerEm = pixelsPerEm;
        _across = across;
        _scale = StbTrueType.stbtt_ScaleForMappingEmToPixels(font.Info, pixelsPerEm);
        _scaleX = _scale * across;
        int ascent, descent, gap;
        StbTrueType.stbtt_GetFontVMetrics(font.Info, &ascent, &descent, &gap);
        Ascent = (int)Math.Round(ascent * _scale);
        LineHeight = (int)Math.Round((ascent - descent + gap) * _scale);
        if (font.SmallCapitalsLender is { } lender)
        {
            // the lender's capitals as tall as this font's capitals (H), and as tall as its small capitals (x) for the small letters, narrowed as this face is
            var em = pixelsPerEm / font.UnitsPerEm * lender.UnitsPerEm / lender.Top('H');
            _smallCapitals = (new TextFace(lender, em * font.Top('H'), null, across), new TextFace(lender, em * font.Top('x'), null, across));
        }
    }

    /// <summary>Pixels from a line's top to its baseline.</summary>
    public int Ascent { get; }

    public int LineHeight { get; }

    public int Measure(ReadOnlySpan<char> text)
    {
        var width = 0;
        for (var i = 0; i < text.Length; i++)
        {
            width += Advance(text, i);
        }
        return width;
    }

    /// <summary>Draws <paramref name="text"/> with its line's top at (x, y), with a drop shadow when <paramref name="shadow"/> is not 0; returns the x after it.</summary>
    public int Draw(Canvas canvas, ReadOnlySpan<char> text, int x, int y, uint colour, int shadow = 0, uint shadowColour = 0)
    {
        if (shadow > 0)
        {
            DrawRun(canvas, text, x + shadow, y + shadow, shadowColour);
        }
        return DrawRun(canvas, text, x, y, colour);
    }

    /// <summary>
    /// This face narrowed across so <paramref name="text"/> is no wider than <paramref name="width"/> (a language pack's word wider than its room), its
    /// height kept; this face when the text fits. Each narrowing is made once (by 1/64 steps).
    /// </summary>
    // new: not in Darklands Restoration's launcher; a language pack's words fitted to their room
    public TextFace FittedTo(ReadOnlySpan<char> text, int width)
    {
        var face = this;
        for (var step = (int)MathF.Floor(64f * width / Math.Max(1, Measure(text))); face.Measure(text) > width && step > 0; step--)
        {
            face = Across(step);
        }
        return face;
    }

    // the fallback narrowed as its face is (by 1/64 steps)
    private TextFace Across(int step)
    {
        if (!_narrowed.TryGetValue(step, out var face))
        {
            face = _narrowed[step] = new TextFace(_font, _pixelsPerEm, _fallback?.Across(step), step / 64f * _across);
        }
        return face;
    }

    /// <summary>Splits <paramref name="text"/> into lines no wider than <paramref name="width"/> (at spaces).</summary>
    public IReadOnlyList<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(candidate) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = candidate;
                }
            }
            lines.Add(line);
        }
        return lines;
    }

    private int DrawRun(Canvas canvas, ReadOnlySpan<char> text, int x, int y, uint colour)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var (_, glyph) = Of(text[i]);
            var top = y + Ascent + glyph.OffsetY;      // every glyph on this face's baseline, a fallback's and a small capital's too
            for (var gy = 0; gy < glyph.Height; gy++)
            {
                for (var gx = 0; gx < glyph.Width; gx++)
                {
                    var coverage = glyph.Coverage[gy * glyph.Width + gx];
                    if (coverage != 0)
                    {
                        canvas.Blend(x + glyph.OffsetX + gx, top + gy, colour, coverage);
                    }
                }
            }
            x += Advance(text, i);
        }
        return x;
    }

    private int Advance(ReadOnlySpan<char> text, int i)
    {
        var (face, glyph) = Of(text[i]);
        var advance = glyph.Advance;
        if (face == this && i + 1 < text.Length && _font.Has(text[i + 1]))
        {
            advance += (int)Math.Round(StbTrueType.stbtt_GetCodepointKernAdvance(_font.Info, text[i], text[i + 1]) * _scaleX);
        }
        return advance;
    }

    private (TextFace Face, Glyph Glyph) Of(char c)
    {
        if (_font.Lender is { } lender && _font.BorrowedCharacters.Contains(c))
        {
            _lender ??= new TextFace(lender, _pixelsPerEm, null, _across);
            return _lender.Of(c);
        }
        if (_smallCapitals is { } caps && !_font.Has(c) && c != ' ' && caps.Capitals._font.Has(c))
        {
            // a letter this face of capitals and small capitals lacks: the lender's capital, at the small capitals' height for a small letter
            var capital = char.ToUpperInvariant(c);
            return capital != c && caps.Capitals._font.Has(capital) ? caps.Small.Of(capital) : caps.Capitals.Of(c);
        }
        if (!_font.Has(c) && c != ' ' && _fallback is not null)
        {
            return _fallback.Of(c);
        }
        if (!_glyphs.TryGetValue(c, out var glyph))
        {
            glyph = _glyphs[c] = Rasterise(c);
        }
        return (this, glyph);
    }

    private Glyph Rasterise(int c)
    {
        int advance, bearing, w, h, xoff, yoff;
        StbTrueType.stbtt_GetCodepointHMetrics(_font.Info, c, &advance, &bearing);
        var bitmap = StbTrueType.stbtt_GetCodepointBitmap(_font.Info, _scaleX, _scale, c, &w, &h, &xoff, &yoff);
        var coverage = new byte[Math.Max(0, w * h)];
        if (bitmap != null)
        {
            new ReadOnlySpan<byte>(bitmap, coverage.Length).CopyTo(coverage);
            StbTrueType.stbtt_FreeBitmap(bitmap, null);
        }
        return new Glyph((int)Math.Round(advance * _scaleX), xoff, yoff, w, h, coverage);
    }
}

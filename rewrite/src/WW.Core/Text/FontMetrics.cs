namespace WW.Core.Text;

/// <summary>
/// A font's widths, as the text layout reads them: each glyph's width (the signed word at the start of its glyph) and the spacing after every character. The
/// glyphs' pixels are not here: the walk draws its text with its own stand-in font; only where the lines break is the
/// original's.
/// </summary>
// orig: Font_Load_ (font.c), Font_StrMax_ (font.c), Font_StrWidth_ (font.c); tests: WW.FunctionTests Window6Adapters
public sealed class FontMetrics
{
    /// <summary>The dialog window's font (<c>gFont[12]</c>, D6FNT57.FNT).</summary>
    public const int DialogFont = 12;

    private readonly short[] _widths;

    /// <summary>A font with no glyphs (every text 0 pixels wide): for a run without the game's text files, which has no text to measure either (the answers,
    /// keywords and spell names all come from those files).</summary>
    // new: the original always has its fonts (Font_Load_ at the start)
    public static FontMetrics None { get; } = new([], 0, 0);

    /// <summary>Builds the metrics from each character's width (indexed by the byte) and the spacing.</summary>
    public FontMetrics(short[] widths, short spacing, short height)
    {
        _widths = widths;
        Spacing = spacing;
        Height = height;
    }

    /// <summary>The space after each character (header +8).</summary>
    public short Spacing { get; }

    /// <summary>The line height (header +2).</summary>
    public short Height { get; }

    /// <summary>A character's glyph width; a byte beyond the font's glyphs counts 0 (the original reads past its glyph data there: UNCERTAIN, never met in the game's text).</summary>
    // orig: Font_StrMax_ (font.c); movsx ecx, word ptr [data + c * charbytes]
    public int Width(char c) => c < _widths.Length ? _widths[c] : 0;

    /// <summary>How many characters from the start of <paramref name="text"/> fit in <paramref name="width"/> pixels, each with the spacing after it.</summary>
    // orig: Font_StrMax_ (font.c); as the original behaves: the sum is signed and compared with jg, so a character that ends exactly at the width fits
    public int StrMax(string text, int start, int width)
    {
        var n = 0;
        var w = 0;
        for (var i = start; i < text.Length && text[i] != '\0'; i++)
        {
            w += Width(text[i]) + Spacing;
            if (w > width)
            {
                break;
            }
            n++;
        }
        return n;
    }

    /// <summary>The width of <paramref name="text"/> in pixels, spacing included.</summary>
    // orig: Font_StrWidth_ (font.c)
    public int StrWidth(string text)
    {
        var w = 0;
        foreach (var c in text)
        {
            w += Width(c) + Spacing;
        }
        return w;
    }
}

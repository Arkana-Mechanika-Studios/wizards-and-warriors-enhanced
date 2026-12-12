namespace WW.Content.Text;

/// <summary>How a font's glyph bytes are drawn.</summary>
// orig: Font_DrawChar_ (font.c); the D6FONT's type (+4) it switches on
public enum FontGlyphKind
{
    /// <summary>One plane: a byte 1 is the foreground colour, 0 nothing (asm_DrawChar1Plane16_).</summary>
    OnePlane = 0,

    /// <summary>Colour: a byte is a colour of the font palette's row 31; 0 and 255 are nothing (asm_DrawCharColor16_ in its plain mode 0).</summary>
    Colour = 1,
}

/// <summary>One glyph: its width and its pixels, a byte each, <see cref="GameFont.Height"/> rows of <see cref="Width"/> bytes from the top.</summary>
/// <param name="Width">Pixels across (0 for a character the font has no picture of).</param>
/// <param name="Pixels">Width x height bytes.</param>
// new: a glyph as the reader hands it on
public sealed record FontGlyph(int Width, byte[] Pixels);

/// <summary>A game font with its glyphs' pixels: what the renderer needs to write the game's text in the original's letters.</summary>
/// <param name="Kind">How the bytes are drawn.</param>
/// <param name="Height">The line height: rows a glyph.</param>
/// <param name="Spacing">Pixels added after each glyph (may be negative).</param>
/// <param name="Glyphs">The glyphs by character code, 0 to 127 (the files hold 128).</param>
// new: a font as the reader hands it on
public sealed record GameFont(FontGlyphKind Kind, int Height, int Spacing, IReadOnlyList<FontGlyph> Glyphs)
{
    /// <summary>A text's width in pixels as the original measures it: each glyph's width and the spacing (Font_StrWidth_).</summary>
    // orig: Font_StrWidth_ (font.c)
    public int Width(ReadOnlySpan<char> text)
    {
        var width = 0;
        foreach (var c in text)
        {
            width += (c < Glyphs.Count ? Glyphs[c].Width : 0) + Spacing;
        }
        return width;
    }

    /// <summary>The characters the files hold (0 to 127): the glyphs past them are a language pack's built letters (<see cref="With"/>).</summary>
    public const int OwnGlyphs = 128;

    /// <summary>
    /// The font with <paramref name="added"/> letters past its own 128 (a language pack's letters built in this font's look), each at its code point; a glyph
    /// whose pixels are not its width times this font's height is left out, and so is a code below 128 (the font's own glyphs never change).
    /// </summary>
    // new: not in the original; a language pack's built letters (rewrite/packaging/the project's design notes)
    public GameFont With(IReadOnlyDictionary<char, FontGlyph> added, out int leftOut)
    {
        ArgumentNullException.ThrowIfNull(added);
        var usable = added.Where(p => p.Key >= OwnGlyphs && p.Value.Width > 0 && p.Value.Pixels.Length == p.Value.Width * Height).ToList();
        leftOut = added.Count - usable.Count;
        if (usable.Count == 0)
        {
            return this;
        }
        var glyphs = new FontGlyph[usable.Max(p => p.Key) + 1];
        for (var c = 0; c < glyphs.Length; c++)
        {
            glyphs[c] = c < Glyphs.Count ? Glyphs[c] : Empty;
        }
        foreach (var (c, glyph) in usable)
        {
            glyphs[c] = glyph;
        }
        return this with { Glyphs = glyphs };
    }

    private static readonly FontGlyph Empty = new(0, []);
}

/// <summary>
/// Reads a font file (<c>D6FNTnn.FNT</c>) whole: the 14-byte header (the widest glyph at +0, the height at +2, the kind at +4, the spacing at +8, the bytes a
/// glyph at +12), then a glyph every "bytes a glyph": a 16-bit width, then height rows of width bytes. <see cref="TextReaders.ReadFont"/> reads the widths only.
/// </summary>
// orig: Font_Load_ (font.c), Font_DrawChar_ (font.c)
// fread(f, 14), the rest is f->data; glyph = data + c * charbytes, w = the first word,
// C: the pixels from +2 passed to asm_DrawChar1Plane16_ / asm_DrawCharColor16_ (_font.asm) with w and the height: rows of w bytes
public static class FontGlyphReader
{
    private const int Header = 14, HeightAt = 2, KindAt = 4, SpacingAt = 8, CharBytesAt = 12, Characters = 128;

    /// <summary>Reads a whole font file.</summary>
    /// <exception cref="ContentFormatException">The header or a glyph disagrees with the file's size.</exception>
    public static GameFont Read(ReadOnlyMemory<byte> file, string name)
    {
        var r = new ByteReader(file, name);
        if (file.Length < Header)
        {
            throw r.Fail("shorter than the font header");
        }
        r.Seek(HeightAt);
        var height = r.ReadInt16();
        r.Seek(KindAt);
        var kind = r.ReadUInt16();
        r.Seek(SpacingAt);
        var spacing = r.ReadInt16();
        r.Seek(CharBytesAt);
        var charBytes = r.ReadInt16();
        if (height <= 0 || charBytes < 2 || kind > 1)
        {
            throw r.Fail($"height {height}, kind {kind}, glyph size {charBytes}");
        }
        var count = Math.Min(Characters, (file.Length - Header) / charBytes);
        var glyphs = new FontGlyph[count];
        for (var c = 0; c < count; c++)
        {
            r.Seek(Header + (c * charBytes));
            var width = Math.Max(0, (int)r.ReadInt16());
            if (2 + (width * height) > charBytes)
            {
                // a width the glyph's bytes cannot hold: no picture (no file of the game has one)
                glyphs[c] = new FontGlyph(0, []);
                continue;
            }
            glyphs[c] = new FontGlyph(width, r.ReadBytes(width * height));
        }
        return new GameFont((FontGlyphKind)kind, height, spacing, glyphs);
    }
}

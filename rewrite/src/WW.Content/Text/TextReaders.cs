using WW.Core.Text;

namespace WW.Content.Text;

/// <summary>Reads the game's text files: the string table (D6STRING.DAT), the numbered messages (TEXTPAK.000) and a font's widths (D6FNTnn.FNT).</summary>
// orig: LoadStrings_ (d6string.c), OpenTextMessages_ (textmsg.c), Font_Load_ (font.c); new: every read is range checked
public static class TextReaders
{
    /// <summary>The string table's file.</summary>
    public const string StringFile = "D6STRING.DAT";
    /// <summary>The numbered messages' file.</summary>
    public const string MessageFile = "TEXTPAK.000";
    /// <summary>The dialog window's font (<c>gFont[12]</c>), as InitFonts_ loads it.</summary>
    // orig: LoadFonts_ (deep6.c); gFont[12] = Font_Load("D6FNT57.FNT")
    public const string DialogFontFile = "D6FNT57.FNT";

    /// <summary>The panel's small font (<c>gFont[8]</c>): the dialog window's answer lines.</summary>
    // orig: LoadFonts_ (deep6.c); gFont[8] = Font_Load("D6FNT47.FNT") (the name)
    public const string PanelFontFile = "D6FNT47.FNT";

    /// <summary>The bold panel font (<c>gFont[11]</c>): the talk's keywords not yet picked.</summary>
    // orig: LoadFonts_ (deep6.c); gFont[11] = Font_Load("D6FNT53.FNT")
    public const string NewWordFontFile = "D6FNT53.FNT";

    /// <summary>The journal's heading font (<c>gFont[10]</c>): a page's title and a heading's first line.</summary>
    // orig: LoadFonts_ (deep6.c); gFont[10] = Font_Load("D6FNT48.FNT")
    public const string HeadingFontFile = "D6FNT48.FNT";

    /// <summary>The map's note font (<c>gFont[3]</c>): the selected marker's text.</summary>
    // orig: LoadFonts_ (deep6.c); gFont[3] = Font_Load("D6FNT40.FNT")
    public const string NoteFontFile = "D6FNT40.FNT";

    private const int FontHeader = 14, FontSpacing = 8, FontHeight = 2, FontCharBytes = 12, Glyphs = 256;

    /// <summary>D6STRING.DAT: a count, then (number, offset) pairs, then the zero-ended texts the offsets point at (from the file's start).</summary>
    // orig: LoadStrings_ (d6string.c) reads the whole file into _sysStringBuffer; StringAddress_ reads the pairs at +4
    public static StringTable ReadStrings(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, StringFile);
        var count = r.ReadInt32();
        if (count <= 0 || 4 + 8L * count > file.Length)
        {
            throw r.Fail($"string count {count} does not fit the file");
        }
        var entries = new StringEntry[count];
        for (var i = 0; i < count; i++)
        {
            var id = r.ReadInt32();
            var offset = r.ReadInt32();
            if (offset < 0 || offset >= file.Length)
            {
                throw r.Fail($"string {id} at {offset} outside the file");
            }
            entries[i] = new StringEntry(id, offset);
        }
        return new StringTable(entries, file.ToArray());
    }

    /// <summary>TEXTPAK.000: a count, then 12-byte headers (number, offset, size), then the texts.</summary>
    // orig: OpenTextMessages_ (textmsg.c); fread(&gMsgN, 4), fread(gMsgHead, gMsgN * 12)
    public static TextPak ReadMessages(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, MessageFile);
        var count = r.ReadInt32();
        if (count <= 0 || 4 + 12L * count > file.Length)
        {
            throw r.Fail($"message count {count} does not fit the file");
        }
        var heads = new TextPakHead[count];
        for (var i = 0; i < count; i++)
        {
            var h = new TextPakHead(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            if (h.Offset < 0 || h.Size < 0 || (long)h.Offset + h.Size > file.Length)
            {
                throw r.Fail($"message {h.Number} at {h.Offset}+{h.Size} outside the file");
            }
            heads[i] = h;
        }
        return new TextPak(heads, file.ToArray());
    }

    /// <summary>A font's widths: the 14-byte header (height at +2, spacing at +8, bytes a glyph at +12), then each glyph starting with its signed width.</summary>
    // orig: Font_Load_ (font.c), Font_StrMax_ (font.c)
    // fread(f, 14), then the rest as the glyph data; the second reads the width word at c * charbytes
    public static FontMetrics ReadFont(ReadOnlyMemory<byte> file, string name)
    {
        var r = new ByteReader(file, name);
        if (file.Length < FontHeader)
        {
            throw r.Fail("shorter than the font header");
        }
        r.Seek(FontHeight);
        var height = r.ReadInt16();
        r.Seek(FontSpacing);
        var spacing = r.ReadInt16();
        r.Seek(FontCharBytes);
        var charBytes = r.ReadInt16();
        if (charBytes < 2)
        {
            throw r.Fail($"glyph size {charBytes}");
        }
        var glyphs = Math.Min(Glyphs, (file.Length - FontHeader) / charBytes);
        var widths = new short[glyphs];
        for (var c = 0; c < glyphs; c++)
        {
            r.Seek(FontHeader + c * charBytes);
            widths[c] = r.ReadInt16();
        }
        return new FontMetrics(widths, spacing, height);
    }
}

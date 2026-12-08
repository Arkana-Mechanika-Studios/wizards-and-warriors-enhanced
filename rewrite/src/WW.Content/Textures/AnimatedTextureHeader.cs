namespace WW.Content.Textures;

/// <summary>
/// The head of an animated texture set (<c>.ant</c>): its magic, plain (<c>" TNA"</c> read as a little-endian word, "ANT ") or compressed ("CNT "), then the
/// number of frames, which the spells' effects read as the set's length (the first int of the loaded record).
/// </summary>
// orig: Anim_Load_ (animtex.c); as the original behaves: the magic 0x414E5420 or 0x434E5420, then 4 bytes read into the record's +0;
// orig: Anim_Compressed_Load_ (animtex.c) reads the same word into its record's +0
public static class AnimatedTextureHeader
{
    private const uint Plain = 0x414E5420, Compressed = 0x434E5420;

    /// <summary>The set's number of frames; null when the file is not an animated texture set (the original stops with an error there).</summary>
    public static int? FrameCount(ReadOnlySpan<byte> file)
    {
        if (file.Length < 8)
        {
            return null;
        }
        var magic = BitConverter.ToUInt32(file[..4]);
        return magic is Plain or Compressed ? BitConverter.ToInt32(file[4..8]) : null;
    }

    /// <summary>
    /// The set's pictures' width and height and whether it is compressed; null when the file is not an animated texture set. A plain set gives them as two ints
    /// after the frame count, a compressed one as two words.
    /// </summary>
    // orig: Anim_Load_, Anim_Compressed_Load_ (animtex.c); their headers (AnimatedTextureSet.Read)
    public static (int Width, int Height, bool Compressed)? Picture(ReadOnlySpan<byte> file)
    {
        if (file.Length < 16)
        {
            return null;
        }
        return BitConverter.ToUInt32(file[..4]) switch
        {
            Plain => (BitConverter.ToInt32(file[8..12]), BitConverter.ToInt32(file[12..16]), false),
            Compressed => (BitConverter.ToUInt16(file[8..10]), BitConverter.ToUInt16(file[10..12]), true),
            _ => null,
        };
    }
}

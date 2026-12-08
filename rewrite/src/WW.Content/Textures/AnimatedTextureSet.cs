using WW.Content.Models;

namespace WW.Content.Textures;

/// <summary>
/// An animated texture set (<c>.ant</c> in efxgfx\), plain or compressed: its frames' 8-bit pictures, all of one size, and the shade table they are coloured by.
/// </summary>
/// <param name="Width">Width of every frame.</param>
/// <param name="Height">Height of every frame.</param>
/// <param name="Frames">The frames' colour indices, row by row.</param>
/// <param name="Shades">32 rows of 256 RGB565 colours (row 31 = full brightness), the layout of a model's palette.</param>
// orig: Anim_Load_ (animtex.c); as the original behaves: the magic, the frame count, the width, the height, 0x4000 bytes of shade table, then the frames
public sealed record AnimatedTextureSet(int Width, int Height, IReadOnlyList<byte[]> Frames, IReadOnlyList<ushort> Shades)
{
    // orig: Anim_Load_ (animtex.c); the two magics it takes, " TNA" (plain) and " TNC" (compressed, read by Anim_Compressed_Load_)
    private const uint Plain = 0x414E5420, Compressed = 0x434E5420;
    private const int HeaderBytes = 16, ShadeBytes = 0x4000;

    // orig: Anim_Compressed_Load_ (animtex.c); the magic, the frame count (4 bytes), the width and height (2 bytes each), then the shade table
    private const int CompressedHeaderBytes = 12;

    /// <summary>The set of a plain or a compressed file; null for anything else or a file cut short.</summary>
    // orig: Anim_Load_ (animtex.c); as the original behaves: a compressed file goes to Anim_Compressed_Load_
    public static AnimatedTextureSet? Read(ReadOnlySpan<byte> file)
    {
        if (file.Length >= CompressedHeaderBytes + ShadeBytes && BitConverter.ToUInt32(file[..4]) == Compressed)
        {
            return ReadCompressed(file);
        }
        if (file.Length < HeaderBytes + ShadeBytes || BitConverter.ToUInt32(file[..4]) != Plain)
        {
            return null;
        }
        int count = BitConverter.ToInt32(file[4..8]), width = BitConverter.ToInt32(file[8..12]), height = BitConverter.ToInt32(file[12..16]);
        var size = (long)width * height;
        if (count <= 0 || size <= 0 || HeaderBytes + ShadeBytes + (count * size) > file.Length)
        {
            return null;
        }
        var shades = new ushort[ModelPalette.ShadeRows * ModelPalette.ColorCount];
        for (var i = 0; i < shades.Length; i++)
        {
            shades[i] = BitConverter.ToUInt16(file[(HeaderBytes + (i * 2))..]);
        }
        var frames = new byte[count][];
        for (var f = 0; f < count; f++)
        {
            frames[f] = file.Slice(HeaderBytes + ShadeBytes + (int)(f * size), (int)size).ToArray();
        }
        return new AnimatedTextureSet(width, height, frames, shades);
    }

    // Each frame: its data's length (4 bytes), a row table (4 bytes a row: where the row starts in the data), then the data; a row is runs of a count byte, the
    // first a skip (see-through, index 0), the next that many bytes copied, and so on by turns, until the row's width is filled.
    // orig: Anim_Compressed_Load_ (animtex.c), Trans_Decode_ (trans.c); as the original behaves (the card path decodes every frame this way)
    // C: a count of 0 still swaps skip and copy; a row's runs that pass its width are cut at the width (the original's copy would run on into the next row)
    private static AnimatedTextureSet? ReadCompressed(ReadOnlySpan<byte> file)
    {
        int count = BitConverter.ToInt32(file[4..8]), width = BitConverter.ToUInt16(file[8..10]), height = BitConverter.ToUInt16(file[10..12]);
        if (count <= 0 || width <= 0 || height <= 0)
        {
            return null;
        }
        var shades = new ushort[ModelPalette.ShadeRows * ModelPalette.ColorCount];
        for (var i = 0; i < shades.Length; i++)
        {
            shades[i] = BitConverter.ToUInt16(file[(CompressedHeaderBytes + (i * 2))..]);
        }
        var frames = new byte[count][];
        var at = CompressedHeaderBytes + ShadeBytes;
        for (var f = 0; f < count; f++)
        {
            if (at + 4 + (height * 4) > file.Length)
            {
                return null;
            }
            var size = BitConverter.ToInt32(file[at..]);
            var rows = file.Slice(at + 4, height * 4);
            var dataAt = at + 4 + (height * 4);
            if (size < 0 || dataAt + size > file.Length)
            {
                return null;
            }
            frames[f] = Decoded(rows, file.Slice(dataAt, size), width, height);
            at = dataAt + size;
        }
        return new AnimatedTextureSet(width, height, frames, shades);
    }

    // orig: Trans_Decode_ (trans.c); one frame's rows, as the original behaves
    private static byte[] Decoded(ReadOnlySpan<byte> rows, ReadOnlySpan<byte> data, int width, int height)
    {
        var picture = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            var source = BitConverter.ToInt32(rows[(y * 4)..]);
            var x = 0;
            var skip = true;
            while (x < width && source >= 0 && source < data.Length)
            {
                var run = data[source++];
                if (!skip)
                {
                    var copied = Math.Min(Math.Min(run, width - x), data.Length - source);
                    data.Slice(source, copied).CopyTo(picture.AsSpan((y * width) + x, copied));
                    source += run;
                }
                x += run;
                skip = !skip;
            }
        }
        return picture;
    }
}

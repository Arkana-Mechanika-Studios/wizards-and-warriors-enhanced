using System.Buffers.Binary;
using WW.Core.Screens;

namespace WW.Content.Screens;

/// <summary>An 8-bit bitmap file as the original loads it for a mask: a byte a pixel, rows from the top.</summary>
// orig: Bitmap_LoadFromBMP_ (bitmap.c)
// the uncompressed 8-bit files the screens read as masks (SPELLMASK.BMP); the file's rows run from the bottom, 4-byte aligned
public static class IndexedPictureReader
{
    private const int DataOffset = 10, WidthOffset = 18, HeightOffset = 22, BitsOffset = 28, CompressionOffset = 30, HeaderEnd = 34;

    /// <summary>The spell book's school mask (LoadSpellPage_, pcstatus.c).</summary>
    public const string SpellMaskFile = "SPELLMASK.BMP";

    /// <summary>Reads an 8-bit uncompressed bitmap.</summary>
    /// <exception cref="ContentFormatException">Not such a file.</exception>
    public static IndexedPicture Read(ReadOnlyMemory<byte> file, string what)
    {
        var d = file.Span;
        if (d.Length < HeaderEnd || d[0] != (byte)'B' || d[1] != (byte)'M' || BinaryPrimitives.ReadUInt16LittleEndian(d[BitsOffset..]) != 8
            || BinaryPrimitives.ReadUInt32LittleEndian(d[CompressionOffset..]) != 0)
        {
            throw new ContentFormatException($"{what}: not an uncompressed 8-bit bitmap file");
        }
        var start = BinaryPrimitives.ReadInt32LittleEndian(d[DataOffset..]);
        var width = BinaryPrimitives.ReadInt32LittleEndian(d[WidthOffset..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(d[HeightOffset..]);
        var bottomUp = height > 0;
        height = Math.Abs(height);
        var stride = (width + 3) & ~3;
        if (start + stride * height > d.Length)
        {
            throw new ContentFormatException($"{what}: the pixels run past the file's end");
        }
        var pixels = new byte[width * height];
        for (var row = 0; row < height; row++)
        {
            var from = start + stride * (bottomUp ? height - 1 - row : row);
            d.Slice(from, width).CopyTo(pixels.AsSpan(row * width, width));
        }
        return new IndexedPicture(width, height, pixels);
    }
}

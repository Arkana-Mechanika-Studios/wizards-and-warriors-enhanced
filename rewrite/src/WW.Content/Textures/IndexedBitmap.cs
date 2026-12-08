namespace WW.Content.Textures;

/// <summary>
/// An 8-bit picture as the original's <c>Bitmap_LoadFromBMP</c> keeps it: <see cref="Width"/> x <see cref="Height"/> colour indices, the top row first.
/// The file's own colour table is not read: the game colours the indices with a shade table of its choosing (the forest's walls with <c>forwal.p16</c>).
/// </summary>
/// <param name="Width">Pixels across.</param>
/// <param name="Height">Pixel rows.</param>
/// <param name="Indices">Width x Height colour indices, row by row from the top.</param>
// orig: Bitmap_LoadFromBMP_ (bitmap.c) the D6BITMAP it returns (its palette field is set by the caller)
public sealed record IndexedBitmap(int Width, int Height, ReadOnlyMemory<byte> Indices)
{
    /// <summary>The colour index of pixel (x, y), y counted from the top.</summary>
    public byte this[int x, int y] => Indices.Span[(y * Width) + x];
}

/// <summary>
/// Reads an 8-bit Windows BMP as <see cref="IndexedBitmap"/>: the pixels' offset from byte 10, the width and height from byte 18, then the rows bottom first,
/// each padded to four bytes; the original turns them over so the top row comes first.
/// </summary>
// orig: Bitmap_LoadFromBMP_ (bitmap.c)
public static class IndexedBitmapReader
{
    private const int PixelOffsetAt = 10;
    private const int SizeAt = 18;

    /// <summary>Parses the whole file; a size, a pixel offset or a row count past the file's end is malformed.</summary>
    public static IndexedBitmap Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "BMP");
        reader.Seek(PixelOffsetAt);
        var pixelsAt = reader.ReadInt32();
        reader.Seek(SizeAt);
        var width = reader.ReadInt32();
        var height = reader.ReadInt32();
        if (width <= 0 || height <= 0)
        {
            throw reader.Fail($"size {width} x {height}");
        }
        var stride = (width + 3) & ~3;                  // a row padded to four bytes, as the original reads it
        if (pixelsAt < 0 || pixelsAt + ((long)stride * height) > file.Length)
        {
            throw reader.Fail($"{height} rows of {stride} bytes from {pixelsAt} pass the end ({file.Length})");
        }
        var indices = new byte[width * height];
        var source = file.Span;
        for (var row = height - 1; row >= 0; row--)    // the file's first row is the picture's last
        {
            source.Slice(pixelsAt + ((height - 1 - row) * stride), width).CopyTo(indices.AsSpan(row * width, width));
        }
        return new IndexedBitmap(width, height, indices);
    }
}

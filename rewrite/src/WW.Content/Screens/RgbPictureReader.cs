using System.Buffers.Binary;

namespace WW.Content.Screens;

/// <summary>A picture of the interface as RGBA bytes, rows from the top; alpha 0 where the original's masked load makes a pixel see-through, else 255.</summary>
/// <param name="Width">Pixels across.</param>
/// <param name="Height">Pixel rows.</param>
/// <param name="Rgba">Width x Height x 4 bytes: red, green, blue, alpha.</param>
// orig: Bmp16_LoadFromBMP_ (bmp16.c)
// the 16-bit picture it makes: two dwords (width, height) and the pixels; here kept at the file's 8 bits a channel
public sealed record RgbPicture(int Width, int Height, byte[] Rgba);

/// <summary>
/// Reads a 24-bit Windows bitmap as the original loads its interface's pictures (and an 8-bit one through its colour table, as the pointers' are) (the panels, the buttons in their states, the portraits, the save screen):
/// rows from the bottom, three bytes a pixel in blue, green, red order, each row padded to four bytes. A masked load names a colour (0xRRGGBB) whose pixels
/// are see-through; every other pixel is opaque, black included (the original turns a black pixel of a masked picture into 1 so it is not taken for the
/// see-through 0).
/// </summary>
// orig: Bmp16_LoadFromBMP_, Bmp16_MaskLoadFromBMP_ (bmp16.c); fseek 10 (the pixels' offset), fseek 18 (width, height), rows read
// C: from the last; the mask test is (g << 8) + (r << 16) + b == mask. The original's gamma (g_GammaVal, 0 by default) and its 5-6-5 packing are not
// C: applied: the renderer keeps the file's colours
public static class RgbPictureReader
{
    private const int DataOffset = 10, WidthOffset = 18, HeightOffset = 22, BitsOffset = 28, CompressionOffset = 30, HeaderEnd = 34;

    /// <summary>The colour key of the original's masked loads (Button_Mask_Create_, Bmp16_MaskLoadFromBMP_ with 0xFF00): pure green.</summary>
    public const int Green = 0x00FF00;

    /// <summary>
    /// True if the file is a bitmap of 24 bits a pixel (the original's 16-bit loads read only these), of 8 with a colour table (the pointers'), or of 32 with
    /// an alpha byte (not a file of the game: a replacement skin's own image).
    /// </summary>
    public static bool IsRgb(ReadOnlySpan<byte> file) =>
        file.Length >= HeaderEnd && file[0] == (byte)'B' && file[1] == (byte)'M' && BinaryPrimitives.ReadUInt16LittleEndian(file[BitsOffset..]) is 24 or 8 or 32;

    /// <summary>True if the file is a bitmap of 24 bits a pixel: the interface's pictures (the original's 16-bit loads read only these).</summary>
    public static bool IsTrueColour(ReadOnlySpan<byte> file) => IsRgb(file) && BinaryPrimitives.ReadUInt16LittleEndian(file[BitsOffset..]) == 24;

    /// <summary>Reads a 24-bit uncompressed bitmap; with <paramref name="mask"/> (0xRRGGBB) its pixels of that colour are see-through.</summary>
    /// <exception cref="ContentFormatException">Not such a file.</exception>
    public static RgbPicture Read(ReadOnlyMemory<byte> file, string what, int? mask = null)
    {
        var d = file.Span;
        if (!IsRgb(d) || BinaryPrimitives.ReadUInt32LittleEndian(d[CompressionOffset..]) != 0)
        {
            throw new ContentFormatException($"{what}: not an uncompressed 24-bit, 8-bit or 32-bit bitmap file");
        }
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(d[BitsOffset..]);
        var start = BinaryPrimitives.ReadInt32LittleEndian(d[DataOffset..]);
        var width = BinaryPrimitives.ReadInt32LittleEndian(d[WidthOffset..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(d[HeightOffset..]);
        var bottomUp = height > 0;
        height = Math.Abs(height);
        var stride = ((width * (bits / 8)) + 3) & ~3;
        // an 8-bit file's colour table (blue, green, red, unused) follows the 40-byte header at 14: the pointers' pictures (CreateMousePointer_, mousetim.c)
        const int ColourTable = 14 + 40;
        if (width <= 0 || start < HeaderEnd || start + ((long)stride * height) > d.Length)
        {
            throw new ContentFormatException($"{what}: the pixels run past the file's end");
        }
        var rgba = new byte[width * height * 4];
        for (var row = 0; row < height; row++)
        {
            var from = start + (stride * (bottomUp ? height - 1 - row : row));
            for (var x = 0; x < width; x++)
            {
                var at3 = bits == 8 ? ColourTable + (4 * d[from + x]) : from + (3 * x);
                if (at3 + 2 >= start && bits == 8)
                {
                    throw new ContentFormatException($"{what}: a colour index past the colour table");
                }
                if (bits == 32)
                {
                    at3 = from + (4 * x);
                }
                var (b, g, r) = (d[at3], d[at3 + 1], d[at3 + 2]);
                var at = ((row * width) + x) * 4;
                var seeThrough = mask is { } key && ((r << 16) | (g << 8) | b) == key;
                var alpha = bits == 32 ? d[at3 + 3] : (byte)255;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = seeThrough ? ((byte)0, (byte)0, (byte)0, (byte)0) : (r, g, b, alpha);
            }
        }
        return new RgbPicture(width, height, rgba);
    }
}

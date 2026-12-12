using System.Buffers.Binary;
using System.IO.Compression;

namespace WW.Content.Textures;

/// <summary>A PNG file's header: its size and how its pixels are stored.</summary>
/// <param name="Width">Pixels across.</param>
/// <param name="Height">Pixel rows.</param>
/// <param name="BitDepth">Bits a sample (1, 2, 4, 8 or 16).</param>
/// <param name="ColourType">0 grey, 2 RGB, 3 palette, 4 grey and alpha, 6 RGB and alpha.</param>
/// <param name="Interlaced">Whether the rows are stored in seven passes (Adam7).</param>
// new: not in the original; a mod's pictures
public sealed record PngHeader(int Width, int Height, int BitDepth, int ColourType, bool Interlaced);

/// <summary>
/// Reads a PNG file (a mod's picture) into RGBA rows from the top: every colour type and depth of the standard (grey, RGB, palette, each with or without
/// alpha; 1 to 16 bits), a palette's or a colour's see-through from its <c>tRNS</c> chunk. Interlaced files are refused (the picture's save keeps them
/// apart), and so is a picture past <see cref="MostSide"/> pixels a side. The chunks' checksums are not tested; the zlib stream's own check is.
/// </summary>
// new: not in the original; the PNG standard (ISO/IEC 15948), its filters and colour types, for a mod's pictures
public static class PngReader
{
    /// <summary>The widest and tallest picture taken (the GPU textures' safe size).</summary>
    public const int MostSide = 8192;

    /// <summary>The bytes of a PNG's start: its signature and its header chunk (what <see cref="Header"/> reads).</summary>
    public const int HeadBytes = 33;

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The header of a PNG from its first bytes (<see cref="HeadBytes"/> or more).</summary>
    /// <exception cref="ContentFormatException">Not a PNG this reader takes (with why).</exception>
    public static PngHeader Header(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeadBytes || !file[..8].SequenceEqual(Signature))
        {
            throw new ContentFormatException("it is not a PNG file");
        }
        if (BinaryPrimitives.ReadUInt32BigEndian(file[8..]) != 13 || !file.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            throw new ContentFormatException("its PNG header is damaged");
        }
        var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(file[16..]), BinaryPrimitives.ReadInt32BigEndian(file[20..]));
        var header = new PngHeader(width, height, file[24], file[25], file[28] == 1);
        var depths = header.ColourType switch { 0 => new[] { 1, 2, 4, 8, 16 }, 3 => [1, 2, 4, 8], 2 or 4 or 6 => [8, 16], _ => [] };
        if (!depths.Contains(header.BitDepth) || file[26] != 0 || file[27] != 0 || file[28] > 1)
        {
            throw new ContentFormatException($"its PNG header is not the standard's (colour type {header.ColourType}, {header.BitDepth} bits)");
        }
        if (width <= 0 || height <= 0 || width > MostSide || height > MostSide)
        {
            throw new ContentFormatException($"it is {width} x {height} pixels: at most {MostSide} a side");
        }
        if (header.Interlaced)
        {
            throw new ContentFormatException("it is interlaced: save it without interlacing");
        }
        return header;
    }

    /// <summary>Reads a whole PNG file: its width, height and RGBA rows from the top.</summary>
    /// <exception cref="ContentFormatException">Not a PNG this reader takes, or damaged (with why).</exception>
    public static (int Width, int Height, byte[] Rgba) Read(ReadOnlySpan<byte> file)
    {
        var header = Header(file);
        byte[]? palette = null, transparent = null;
        using var data = new MemoryStream();
        for (var at = 8; ;)
        {
            if (at + 12 > file.Length)
            {
                throw new ContentFormatException("it ends before its last chunk (IEND)");
            }
            var length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
            if (length < 0 || at + 12 + (long)length > file.Length)
            {
                throw new ContentFormatException("a chunk runs past the file's end");
            }
            var type = file.Slice(at + 4, 4);
            var body = file.Slice(at + 8, length);
            if (type.SequenceEqual("PLTE"u8))
            {
                palette = body.ToArray();
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                transparent = body.ToArray();
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                data.Write(body);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }
            at += 12 + length;
        }
        if (header.ColourType == 3 && palette is null)
        {
            throw new ContentFormatException("it has a palette's colour type but no palette (PLTE)");
        }
        return (header.Width, header.Height, Pixels(header, Unfiltered(header, data), palette, transparent));
    }

    // the bits a pixel takes
    private static int BitsPerPixel(PngHeader h) => h.BitDepth * h.ColourType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };

    // the image's rows inflated and their filters undone (each row without its filter byte)
    private static byte[] Unfiltered(PngHeader h, MemoryStream data)
    {
        var stride = (int)(((long)h.Width * BitsPerPixel(h) + 7) / 8);
        var step = Math.Max(1, BitsPerPixel(h) / 8);
        var raw = new byte[(long)(stride + 1) * h.Height];
        try
        {
            data.Position = 0;
            using var inflater = new ZLibStream(data, CompressionMode.Decompress);
            inflater.ReadExactly(raw);
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            throw new ContentFormatException($"its pixels cannot be read ({e.Message})");
        }
        var rows = new byte[(long)stride * h.Height];
        for (var y = 0; y < h.Height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var line = raw.AsSpan((y * (stride + 1)) + 1, stride);
            var row = rows.AsSpan(y * stride, stride);
            var above = y > 0 ? rows.AsSpan((y - 1) * stride, stride) : new byte[stride];
            for (var x = 0; x < stride; x++)
            {
                var (a, b, c) = (x >= step ? row[x - step] : 0, above[x], x >= step ? above[x - step] : 0);
                row[x] = (byte)(line[x] + filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new ContentFormatException($"row {y} has filter {filter}, which PNG does not have"),
                });
            }
        }
        return rows;
    }

    // the Paeth predictor: of left, above and upper left, the one nearest left + above - upper left
    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var (pa, pb, pc) = (Math.Abs(p - a), Math.Abs(p - b), Math.Abs(p - c));
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    // the rows' samples as RGBA: 16 bits kept at their high byte, fewer than 8 spread over 0 to 255 (grey) or taken as the palette's index
    private static byte[] Pixels(PngHeader h, byte[] rows, byte[]? palette, byte[]? transparent)
    {
        var stride = rows.Length / h.Height;
        var rgba = new byte[(long)h.Width * h.Height * 4];
        var wide = h.BitDepth == 16;
        Span<byte> c = stackalloc byte[4];
        for (var y = 0; y < h.Height; y++)
        {
            var row = rows.AsSpan(y * stride, stride);
            for (var x = 0; x < h.Width; x++)
            {
                var o = ((y * h.Width) + x) * 4;
                switch (h.ColourType)
                {
                    case 0:
                        var grey = Sample(row, x, h.BitDepth);
                        var g = (byte)(wide ? grey >> 8 : grey * 255 / ((1 << h.BitDepth) - 1));
                        (rgba[o], rgba[o + 1], rgba[o + 2]) = (g, g, g);
                        rgba[o + 3] = transparent is { Length: >= 2 } && BinaryPrimitives.ReadUInt16BigEndian(transparent) == grey ? (byte)0 : (byte)255;
                        break;
                    case 3:
                        var index = Sample(row, x, h.BitDepth);
                        if ((index * 3) + 2 >= palette!.Length)
                        {
                            throw new ContentFormatException($"a pixel names colour {index} of a palette of {palette.Length / 3}");
                        }
                        (rgba[o], rgba[o + 1], rgba[o + 2]) = (palette[index * 3], palette[(index * 3) + 1], palette[(index * 3) + 2]);
                        rgba[o + 3] = transparent is not null && index < transparent.Length ? transparent[index] : (byte)255;
                        break;
                    default:
                        var channels = h.ColourType switch { 2 => 3, 4 => 2, _ => 4 };
                        var bytes = wide ? 2 : 1;
                        var at = x * channels * bytes;
                        for (var k = 0; k < channels; k++)
                        {
                            c[k] = row[at + (k * bytes)];       // a 16-bit sample's high byte
                        }
                        (rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]) = h.ColourType switch
                        {
                            2 => (c[0], c[1], c[2], Opaque(row, at, bytes, transparent)),
                            4 => (c[0], c[0], c[0], c[1]),
                            _ => (c[0], c[1], c[2], c[3]),
                        };
                        break;
                }
            }
        }
        return rgba;
    }

    // an RGB pixel's alpha: 0 when it is the tRNS chunk's colour, else 255
    private static byte Opaque(ReadOnlySpan<byte> row, int at, int bytes, byte[]? transparent)
    {
        if (transparent is not { Length: >= 6 })
        {
            return 255;
        }
        for (var k = 0; k < 3; k++)
        {
            var value = bytes == 2 ? BinaryPrimitives.ReadUInt16BigEndian(row[(at + (k * 2))..]) : row[at + k];
            if (value != BinaryPrimitives.ReadUInt16BigEndian(transparent.AsSpan(k * 2)))
            {
                return 255;
            }
        }
        return 0;
    }

    // a grey or palette sample of `depth` bits (1, 2, 4, 8 or 16) at column x of a row
    private static int Sample(ReadOnlySpan<byte> row, int x, int depth) => depth switch
    {
        16 => BinaryPrimitives.ReadUInt16BigEndian(row[(x * 2)..]),
        8 => row[x],
        _ => (row[x * depth / 8] >> (8 - depth - (x * depth % 8))) & ((1 << depth) - 1),
    };
}

using System.Buffers.Binary;
using System.IO.Compression;

namespace WW.TestSupport;

/// <summary>PNG files made for tests (a mod's pictures): a header, an optional palette and see-through chunk, the rows deflated; checksums left at 0.</summary>
// new: test support; no original counterpart
public static class TestPng
{
    /// <summary>An 8-bit RGBA PNG of the pixels (rows from the top, no filter).</summary>
    public static byte[] Rgba(int width, int height, byte[] rgba)
    {
        var rows = new byte[(width * 4 + 1) * height];
        for (var y = 0; y < height; y++)
        {
            Array.Copy(rgba, y * width * 4, rows, (y * ((width * 4) + 1)) + 1, width * 4);
        }
        return Make(width, height, 6, 8, rows);
    }

    /// <summary>A PNG of the given header and rows (each with its filter byte, or any bytes), with a palette and a see-through chunk when given.</summary>
    public static byte[] Make(int width, int height, byte colourType, byte depth, byte[] rows, byte[]? plte = null, byte[]? trns = null, bool interlaced = false)
    {
        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9], header[12]) = (depth, colourType, (byte)(interlaced ? 1 : 0));
        Chunk(file, "IHDR", header);
        if (plte is not null)
        {
            Chunk(file, "PLTE", plte);
        }
        if (trns is not null)
        {
            Chunk(file, "tRNS", trns);
        }
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            z.Write(rows);
        }
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    // a chunk: length, type, body, a checksum the reader does not test
    private static void Chunk(Stream file, string type, byte[] body)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, body.Length);
        file.Write(length);
        file.Write(System.Text.Encoding.ASCII.GetBytes(type));
        file.Write(body);
        file.Write(new byte[4]);
    }
}

using System.IO.Compression;

namespace WW.Host.Common;

/// <summary>Writes a <see cref="Framebuffer"/> as a PNG file (8-bit RGB, no filtering), with the framework's deflate and no other package.</summary>
// new: no original counterpart; the viewer's way to save a picture for comparison with the original's screenshots
public static class PngWriter
{
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Encodes the picture.</summary>
    public static byte[] Encode(Framebuffer picture) => Encode(picture.Width, picture.Height, picture.Rgba);

    /// <summary>Encodes a picture given as RGBA rows, top row first (alpha is dropped).</summary>
    public static byte[] Encode(int width, int height, byte[] rgba)
    {
        using var output = new MemoryStream();
        output.Write(Signature);
        var header = new byte[13];
        WriteBigEndian(header, 0, width);
        WriteBigEndian(header, 4, height);
        header[8] = 8;      // bit depth
        header[9] = 2;      // colour type: RGB
        WriteChunk(output, "IHDR", header);
        var raw = new byte[height * ((width * 3) + 1)];
        for (var y = 0; y < height; y++)
        {
            var row = y * ((width * 3) + 1);
            raw[row] = 0;   // filter: none
            for (var x = 0; x < width; x++)
            {
                Array.Copy(rgba, ((y * width) + x) * 4, raw, row + 1 + (x * 3), 3);
            }
        }
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw);
        }
        WriteChunk(output, "IDAT", compressed.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, data.Length);
        output.Write(length);
        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++)
        {
            body[i] = (byte)type[i];
        }
        data.CopyTo(body, 4);
        output.Write(body);
        var crc = new byte[4];
        WriteBigEndian(crc, 0, (int)Crc32(body));
        output.Write(crc);
    }

    private static void WriteBigEndian(byte[] target, int at, int value)
    {
        target[at] = (byte)(value >> 24);
        target[at + 1] = (byte)(value >> 16);
        target[at + 2] = (byte)(value >> 8);
        target[at + 3] = (byte)value;
    }

    // The PNG checksum (CRC-32, reflected polynomial 0xEDB88320), bit by bit: pictures are small, a table would be static state.
    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }
}

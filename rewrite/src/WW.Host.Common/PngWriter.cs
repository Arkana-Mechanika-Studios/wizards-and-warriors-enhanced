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
    public static byte[] Encode(int width, int height, byte[] rgba) =>
        Encode(width, height, colourType: 2, channels: 3, (raw, at, y) =>
        {
            for (var x = 0; x < width; x++)
            {
                Array.Copy(rgba, ((y * width) + x) * 4, raw, at + (x * 3), 3);
            }
        });

    /// <summary>Encodes a picture given as RGBA rows, top row first, as an 8-bit RGBA PNG: each pixel's four bytes kept exactly (a see-through pixel stays so).</summary>
    public static byte[] EncodeRgba(int width, int height, byte[] rgba) =>
        Encode(width, height, colourType: 6, channels: 4, (raw, at, y) => Array.Copy(rgba, y * width * 4, raw, at, width * 4));

    /// <summary>Encodes a picture of grey levels (a byte a pixel, rows from the top) as an 8-bit grey PNG: each pixel's byte kept exactly.</summary>
    public static byte[] EncodeGrey(int width, int height, byte[] grey) =>
        Encode(width, height, colourType: 0, channels: 1, (raw, at, y) => Array.Copy(grey, y * width, raw, at, width));

    // the file: signature, header (8 bits a sample, the colour type), the rows unfiltered and deflated, the end
    private static byte[] Encode(int width, int height, byte colourType, int channels, Action<byte[], int, int> copyRow)
    {
        using var output = new MemoryStream();
        output.Write(Signature);
        var header = new byte[13];
        WriteBigEndian(header, 0, width);
        WriteBigEndian(header, 4, height);
        header[8] = 8;              // bit depth
        header[9] = colourType;     // 2 RGB, 6 RGBA, 0 grey
        WriteChunk(output, "IHDR", header);
        var stride = (width * channels) + 1;
        var raw = new byte[height * stride];
        for (var y = 0; y < height; y++)
        {
            raw[y * stride] = 0;    // filter: none
            copyRow(raw, (y * stride) + 1, y);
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

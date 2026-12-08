using System.Buffers.Binary;
using System.IO.Compression;

namespace WW.Host.Tests;

/// <summary>The host's own PNGs (PngWriter: 8-bit RGB, one zlib stream, no filtering) read back to their RGB bytes, for the tests that look at its pictures.</summary>
// new: no original counterpart; moved out of VulkanTests (Pop 1's turning tests read pictures too)
internal static class HostPng
{
    /// <summary>The picture's size and its RGB bytes, row after row from the top.</summary>
    public static (int Width, int Height, byte[] Rgb) Read(string path)
    {
        var file = File.ReadAllBytes(path);
        var at = 8;
        int width = 0, height = 0;
        using var data = new MemoryStream();
        while (at < file.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            var type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
            if (type == "IHDR")
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at + 8)), BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at + 12)));
            }
            else if (type == "IDAT")
            {
                data.Write(file, at + 8, length);
            }
            at += 12 + length;
        }
        data.Position = 0;
        using var inflated = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionMode.Decompress))
        {
            zlib.CopyTo(inflated);
        }
        var raw = inflated.ToArray();
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            Array.Copy(raw, (y * ((width * 3) + 1)) + 1, rgb, y * width * 3, width * 3);   // each row's filter byte (0) skipped
        }
        return (width, height, rgb);
    }
}

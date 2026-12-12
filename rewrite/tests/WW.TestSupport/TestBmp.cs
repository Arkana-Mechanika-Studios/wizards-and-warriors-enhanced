namespace WW.TestSupport;

/// <summary>BMP files made for tests (a mod's pictures of the game's own kind): the 14-byte file header, the 40-byte information header, the rows from the bottom.</summary>
// new: test support; no original counterpart
public static class TestBmp
{
    /// <summary>A 24-bit uncompressed BMP of the pixels (red, green, blue; rows from the top), as the game's pictures are stored.</summary>
    public static byte[] Rgb(int width, int height, byte[] rgb, short bits = 24, int compression = 0)
    {
        var stride = ((width * 3) + 3) & ~3;
        var file = new byte[54 + (stride * height)];
        (file[0], file[1]) = ((byte)'B', (byte)'M');
        BitConverter.GetBytes(file.Length).CopyTo(file, 2);
        BitConverter.GetBytes(54).CopyTo(file, 10);
        BitConverter.GetBytes(40).CopyTo(file, 14);
        BitConverter.GetBytes(width).CopyTo(file, 18);
        BitConverter.GetBytes(height).CopyTo(file, 22);
        BitConverter.GetBytes((short)1).CopyTo(file, 26);
        BitConverter.GetBytes(bits).CopyTo(file, 28);
        BitConverter.GetBytes(compression).CopyTo(file, 30);
        for (var y = 0; y < height; y++)
        {
            var row = 54 + (stride * (height - 1 - y));
            for (var x = 0; x < width; x++)
            {
                var at = ((y * width) + x) * 3;
                (file[row + (3 * x)], file[row + (3 * x) + 1], file[row + (3 * x) + 2]) = (rgb[at + 2], rgb[at + 1], rgb[at]);
            }
        }
        return file;
    }
}

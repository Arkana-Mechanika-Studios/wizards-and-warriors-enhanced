namespace WW.Host.Common;

/// <summary>The pictures of a glitch mark: the small crop around a point of the whole picture.</summary>
// new: no original counterpart; a mark's crop (rewrite/public/the project's design notes)
internal static class MarkPictures
{
    /// <summary>The side of a crop in pixels of the whole picture.</summary>
    public const int CropSize = 96;

    /// <summary>
    /// The PNG of a square of <see cref="CropSize"/> pixels centred on the point (<paramref name="fractionX"/>, <paramref name="fractionY"/>) of a picture (RGBA rows, top
    /// row first), moved in to stay inside it; the point's own pixel is marked with a red cross so the crop shows where the player pointed.
    /// </summary>
    public static byte[] Crop(byte[] rgba, int width, int height, double fractionX, double fractionY)
    {
        var size = Math.Min(CropSize, Math.Min(width, height));
        var (cx, cy) = ((int)(fractionX * width), (int)(fractionY * height));
        var (left, top) = (Math.Clamp(cx - (size / 2), 0, width - size), Math.Clamp(cy - (size / 2), 0, height - size));
        var crop = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            Buffer.BlockCopy(rgba, (((top + y) * width) + left) * 4, crop, y * size * 4, size * 4);
        }
        var (px, py) = (Math.Clamp(cx - left, 0, size - 1), Math.Clamp(cy - top, 0, size - 1));
        for (var d = -3; d <= 3; d++)
        {
            Plot(crop, size, px + d, py);
            Plot(crop, size, px, py + d);
        }
        return PngWriter.Encode(size, size, crop);
    }

    private static void Plot(byte[] rgba, int size, int x, int y)
    {
        if (x < 0 || y < 0 || x >= size || y >= size)
        {
            return;
        }
        var at = ((y * size) + x) * 4;
        (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 60, 40, 255);
    }
}

namespace WW.Host.Common.Shots;

/// <summary>
/// How far two pictures of a spot lie apart, by band: the top third (the sky in a 3D view), the middle third, the
/// bottom third (the ground) and the whole. 0 is equal, 255 is black against white.
/// </summary>
// new: no original counterpart; the shots' check
internal readonly record struct ShotScore(double Top, double Middle, double Bottom, double Overall)
{
    /// <summary>The farthest band.</summary>
    public double Max => Math.Max(Top, Math.Max(Middle, Bottom));

    /// <summary>The bands as text, one decimal each.</summary>
    public override string ToString() => FormattableString.Invariant($"{Top:0.0} / {Middle:0.0} / {Bottom:0.0} ({Overall:0.0})");
}

/// <summary>
/// The measure: both pictures are cut into blocks of <see cref="Block"/> x <see cref="Block"/> pixels, each block's mean colour is taken, and a block's
/// difference is the mean of the absolute differences of its red, green and blue means. A band's score is the mean over its blocks. Block means make the
/// measure robust: a pixel's shift, dithering or a tree's single leaf barely move it, while a sky of another colour, fog or a darker ground show at once.
/// </summary>
// new: no original counterpart; the shots' check
internal static class ShotMeasure
{
    /// <summary>The block's side in pixels.</summary>
    public const int Block = 8;

    /// <summary>
    /// How far <paramref name="b"/> lies from <paramref name="a"/>; both of one size. The blocks that touch <paramref name="skip"/> (x, y, width, height: the
    /// original's pointer) are left out.
    /// </summary>
    public static ShotScore Compare(ShotPicture a, ShotPicture b, int[]? skip = null)
    {
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentException($"pictures of {a.Width} x {a.Height} and {b.Width} x {b.Height} cannot be compared");
        }
        var (columns, rows) = ((a.Width + Block - 1) / Block, (a.Height + Block - 1) / Block);
        var sums = new double[3];
        var counts = new int[3];
        for (var row = 0; row < rows; row++)
        {
            // the band of the block's row: a third of the rows each (the middle takes the remainder)
            var band = row < rows / 3 ? 0 : row >= rows - (rows / 3) ? 2 : 1;
            for (var column = 0; column < columns; column++)
            {
                if (skip is { } r && column * Block < r[0] + r[2] && (column + 1) * Block > r[0] && row * Block < r[1] + r[3] && (row + 1) * Block > r[1])
                {
                    continue;                                   // new: Tools 1: a block under the original's pointer
                }
                sums[band] += BlockDifference(a, b, column * Block, row * Block);
                counts[band]++;
            }
        }
        double Mean(int band) => counts[band] == 0 ? 0 : sums[band] / counts[band];
        return new ShotScore(Mean(0), Mean(1), Mean(2), (sums[0] + sums[1] + sums[2]) / (counts[0] + counts[1] + counts[2]));
    }

    // the block at (x0, y0), cut at the picture's edge: the mean of |mean a - mean b| over the three channels
    private static double BlockDifference(ShotPicture a, ShotPicture b, int x0, int y0)
    {
        var (x1, y1) = (Math.Min(x0 + Block, a.Width), Math.Min(y0 + Block, a.Height));
        var pixels = (x1 - x0) * (y1 - y0);
        var difference = 0.0;
        for (var channel = 0; channel < 3; channel++)
        {
            long sumA = 0, sumB = 0;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    sumA += a.At(x, y, channel);
                    sumB += b.At(x, y, channel);
                }
            }
            difference += Math.Abs(sumA - sumB) / (double)pixels;
        }
        return difference / 3;
    }

    /// <summary>A picture's mean colour, 0 to 255 a channel.</summary>
    public static (double R, double G, double B) Mean(ShotPicture a)
    {
        var sums = new double[3];
        for (var i = 0; i < a.Rgb.Length; i++)
        {
            sums[i % 3] += a.Rgb[i];
        }
        var pixels = Math.Max(1, a.Width * a.Height);
        return (sums[0] / pixels, sums[1] / pixels, sums[2] / pixels);
    }

    /// <summary>
    /// A picture of the difference for the sheet: each pixel's absolute difference per channel, times <paramref name="gain"/> (kept to 255), so small
    /// differences show; equal pixels are black.
    /// </summary>
    public static ShotPicture Difference(ShotPicture a, ShotPicture b, int gain = 4)
    {
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentException("pictures of different sizes");
        }
        var rgb = new byte[a.Rgb.Length];
        for (var i = 0; i < rgb.Length; i++)
        {
            rgb[i] = (byte)Math.Min(255, Math.Abs(a.Rgb[i] - b.Rgb[i]) * gain);
        }
        return new ShotPicture(a.Width, a.Height, rgb);
    }
}

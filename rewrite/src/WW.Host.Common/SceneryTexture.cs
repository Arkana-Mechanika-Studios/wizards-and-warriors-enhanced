using System.Numerics;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Filter scenery colours and leaf coverage in the software view. Shrink the
// picture once, then blend adjacent sizes as the camera turns and zooms.
internal sealed class SceneryTexture
{
    private readonly TextureImage[] _levels;

    public SceneryTexture(TextureImage source)
    {
        _levels = new TextureImage[1 + BitOperations.Log2((uint)Math.Max(source.Width, source.Height))];
        _levels[0] = source;
        for (var i = 1; i < _levels.Length; i++)
            _levels[i] = Reduce(_levels[i - 1]);
    }

    public Vector4 Sample(float u, float v, float texelsPerPixel)
    {
        if (texelsPerPixel <= 1 || _levels.Length == 1) return Bilinear(_levels[0], u, v);
        // Each smaller picture represents four times the original area.
        var level = 0.5f * MathF.Log2(texelsPerPixel);
        if (level >= _levels.Length - 1) return Bilinear(_levels[^1], u, v);
        var lower = (int)level;
        return Vector4.Lerp(Bilinear(_levels[lower], u, v), Bilinear(_levels[lower + 1], u, v), level - lower);
    }

    private static TextureImage Reduce(TextureImage source)
    {
        var width = Math.Max(1, source.Width / 2);
        var height = Math.Max(1, source.Height / 2);
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                // Include the last row and column of odd-sized pictures.
                var right = (x + 1) * source.Width / width;
                var bottom = (y + 1) * source.Height / height;
                var sum = Vector4.Zero;
                for (var row = 2 * y; row < bottom; row++)
                    for (var col = 2 * x; col < right; col++)
                        sum += At(source, col, row);
                var mean = sum / ((right - 2 * x) * (bottom - 2 * y));
                var i = (y * width + x) * 4;
                pixels[i] = (byte)MathF.Round(mean.X);
                pixels[i + 1] = (byte)MathF.Round(mean.Y);
                pixels[i + 2] = (byte)MathF.Round(mean.Z);
                pixels[i + 3] = (byte)MathF.Round(mean.W);
            }
        }
        return new TextureImage(width, height, pixels);
    }

    // Interpolate across the join between repeats as well as within a tile.
    private static Vector4 Bilinear(TextureImage surface, float u, float v)
    {
        var width = surface.Width;
        var height = surface.Height;
        var x = u * width - 0.5f;
        var y = v * height - 0.5f;
        var left = (int)MathF.Floor(x);
        var top = (int)MathF.Floor(y);
        var x0 = Wrap(left, width);
        var y0 = Wrap(top, height);
        var x1 = x0 + 1 == width ? 0 : x0 + 1;
        var y1 = y0 + 1 == height ? 0 : y0 + 1;
        var a = Vector4.Lerp(At(surface, x0, y0), At(surface, x1, y0), x - left);
        var b = Vector4.Lerp(At(surface, x0, y1), At(surface, x1, y1), x - left);
        return Vector4.Lerp(a, b, y - top);
    }

    internal static int Wrap(int value, int size) => ((value % size) + size) % size;

    private static Vector4 At(TextureImage image, int x, int y)
    {
        var i = (y * image.Width + x) * 4;
        var pixels = image.Rgba;
        return new Vector4(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }
}

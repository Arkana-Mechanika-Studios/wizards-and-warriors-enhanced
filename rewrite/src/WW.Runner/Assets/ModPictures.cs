using WW.Content;
using WW.Content.Mods;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>
/// A mod's pictures laid over the game's: where the game makes a picture of a file or of a texture, the picture
/// of that name a played mod brings (<see cref="IGameFiles.Picture"/>) takes its place. A PNG of any size: the picture keeps the original's size, its pixels the
/// mod's picture brought to that size (so whatever reads pixels sees the mod's: the software drawing, a shadow's outline), and a larger one is its
/// <see cref="TextureImage.Detail"/>, which the GPU samples. A PNG's alpha is its see-through (0 where the original's colour 0 is).
/// </summary>
// new: not in the original
public static class ModPictures
{
    /// <summary>The picture made from game file <paramref name="path"/> (<c>itemicon/i_2hand.bmp</c>), or a played mod's of its name in its place.</summary>
    public static TextureImage OfFile(IGameFiles files, string path, TextureImage image) => Over(files, ModAssets.FileName(path), image);

    /// <summary>The picture <paramref name="image"/> of name <paramref name="name"/> (<see cref="ModAssets"/>), or a played mod's of that name in its place.</summary>
    public static TextureImage Over(IGameFiles files, string name, TextureImage image)
    {
        if (files.Picture(name) is not { } png)
        {
            return image;
        }
        int width, height;
        byte[] rgba;
        try
        {
            (width, height, rgba) = PngReader.Read(png);
        }
        catch (ContentFormatException)
        {
            return image;           // the checker refuses such a file; a game played keeps the original's picture
        }
        var mod = new TextureImage(width, height, rgba);
        if (width == image.Width && height == image.Height)
        {
            return mod;
        }
        return new TextureImage(image.Width, image.Height, Resized(mod, image.Width, image.Height))
        {
            Detail = width >= image.Width && height >= image.Height ? mod : null,
        };
    }

    /// <summary>
    /// A picture brought to another size: each pixel the average of the source's pixels it covers (their colours weighed by their alpha) when it shrinks, the
    /// nearest when it grows.
    /// </summary>
    public static byte[] Resized(TextureImage source, int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var (top, bottom) = (y * source.Height / height, Math.Max((y * source.Height / height) + 1, (y + 1) * source.Height / height));
            for (var x = 0; x < width; x++)
            {
                var (left, right) = (x * source.Width / width, Math.Max((x * source.Width / width) + 1, (x + 1) * source.Width / width));
                long r = 0, g = 0, b = 0, a = 0, n = 0;
                for (var sy = top; sy < bottom; sy++)
                {
                    for (var sx = left; sx < right; sx++)
                    {
                        var i = ((sy * source.Width) + sx) * 4;
                        var alpha = source.Rgba[i + 3];
                        (r, g, b, a, n) = (r + (source.Rgba[i] * alpha), g + (source.Rgba[i + 1] * alpha), b + (source.Rgba[i + 2] * alpha), a + alpha, n + 1);
                    }
                }
                var o = ((y * width) + x) * 4;
                if (a > 0)
                {
                    (rgba[o], rgba[o + 1], rgba[o + 2]) = ((byte)(r / a), (byte)(g / a), (byte)(b / a));
                }
                rgba[o + 3] = (byte)(a / n);
            }
        }
        return rgba;
    }
}

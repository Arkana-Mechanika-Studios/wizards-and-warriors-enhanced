using WW.Runner.Assets;

namespace WW.Host.Common.Gpu;

/// <summary>
/// A picture's see-through texels (alpha 0, the original's colour index 0) take the mean colour of their opaque neighbours, or of the whole picture where none is
/// near, so that filtering and mipmaps do not tint a masked edge with index 0's colour; their alpha stays 0. Host-neutral: the SDL host's GPU textures and the Godot host's
/// textures both use it.
/// </summary>
// new: no original counterpart; the original draws index 0 as a hole and never filters
internal static class TextureDilation
{
    /// <summary>The picture's bytes, dilated (the same array when it has no holes).</summary>
    public static byte[] Of(TextureImage image)
    {
        var source = image.Rgba;
        var hasHoles = false;
        for (var i = 3; i < source.Length && !hasHoles; i += 4)
        {
            hasHoles = source[i] == 0;
        }
        if (!hasHoles)
        {
            return source;
        }
        var (w, h) = (image.Width, image.Height);
        var result = (byte[])source.Clone();
        long r = 0, g = 0, b = 0, n = 0;
        for (var i = 0; i < source.Length; i += 4)
        {
            if (source[i + 3] != 0)
            {
                (r, g, b, n) = (r + source[i], g + source[i + 1], b + source[i + 2], n + 1);
            }
        }
        var mean = n == 0 ? ((byte)0, (byte)0, (byte)0) : ((byte)(r / n), (byte)(g / n), (byte)(b / n));
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var at = ((y * w) + x) * 4;
                if (source[at + 3] != 0)
                {
                    continue;
                }
                int sr = 0, sg = 0, sb = 0, count = 0;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = (x + dx + w) % w, ny = (y + dy + h) % h;
                        var near = ((ny * w) + nx) * 4;
                        if (source[near + 3] != 0)
                        {
                            (sr, sg, sb, count) = (sr + source[near], sg + source[near + 1], sb + source[near + 2], count + 1);
                        }
                    }
                }
                (result[at], result[at + 1], result[at + 2]) = count > 0 ? ((byte)(sr / count), (byte)(sg / count), (byte)(sb / count)) : mean;
            }
        }
        return result;
    }
}

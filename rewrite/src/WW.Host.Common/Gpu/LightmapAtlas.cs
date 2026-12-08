using WW.Runner.Assets;

namespace WW.Host.Common.Gpu;

/// <summary>
/// Packs a building's many small face lightmaps into a few large pictures (pages), so a building draws with a handful of textures instead of one a face.
/// Each lightmap gets a one-luxel border copied from its edge, so bilinear filtering at a face's edge reads the face's own light, as the software renderer's
/// clamped lookup does. Every page starts with a white block: the light of a face that has no lightmap. Shelves, tallest first.
/// </summary>
// new: no original counterpart; the original draws a face's lightmap on its own (BSP_LoadSurfaceLight_ keeps one a face)
internal sealed class LightmapAtlas
{
    /// <summary>A page's width in luxels.</summary>
    public const int PageWidth = 1024;

    /// <summary>The most rows a page has.</summary>
    public const int MostRows = 4096;

    private const int WhiteBlock = 4;     // the white block with its border

    /// <summary>Where a lightmap went: its page, and the top left of its own luxels (inside the border).</summary>
    /// <param name="Page">The page.</param>
    /// <param name="X">Column of its first luxel.</param>
    /// <param name="Y">Row of its first luxel.</param>
    // new: no original counterpart
    public readonly record struct Place(int Page, int X, int Y);

    /// <summary>The pages, RGBA, <see cref="PageWidth"/> wide.</summary>
    public IReadOnlyList<TextureImage> Pages { get; }

    /// <summary>Each lightmap's place, in the order given; a missing lightmap's place is its page's white block.</summary>
    public IReadOnlyList<Place> Places { get; }

    /// <summary>Packs the lightmaps (null for a face without one).</summary>
    public LightmapAtlas(IReadOnlyList<TextureImage?> lightmaps)
    {
        var places = new Place[lightmaps.Count];
        var order = Enumerable.Range(0, lightmaps.Count).Where(i => lightmaps[i] is not null).OrderByDescending(i => lightmaps[i]!.Height).ThenByDescending(i => lightmaps[i]!.Width).ToList();
        var pageRows = new List<int>();
        int page = 0, x = WhiteBlock, y = 0, shelf = WhiteBlock;
        pageRows.Add(WhiteBlock);
        foreach (var i in order)
        {
            var (w, h) = (lightmaps[i]!.Width + 2, lightmaps[i]!.Height + 2);
            if (x + w > PageWidth)
            {
                (x, y, shelf) = (0, y + shelf, 0);
            }
            if (y + h > MostRows)
            {
                page++;
                pageRows.Add(WhiteBlock);
                (x, y, shelf) = (WhiteBlock, 0, WhiteBlock);
            }
            places[i] = new Place(page, x + 1, y + 1);
            pageRows[page] = Math.Max(pageRows[page], y + h);
            x += w;
            shelf = Math.Max(shelf, h);
        }
        var pages = pageRows.Select(rows => new TextureImage(PageWidth, NextPowerOfTwo(rows), new byte[PageWidth * NextPowerOfTwo(rows) * 4])).ToList();
        foreach (var p in pages)
        {
            Blit(p, 0, 0, WhiteBlock, WhiteBlock, (_, _) => (255, 255, 255));
        }
        for (var i = 0; i < lightmaps.Count; i++)
        {
            if (lightmaps[i] is not { } map)
            {
                // a face without a lightmap is lit white: the middle of page 0's white block
                places[i] = new Place(0, 1, 1);
                continue;
            }
            var at = places[i];
            Blit(pages[at.Page], at.X - 1, at.Y - 1, map.Width + 2, map.Height + 2, (cx, cy) =>
            {
                var (sx, sy) = (Math.Clamp(cx - 1, 0, map.Width - 1), Math.Clamp(cy - 1, 0, map.Height - 1));
                var s = ((sy * map.Width) + sx) * 4;
                return (map.Rgba[s], map.Rgba[s + 1], map.Rgba[s + 2]);
            });
        }
        Pages = pages;
        Places = places;
    }

    /// <summary>
    /// The page coordinates of a face's lightmap u v (0 to 1 across the face's own luxels, as <see cref="BspMesh"/> gives them); for a face without a lightmap, the
    /// white block's middle.
    /// </summary>
    public (float U, float V) Map(int face, TextureImage? lightmap, float u, float v)
    {
        var at = Places[face];
        var page = Pages[at.Page];
        return lightmap is null
            ? ((at.X + 1f) / page.Width, (at.Y + 1f) / page.Height)
            : ((at.X + (u * lightmap.Width)) / page.Width, (at.Y + (v * lightmap.Height)) / page.Height);
    }

    private static int NextPowerOfTwo(int n)
    {
        var p = 1;
        while (p < n)
        {
            p <<= 1;
        }
        return p;
    }

    private static void Blit(TextureImage page, int x0, int y0, int w, int h, Func<int, int, (byte R, byte G, byte B)> colour)
    {
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (r, g, b) = colour(x, y);
                var at = (((y0 + y) * page.Width) + x0 + x) * 4;
                (page.Rgba[at], page.Rgba[at + 1], page.Rgba[at + 2], page.Rgba[at + 3]) = (r, g, b, 255);
            }
        }
    }
}

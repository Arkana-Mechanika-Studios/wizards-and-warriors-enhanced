using WW.Content.Maps;
using WW.Content.Screens;
using WW.Core.Automap;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>
/// The map mode's small map in the steered member's parchment: a frame, inside it the level's map around the viewer (the pixels the party has seen), the
/// radar's dots while it is on, and the heading's arrow at the frame's middle.
/// </summary>
// orig: D6ProcessAutomap_ (d6spoke.c); while the member's ready mode is 71 (the map), the map shown (gWizardEye) and no answer awaited
// the left column's picture at (12, 352, 76, 68) (D6_Bitmap_DrawArea16_), an outline of colour 0xDF (D6_Canvas_OutLArea_), the map at (13, 353, 74, 66),
// the radar's flag (SpiritEyeStatus_ into g_bMapRadar), its dots, the arrow at (47, 383)
// orig: jhpMap_DrawWizardEye_, jhpMap_ShowWizObjects_ (jhpmap.c); Levelmap_Draw_DirArrow_ (levelmap.c)
internal static class ReadyMapValues
{
    /// <summary>The frame's place in the parchment and size.</summary>
    public const int Left = 12, Top = 352, Width = 76, Height = 68;

    /// <summary>The map's window inside the frame (one pixel in from its outline).</summary>
    public const int MapWidth = 74, MapHeight = 66;

    // the arrow's top left (frame-relative), the arrow's side
    private const int ArrowX = 47 - Left, ArrowY = 383 - Top, ArrowSide = 7;

    // the outline: the default palette's entry 0xDF as the original's captures show it; the radar's white and red (s_mapColor_WHITE, s_mapColor_RED, 5-6-5)
    private static ReadOnlySpan<byte> Outline => [41, 32, 8, 255];
    private const ushort White = 0xFFFF, Red = 0xF800;

    /// <summary>The small map's picture (the frame's size, see-through where the parchment shows), with <paramref name="dots"/> in the map's window.</summary>
    /// <param name="map">The level's map (its part and the viewer's pixel).</param>
    /// <param name="file">The level's map file (the parts' pictures and palettes).</param>
    /// <param name="pictures">The map's pictures (the arrow).</param>
    /// <param name="heading">The view's heading (steps of 1/1024 of a turn).</param>
    /// <param name="dots">The radar's dots, in the map's window.</param>
    public static TextureImage Image(LevelAutomap? map, LevelMapFile? file, AutomapPictures? pictures, float heading, IReadOnlyList<RadarDot> dots)
    {
        var rgba = new byte[Width * Height * 4];
        for (var x = 0; x < Width; x++)
        {
            Outline.CopyTo(rgba.AsSpan(x * 4));
            Outline.CopyTo(rgba.AsSpan(((Height - 1) * Width + x) * 4));
        }
        for (var y = 0; y < Height; y++)
        {
            Outline.CopyTo(rgba.AsSpan(y * Width * 4));
            Outline.CopyTo(rgba.AsSpan((y * Width + Width - 1) * 4));
        }
        if (map?.CurrentPart is { } part && file is not null)
        {
            Seen(part, file.Pixels(map.Current), file.Palette(map.Current), map.ViewX - (MapWidth >> 1), map.ViewY - (MapHeight >> 1), rgba);
        }
        foreach (var d in dots)
        {
            Rgb565.Write(d.Creature ? Red : White, 255, rgba, ((d.Y + 1) * Width + d.X + 1) * 4);
        }
        if (pictures is not null)
        {
            Arrow(pictures.Arrow, ((((int)heading & 0x3FF) + 32) & 0x3FF) >> 6, rgba);
        }
        return new TextureImage(Width, Height, rgba);
    }

    // the window's pixels from the part's picture around the viewer's pixel, each drawn where the party has seen open ground
    // orig: jhpMap_DrawWizardEye_, jhpMap_DrawBlock_, jhpMap_DrawSpan_ (jhpmap.c); the nine blocks around the viewer, a pixel where the block's ground
    // and seen bits are both set (the window lies inside the nine blocks)
    private static void Seen(AutomapPart part, ReadOnlySpan<byte> pixels, ReadOnlySpan<ushort> palette, int fromX, int fromY, byte[] rgba)
    {
        for (var y = 0; y < MapHeight; y++)
        {
            for (var x = 0; x < MapWidth; x++)
            {
                var (px, py) = (fromX + x, fromY + y);
                if (px >= 0 && py >= 0 && px < part.Width && py < part.Height && part.Seen(px, py))
                {
                    Rgb565.Write(palette[pixels[py * part.Width + px]], 255, rgba, ((y + 1) * Width + x + 1) * 4);
                }
            }
        }
    }

    // the arrow's frame (7 x 7, its see-through pixels left) at its place
    // orig: Levelmap_Draw_DirArrow_ (levelmap.c); the frame by the heading as the map book's (MapValues)
    private static void Arrow(RgbPicture p, int frame, byte[] rgba)
    {
        for (var row = 0; row < ArrowSide && row < p.Height; row++)
        {
            for (var col = 0; col < ArrowSide; col++)
            {
                var from = (row * p.Width + frame * ArrowSide + col) * 4;
                if (p.Rgba[from + 3] != 0)
                {
                    p.Rgba.AsSpan(from, 4).CopyTo(rgba.AsSpan(((ArrowY + row) * Width + ArrowX + col) * 4));
                }
            }
        }
    }
}

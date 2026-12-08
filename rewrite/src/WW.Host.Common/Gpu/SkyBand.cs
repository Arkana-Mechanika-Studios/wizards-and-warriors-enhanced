using WW.HostApi;

namespace WW.Host.Common.Gpu;

/// <summary>
/// A colour of the sky band's screen palette, as the game makes it from the band's own 5-6-5 colour each time the sky changes: the colour's bits (red and blue
/// times 8, green times 4) moved by the sky's colour less the day's blue, at dawn, dusk and night (<c>gDimBright</c>) mixed toward the sky's colour by the dim
/// weights in 256ths, all in whole numbers that may fall below 0 or rise past 255 before the end, then held to 0 to 255 and cut back to 5-6-5. The sky shader
/// (sky.hlsl, BandColour) does the same sum; the 5-6-5 result is widened as our textures are (Rgb565: the high bits repeated).
/// </summary>
// orig: MakeSkyPal2K565_ (d6spoke.c); v = (pix >> 11) * 8 + (sky.r - (origSkyRGB & 0xF8)), and so on; dimmed (w * sky >> 8) + ((256 - w) * v >> 8),
// both shifts arithmetic; clamped to 0 .. 255; stored as (r >> 3) << 11 | (g >> 2) << 5 | b >> 3
internal static class SkyBand
{
    // the day's blue the band was painted against (origSkyRGB, dword_5D7950, dword_5D7954, masked by 0xF8, 0xFC, 0xF8)
    private const int DayRed = 0x30, DayGreen = 0x68, DayBlue = 0xC0;

    /// <summary>
    /// The screen colour of the band's 5-6-5 colour <paramref name="pixel"/> under the sky's colour <paramref name="sky"/>; <paramref name="dim"/> the dim weights
    /// (0 to 255 a channel) when the band is dimmed (<c>gDimBright</c> not 0), else null.
    /// </summary>
    public static SceneColor Colour(ushort pixel, SceneColor sky, SceneColor? dim)
    {
        var red = Channel((pixel >> 11) * 8, sky.R - (DayRed & 0xF8), sky.R, dim?.R, 3);
        var green = Channel(((pixel >> 5) & 63) * 4, sky.G - (DayGreen & 0xFC), sky.G, dim?.G, 2);
        var blue = Channel((pixel & 31) * 8, sky.B - (DayBlue & 0xF8), sky.B, dim?.B, 3);
        return new SceneColor(red, green, blue);
    }

    // one channel: moved, dimmed toward the sky, held, cut to its bits and widened again
    private static byte Channel(int texel, int shift, int sky, int? weight, int dropped)
    {
        var v = texel + shift;
        if (weight is { } w)
        {
            v = ((w * sky) >> 8) + (((256 - w) * v) >> 8);
        }
        var bits = Math.Clamp(v, 0, 255) >> dropped;
        var kept = 8 - dropped;
        return (byte)((bits << dropped) | (bits >> (kept - dropped)));
    }
}

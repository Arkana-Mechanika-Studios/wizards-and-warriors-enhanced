using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common.Tests;

/// <summary>
/// The sky band's screen palette: the band's 5-6-5 bits moved by the sky's colour less the day's blue and dimmed toward the
/// sky's colour in whole numbers, held to 0 to 255 only at the end (MakeSkyPal2K565_), so a channel pushed below 0 by the move stays darker after the dim.
/// </summary>
// new: tests of SkyBand.Colour; replaces nothing in the original
public sealed class SkyBandTests
{
    // red 13 (104), green 20 (80), blue 2 (16) in 5-6-5
    private const ushort Pixel = (13 << 11) | (20 << 5) | 2;

    /// <summary>By day: red 104 + 152 held to 255, green 80 + 16 = 96, blue 16 - 152 held to 0; cut to 5-6-5 and widened.</summary>
    [Fact]
    public void TheBandMovesByTheSkyLessTheDaysBlue()
    {
        Assert.Equal(new SceneColor(255, 97, 0), SkyBand.Colour(Pixel, new SceneColor(200, 120, 40), null));
    }

    /// <summary>
    /// Dimmed by (128, 64, 200): red 100 + 128 = 228 (224 + 7), green 30 + 72 = 102 (100 + 1); blue 31 + (56 x -136 >> 8 = -30) = 1, below 8: black (held
    /// before the dim, as ours did, it would be 31).
    /// </summary>
    [Fact]
    public void TheDimWorksOnTheUnheldColour()
    {
        Assert.Equal(new SceneColor(231, 101, 0), SkyBand.Colour(Pixel, new SceneColor(200, 120, 40), new SceneColor(128, 64, 200)));
    }
}

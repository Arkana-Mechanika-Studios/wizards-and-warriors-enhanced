using System.Numerics;
using WW.Host.Common;
using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common.Tests;

/// <summary>
/// The original's air as its software renderer draws it: the per-pixel fog's tables (Pix_SetPixZTable_, Pix_NormalChanges_),
/// the trees' fill below the horizon trees (RemapFillPatterns_), a model's light row (Part_Draw_) and the far plane as a plane (SetUpFrustum_).
/// </summary>
// new: tests of PixelFog, Atmosphere.FloorFill, SpriteLight.Level for models and ViewPoint.Sees; replaces nothing in the original
public sealed class OriginalAirTests
{
    /// <summary>
    /// No fog up to the full distance; 16 tables between, table t taking (t + 1) / 16 of the percent / 255; the whole percent past the fade distance: half the
    /// fade colour by day (128), all of it by night (255).
    /// </summary>
    [Fact]
    public void TheFogTakesSixteenStepsOfThePercent()
    {
        Assert.Equal(0f, PixelFog.Amount(4000f, 4000f, 8000f, 128));
        Assert.Equal(1 / 16f * 128 / 255f, PixelFog.Amount(4001f, 4000f, 8000f, 128), 6);
        Assert.Equal(9 / 16f * 128 / 255f, PixelFog.Amount(6000f, 4000f, 8000f, 128), 6);      // halfway: table 8
        Assert.Equal(16 / 16f * 128 / 255f, PixelFog.Amount(7999f, 4000f, 8000f, 128), 6);     // the last table below the end
        Assert.Equal(128 / 255f, PixelFog.Amount(8000f, 4000f, 8000f, 128), 6);
        Assert.Equal(1f, PixelFog.Amount(50000f, 1024f, 13107f, 255), 6);                       // by night everything far is the fade colour
    }

    /// <summary>
    /// The fill below the horizon trees: the four dark pattern colours masked to 565, times 255 - perc, plus the fade colour times perc, over 256 (the mean of
    /// the four): by day (128) halfway to the fade colour.
    /// </summary>
    [Fact]
    public void TheTreesFillIsThePatternFadedByThePercent()
    {
        // masked: (0x28, 0x20, 0), (0x28, 0x18, 0), (0x18, 0x10, 0), (0x28, 0x20, 0); times 255 >> 8: 39, 31 / 39, 23 / 23, 15 / 39, 31
        var dark = Atmosphere.FloorFill(new SceneColor(0, 0, 0), 0) * 255f;
        Assert.Equal((39 + 39 + 23 + 39) / 4f, dark.X, 4);
        Assert.Equal((31 + 23 + 15 + 31) / 4f, dark.Y, 4);
        Assert.Equal(0f, dark.Z, 4);
        // by day toward white: (c * 127 >> 8) + (255 * 128 >> 8) = 0x28 -> 19 + 127, 0x20 -> 15 + 127 ...
        var day = Atmosphere.FloorFill(new SceneColor(255, 255, 255), 128) * 255f;
        Assert.Equal((19 + 19 + 11 + 19) / 4f + 127, day.X, 4);
        Assert.Equal(127f, day.Z, 4);
    }

    /// <summary>
    /// A model's row: its light plus its point light, kept within 0 to 31, not faded by depth (per-pixel colouring keeps it); a negative light is its own fixed
    /// row (the trees RenderTile_ lights from their tile), without the point light.
    /// </summary>
    [Fact]
    public void AModelsNegativeLightIsItsOwnRow()
    {
        Assert.Equal(12, SpriteLight.Level(-12, 3, fullLight: false, 9000f, 0f, 0f, perPixel: true));
        Assert.Equal(13, SpriteLight.Level(10, 3, fullLight: false, 9000f, 0f, 0f, perPixel: true));
        Assert.Equal(31, SpriteLight.Level(30, 5, fullLight: false, 9000f, 0f, 0f, perPixel: true));
        Assert.Equal(0, SpriteLight.Level(0, 0, fullLight: false, 9000f, 0f, 0f, perPixel: true));
    }

    /// <summary>The far plane is a plane along the view: a sphere off to the side, farther than the plane's depth but nearer along the view, is drawn.</summary>
    [Fact]
    public void TheFarPlaneCutsByDepth()
    {
        var view = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        Assert.True(view.Sees(new Vector3(3000, 0, 7900), 10, 4f / 3f, 8192));      // 8,450 away, 7,900 deep
        Assert.False(view.Sees(new Vector3(0, 0, 8300), 10, 4f / 3f, 8192));
    }
}

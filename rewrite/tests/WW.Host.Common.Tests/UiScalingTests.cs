using WW.Host.Common.Ui;
using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>
/// The interface's scalings: the settings' names, each scaling's filter, sharp-bilinear's sampling on a tiny
/// known picture, and the software canvas drawing every filter the same size. The GPU's shaders are tested by WW.Host.Tests (UiScalingPicturesTests).
/// </summary>
public sealed class UiScalingTests
{
    /// <summary>Each settings value names its scaling, an unknown one sharp; each scaling has its filter;.</summary>
    [Fact]
    public void EachValueNamesItsScalingAndFilter()
    {
        Assert.Equal(
            [UiScaling.Sharp, UiScaling.Smooth, UiScaling.Integer, UiScaling.Fsr, UiScaling.Sharp],
            new[] { "sharp", "smooth", "integer", "fsr", "anything" }.Select(InterfaceSkin.ScalingOf));
        Assert.Equal(
            [Sampling.Sharp, Sampling.Smooth, Sampling.Nearest, Sampling.Fsr],
            new[] { UiScaling.Sharp, UiScaling.Smooth, UiScaling.Integer, UiScaling.Fsr }.Select(UiPlacement.SamplingOf));
        Assert.Equal(UiScaling.Sharp, new SkinPainter(null!).Scaling);
    }

    /// <summary>Sharp, smooth and FSR fill the same area (the largest fit) and map the pointer the same; only whole steps differ.</summary>
    [Fact]
    public void TheFillingScalingsPlaceTheScreenAlike()
    {
        var smooth = new UiPlacement(1920, 1080, 1, UiScaling.Smooth, []);
        foreach (var scaling in new[] { UiScaling.Sharp, UiScaling.Fsr })
        {
            var place = new UiPlacement(1920, 1080, 1, scaling, []);
            Assert.Equal((smooth.Scale, smooth.Room), (place.Scale, place.Room));
            Assert.Equal(smooth.ToCanvas(101, 375), place.ToCanvas(101, 375));
            Assert.Equal(smooth.ToScreen(500, 700), place.ToScreen(500, 700));
        }
        Assert.Equal(2f, new UiPlacement(1920, 1080, 1, UiScaling.Integer, []).Scale);
    }

    /// <summary>
    /// Sharp-bilinear's position: inside a texel it stays at the middle, within 0.5 / k of an edge (k the scale) it crosses k times as fast; at 1:1 or below
    /// it is the position itself (bilinear).
    /// </summary>
    [Fact]
    public void SharpBilinearMovesOnlyNearTheEdges()
    {
        Assert.Equal(0.5f, SharpBilinear.Remap(0.6f, 2.5f), 5);
        Assert.Equal(1.0f, SharpBilinear.Remap(1.0f, 2.5f), 5);      // on the edge: half and half
        Assert.Equal(1.5f, SharpBilinear.Remap(1.8f, 2.5f), 5);      // inside the flat middle (0.3 either side at 2.5)
        Assert.Equal(0.55f, SharpBilinear.Remap(0.7f, 1.5f), 5);     // 1.5x: 0.033 past the flat middle, 1.5 times as fast
        Assert.Equal(0.7f, SharpBilinear.Remap(0.7f, 1f), 5);        // 1:1: bilinear
        Assert.Equal(0.7f, SharpBilinear.Remap(0.7f, 0.5f), 5);      // reduced: bilinear
    }

    /// <summary>
    /// A 2 x 1 picture, black then white, drawn 5 pixels wide (2.5 a texel): nearest gives 0 0 255 255 255, smooth blends across the picture
    /// (0 26 128 230 255), sharp keeps whole texels and blends only the one pixel on the edge (0 0 128 255 255); FSR is sharp on the software
    /// canvas. At exactly 2 a texel sharp is the nearest texel; at 1.5 (1280 x 720) each texel stays flat, one pixel blended between.
    /// </summary>
    [Fact]
    public void TheSoftwareCanvasFiltersATinyPicture()
    {
        var picture = new TextureImage(2, 1, [0, 0, 0, 255, 255, 255, 255, 255]);
        Assert.Equal([0, 0, 255, 255, 255], Row(picture, 5, Sampling.Nearest));
        Assert.Equal([0, 26, 128, 230, 255], Row(picture, 5, Sampling.Smooth));
        Assert.Equal([0, 0, 128, 255, 255], Row(picture, 5, Sampling.Sharp));
        Assert.Equal(Row(picture, 5, Sampling.Sharp), Row(picture, 5, Sampling.Fsr));
        Assert.Equal(Row(picture, 4, Sampling.Nearest), Row(picture, 4, Sampling.Sharp));
        Assert.Equal([0, 128, 255], Row(picture, 3, Sampling.Sharp));
        Assert.Equal([0, 128, 255], Row(picture, 3, Sampling.Smooth));     // 3 pixels of 2 texels: the middle pixel lies on the edge either way
        var wide = new TextureImage(4, 1, [0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255, 255, 255, 255, 255, 255]);
        Assert.Equal([0, 0, 0, 255, 255, 255], Row(wide, 6, Sampling.Sharp));      // 1.5x: the edge falls between two pixels, no blend
        Assert.Equal([0, 0, 42, 212, 255, 255], Row(wide, 6, Sampling.Smooth));
    }

    /// <summary>A see-through texel's colour does not bleed into its neighbour's: red beside a see-through green blends to half red over black, no green.</summary>
    [Fact]
    public void ASeeThroughTexelsColourDoesNotBleed()
    {
        var picture = new TextureImage(2, 1, [255, 0, 0, 255, 0, 255, 0, 0]);
        var screen = new Framebuffer(5, 1);
        new FramebufferCanvas(screen).Image(picture, 0, 0, 2, 1, 0, 0, 5, 1, (255, 255, 255), Sampling.Smooth);
        Assert.Equal((128, 0, 0), (screen.Rgba[8], screen.Rgba[9], screen.Rgba[10]));
        Assert.Equal((0, 0, 0), (screen.Rgba[16], screen.Rgba[17], screen.Rgba[18]));
    }

    /// <summary>Every filter draws a picture over the same rectangle of the canvas, and leaves the rest alone.</summary>
    [Fact]
    public void EveryFilterDrawsTheSameArea()
    {
        var picture = new TextureImage(4, 3, [.. Enumerable.Range(0, 4 * 3 * 4).Select(i => (byte)(i % 4 == 3 ? 255 : 40 + (i * 5)))]);
        foreach (var sampling in Enum.GetValues<Sampling>())
        {
            var screen = new Framebuffer(20, 12);
            screen.Clear(1, 2, 3);
            new FramebufferCanvas(screen).Image(picture, 0, 0, 4, 3, 2.25f, 1.5f, 11.25f, 8.25f, (255, 255, 255), sampling);
            var drawn = Enumerable.Range(0, 20 * 12).Where(p => (screen.Rgba[p * 4], screen.Rgba[(p * 4) + 1], screen.Rgba[(p * 4) + 2]) != (1, 2, 3)).ToList();
            Assert.Equal(9 * 7, drawn.Count);
            Assert.All(drawn, p => Assert.InRange(p % 20, 2, 10));
            Assert.All(drawn, p => Assert.InRange(p / 20, 1, 7));
        }
    }

    // the picture drawn across a canvas row of the given width (one row, red channel)
    private static int[] Row(TextureImage picture, int width, Sampling sampling)
    {
        var screen = new Framebuffer(width, 1);
        new FramebufferCanvas(screen).Image(picture, 0, 0, picture.Width, picture.Height, 0, 0, width, 1, (255, 255, 255), sampling);
        return [.. Enumerable.Range(0, width).Select(x => (int)screen.Rgba[x * 4])];
    }
}

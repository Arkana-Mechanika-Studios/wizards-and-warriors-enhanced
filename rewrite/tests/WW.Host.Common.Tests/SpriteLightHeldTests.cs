using WW.Host.Common;

namespace WW.Host.Common.Tests;

/// <summary>
/// Switch 1.1.25: <c>Part_DrawSprite_</c> negates a negative light as a byte and reads a faded light's low byte as signed before its
/// clamp, so the extreme lights wrap to black; Classic keeps that, Fixed (held) keeps every light within 0 to 31.
/// </summary>
// new: tests SpriteLight.Level with and without the hold
public sealed class SpriteLightHeldTests
{
    [Fact]
    public void ANegativeLightOf128WrapsInClassicAndIsTheBrightestHeld()
    {
        Assert.Equal(-128, SpriteLight.Level(-128, 0, false, 0f, 0f, 0f, perPixel: true));
        Assert.Equal(SpriteLight.Brightest, SpriteLight.Level(-128, 0, false, 0f, 0f, 0f, perPixel: true, held: true));
    }

    [Fact]
    public void ALightAndAdjustmentOver127GoBlackInClassicAndAreTheBrightestHeld()
    {
        Assert.Equal(0, SpriteLight.Level(100, 100, false, 0f, 0f, 0f, perPixel: true));
        Assert.Equal(SpriteLight.Brightest, SpriteLight.Level(100, 100, false, 0f, 0f, 0f, perPixel: true, held: true));
    }

    [Fact]
    public void LightsInTheRangeAreTheSameEitherWay()
    {
        for (sbyte light = -31; light <= 31; light++)
        {
            Assert.Equal(SpriteLight.Level(light, 0, false, 0f, 0f, 0f, perPixel: true), SpriteLight.Level(light, 0, false, 0f, 0f, 0f, perPixel: true, held: true));
        }
    }
}

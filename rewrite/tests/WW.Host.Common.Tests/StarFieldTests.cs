using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common.Tests;

/// <summary>
/// The night's stars as stars.c makes and colours them: a star's direction from its two angles
/// (RandomSphericalVector_), its colour from the gradient between the sky's colour and the brightest star's (StarsSetColors_, Color__Midpoint24_,
/// Color__Gradient16_), its index with the twinkle (StarsDraw_), and the map the sky shader reads.
/// </summary>
// new: tests of StarField; replaces nothing in the original
public sealed class StarFieldTests
{
    /// <summary>x = cos a cos b, y = cos a sin b, z = sin a, the angles in 1,024ths of a turn.</summary>
    [Fact]
    public void AStarsDirectionIsItsTwoAngles()
    {
        AssertNear(new Vector3(1, 0, 0), StarField.Direction(0, 0));
        AssertNear(new Vector3(0, 1, 0), StarField.Direction(0, 256));        // b a quarter turn: straight up
        AssertNear(new Vector3(0, 0, 1), StarField.Direction(256, 0));        // a a quarter turn: along z
        AssertNear(new Vector3(-1, 0, 0), StarField.Direction(0, 512));
    }

    /// <summary>The brightest star: the sky's colour taken toward white by the brightness, a channel cut; none by day, white at full night.</summary>
    [Fact]
    public void TheBrightestStarIsTheSkyTakenTowardWhite()
    {
        var night = new SceneColor(0, 8, 40);
        Assert.Equal(night, StarField.Brightest(night, 0f));
        Assert.Equal(new SceneColor(255, 255, 255), StarField.Brightest(night, 1f));
        Assert.Equal(new SceneColor(127, 131, 147), StarField.Brightest(night, 0.5f));    // (255 - 0) / 2 = 127.5 cut; 8 + 123.5; 40 + 107.5
    }

    /// <summary>The gradient: entry 0 the sky's colour, entry k a + k (b - a) / 32 cut, entry 31 the brightest itself (not 31 / 32 of the way).</summary>
    [Fact]
    public void TheGradientEndsOnTheBrightestStar()
    {
        var (sky, top) = (new SceneColor(0, 8, 40), new SceneColor(255, 255, 255));
        Assert.Equal(sky, StarField.Gradient(sky, top, 0));
        Assert.Equal(new SceneColor(127, 131, 147), StarField.Gradient(sky, top, 16));       // 16 * 255 / 32 = 127.5; 8 + 123.5; 40 + 107.5
        Assert.Equal(new SceneColor(239, 239, 241), StarField.Gradient(sky, top, 30));       // 30 / 32 of the way: 239.06, 8 + 231.56, 40 + 201.56
        Assert.Equal(top, StarField.Gradient(sky, top, 31));
        Assert.Equal(new SceneColor(0, 0, 0), StarField.Gradient(new SceneColor(200, 0, 0), new SceneColor(0, 0, 0), 31));
        Assert.Equal(new SceneColor(100, 0, 0), StarField.Gradient(new SceneColor(200, 0, 0), new SceneColor(0, 0, 0), 16));    // a falling channel
    }

    /// <summary>A star's index this frame: its light plus the twinkle (0 to 3), at most 31.</summary>
    [Fact]
    public void TheTwinkleStopsAtTheLastColour()
    {
        Assert.Equal(5, StarField.Index(5, 0));
        Assert.Equal(8, StarField.Index(5, 3));
        Assert.Equal(31, StarField.Index(30, 3));
    }

    /// <summary>1,024 stars, lights 0 to 31; the map holds nearly all of them, each at its direction's texel, its light in blue and its mark in alpha.</summary>
    [Fact]
    public void TheMapHoldsTheStarsWhereTheyLie()
    {
        var stars = StarField.Make();
        Assert.Equal(StarField.Stars, stars.Count);
        Assert.All(stars, s => Assert.InRange(s.Light, 0, StarField.Colours - 1));
        var map = StarField.Map(stars, out var lost);
        Assert.InRange(lost, 0, 8);
        var marked = 0;
        for (var i = 3; i < map.Length; i += 4)
        {
            marked += map[i] == 255 ? 1 : 0;
        }
        Assert.Equal(StarField.Stars - lost, marked);
        var (direction, light) = stars[0];
        var (u, v) = StarField.MapPlace(direction);
        var at = (((int)v * StarField.MapWidth) + (int)u) * 4;
        Assert.Equal(255, map[at + 3]);
        Assert.Equal(light, map[at + 2]);
        Assert.Equal((u - (int)u) * 256, map[at], 1.0);
        // straight up is the map's top row, along +z a quarter across, along -x half across the middle row
        Assert.Equal(0f, StarField.MapPlace(Vector3.UnitY).V, 3);
        Assert.Equal(StarField.MapWidth / 4f, StarField.MapPlace(Vector3.UnitZ).U, 2);
        Assert.Equal(StarField.MapHeight / 2f, StarField.MapPlace(Vector3.UnitZ).V, 2);
        Assert.Equal(StarField.MapWidth / 2f, StarField.MapPlace(-Vector3.UnitX).U, 2);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 5);
        Assert.Equal(expected.Y, actual.Y, 5);
        Assert.Equal(expected.Z, actual.Z, 5);
    }
}

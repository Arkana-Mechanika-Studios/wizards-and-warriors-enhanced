using System.Numerics;
using WW.Host.Common;

namespace WW.Host.Common.Tests;

/// <summary>
/// An upright (y-locked) sprite's right: level and across the line from the object's place to the eye, its texel 0 on the
/// left as the eye sees it (Part_DrawSpriteLocY_), whatever the eye's height.
/// </summary>
// new: tests of UprightSprite.Right; replaces nothing in the original
public sealed class UprightSpriteTests
{
    [Fact]
    public void LookingAlongZTheRightIsX()
    {
        // the eye looks along +z at the object: the camera's right is +x, and so is the square's
        Assert.Equal(new Vector3(1, 0, 0), UprightSprite.Right(new Vector3(0, 0, 5000), Vector3.Zero, Vector3.UnitY));

        // seen from high above (looking down at it) the right stays level: the square does not lean back
        Assert.Equal(new Vector3(1, 0, 0), UprightSprite.Right(new Vector3(0, 0, 5000), new Vector3(0, 9000, 0), Vector3.UnitY));
    }

    [Fact]
    public void TheRightTurnsWithTheLineFromThePlace()
    {
        // the eye east of the object, looking west (-x): the right is +z
        var right = UprightSprite.Right(new Vector3(0, 0, 0), new Vector3(3000, 100, 0), Vector3.UnitY);
        Assert.Equal(0f, right.X, 5);
        Assert.Equal(1f, right.Z, 5);
    }

    [Fact]
    public void AnEyeOverThePlaceTakesTheFallback() =>
        Assert.Equal(new Vector3(0, 0, 1), UprightSprite.Right(new Vector3(5, 0, 7), new Vector3(5, 9000, 7), new Vector3(0, 0, 1)));
}

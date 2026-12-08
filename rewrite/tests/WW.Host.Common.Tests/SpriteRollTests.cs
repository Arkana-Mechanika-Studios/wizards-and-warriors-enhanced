using System.Numerics;

namespace WW.Host.Common.Tests;

/// <summary>A sprite stays upright in the world against the camera's lean (Part_DrawSprite_).</summary>
// orig: Part_DrawSprite_ (model.c): the corners turned by the camera's roll
public sealed class SpriteRollTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(-0.7)]
    [InlineData(1.2)]
    public void ALeaningCameraGivesTheSpriteTheWorldsRightAndUp(double lean)
    {
        // the camera looks along z and leans by an angle: its right and up are the world's turned about z
        var (sin, cos) = ((float)Math.Sin(lean), (float)Math.Cos(lean));
        var (right, up) = SpriteRoll.Axes(new Vector3(cos, sin, 0), new Vector3(-sin, cos, 0));
        Assert.True(Vector3.Distance(Vector3.UnitX, right) < 1e-5f);
        Assert.True(Vector3.Distance(Vector3.UnitY, up) < 1e-5f);
    }

    [Fact]
    public void AnUprightCameraAndOneLookingStraightUpLeaveTheAxesAlone()
    {
        var (right, up) = SpriteRoll.Axes(Vector3.UnitX, Vector3.UnitY);
        Assert.Equal((Vector3.UnitX, Vector3.UnitY), (right, up));
        // looking straight up: forward = +y, right = +x, up = -z (the world's up lies along the view axis)
        (right, up) = SpriteRoll.Axes(Vector3.UnitX, -Vector3.UnitZ);
        Assert.Equal((Vector3.UnitX, -Vector3.UnitZ), (right, up));
    }
}

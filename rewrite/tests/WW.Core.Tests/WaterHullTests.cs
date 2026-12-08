using WW.Core.Collision;

namespace WW.Core.Tests;

public sealed class WaterHullTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WaterStopsAnEnteringSegmentAndRejectsAnUnderwaterStart(int hullNumber)
    {
        const short water = -3;
        var hull = new CollisionHull([new(new(0, 1, 0), 0)], [new(0, CollisionHull.Empty, water)], [[0, 0]],
            [new(0, -2, -1)], [water, CollisionHull.Empty]); // draw child -2 is open leaf 1, child -1 is water leaf 0
        var model = new PlacedModel(new(-8, -8, -8), new(8, 8, 8), default, false, default, Mat3.Identity, false);
        var mover = new BspMover(hull, [model], new(default, default, default, default));
        var above = new Vec3(1, 4, 2);
        var below = above with { Y = -4 };
        var into = mover.Move(above, below, hullNumber, stop: HullStop.NotOpen);
        Assert.Equal(MoveFlags.Hit | MoveFlags.Floor, into.Flags);
        Assert.Equal(above with { Y = 0.03125f }, into.End);
        var outOf = mover.Move(below, above, hullNumber, stop: HullStop.NotOpen);
        Assert.Equal(MoveFlags.StartedInSolid, outOf.Flags);
        Assert.Equal(below, outOf.End);
    }
}

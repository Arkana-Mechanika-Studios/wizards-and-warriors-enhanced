using WW.Core.Physics;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// A tree's light each frame as RenderTile_ sets it: minus the mean of its tile's four corner lights, each plus the
/// light adjustment, the sum cut and shifted right by two, at least 1 and at most 31; a tree filed on no tile keeps its own (0 here).
/// </summary>
// new: tests of TreeLight; replaces nothing in the original
public sealed class TreeLightTests
{
    // a map of 2 x 1 tiles: tile (0, 0) with the corner lights given, tile (1, 0) dark
    private static TerrainTiles Tiles(byte a, byte b, byte c, byte d) => new(2, 1, new byte[2], new short[2], new float[20])
    {
        CornerLights = [a, b, c, d, 0, 0, 0, 0],
    };

    [Fact]
    public void ATreeTakesMinusItsTilesMeanLight()
    {
        Assert.Equal(-12, TreeLight.Of(Tiles(10, 12, 14, 12), 0, 0, 0));
        Assert.Equal(-12, TreeLight.Of(Tiles(10, 12, 14, 13), 0, 0, 0));       // 49 >> 2: the mean is cut
        Assert.Equal(-14, TreeLight.Of(Tiles(10, 12, 14, 12), 0, 0, 2));       // the adjustment is added to each corner
    }

    [Fact]
    public void TheTreesLightIsAtLeastOneAndAtMostThirtyOne()
    {
        Assert.Equal(-1, TreeLight.Of(Tiles(0, 0, 0, 0), 0, 0, 0));
        Assert.Equal(-1, TreeLight.Of(Tiles(9, 9, 9, 9), 1, 0, 0));            // the dark tile beside
        Assert.Equal(-31, TreeLight.Of(Tiles(40, 40, 40, 40), 0, 0, 0));
        Assert.Equal(-1, TreeLight.Of(Tiles(2, 2, 2, 2), 0, 0, -5));           // a negative sum: still 1
    }

    [Fact]
    public void ATreeOnNoTileKeepsItsOwnLight()
    {
        Assert.Equal(0, TreeLight.Of(Tiles(10, 10, 10, 10), -1, -1, 0));
        Assert.Equal(0, TreeLight.Of(Tiles(10, 10, 10, 10), 2, 0, 0));
        Assert.Equal(0, TreeLight.Of(new TerrainTiles(2, 1, new byte[2], new short[2], new float[20]), 0, 0, 0));
    }
}

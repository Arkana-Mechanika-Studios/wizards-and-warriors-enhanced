using WW.Core.Automap;

namespace WW.Core.Tests;

/// <summary>
/// The level map's rules without the game: the ray table (its size and that no comparison it makes is near a tie, so the original's extended precision
/// cannot decide one differently), the place of the viewer in a part, the explored mask growing along the rays of the quarter the viewer faces and stopping
/// at walls, and the overlap boxes of level 0.
/// </summary>
// new: unit tests for FogRays (orig: jhpMap_CalcRayTable_) and LevelAutomap (orig: jhpMap_UpdateMapPos_, jhp_UpdateFogMask_)
public sealed class LevelAutomapTests
{
    [Fact]
    public void TheTableHasFiftyOneRaysOfTheRadiusAndNoNearTie()
    {
        var rays = FogRays.Game;
        Assert.Equal(51, rays.Count);
        // the first ray goes straight along: 31 steps of 1
        Assert.Equal(Enumerable.Repeat((byte)1, 31), rays[0]);
        var step = 1.5707963267949 / rays.Count;
        var nearest = double.MaxValue;
        for (var i = 0; i < rays.Count; i++)
        {
            var (across, along) = FogRays.Crossings(i * step, FogRays.Radius);
            nearest = Math.Min(nearest, across.Concat(along).Select(d => Math.Abs(d - FogRays.Radius)).DefaultIfEmpty(1).Min());
            foreach (var a in across)
            {
                nearest = Math.Min(nearest, along.Select(b => Math.Abs(a - b)).DefaultIfEmpty(1).Min());
            }
            // every ray reaches the radius's length in steps: one per crossing, a diagonal step counting once
            Assert.True(rays[i].Count is >= 31 and <= 45, $"ray {i}: {rays[i].Count} steps");
        }
        // the nearest: rays 17 and 34 (30 and 60 degrees, the angle step's constant a little over pi / 2) cross their 16th line at 32 - 7.07e-14 and
        // 32 + 1.04e-13 in 50-digit arithmetic, about ten units of the last place: the doubles here and the original's extended precision decide alike
        Assert.True(nearest > 3e-14, $"a crossing lies within {nearest} of a tie");
    }

    [Fact]
    public void TheViewerUncoversItsQuarterUpToTheRadius()
    {
        var map = OpenMap(level: 5);
        // the viewer in the middle of block (1, 1), facing heading 128 (the first ray: straight up the picture)
        map.Update(128, WorldOf(map, 192, 192));
        Assert.Equal((0, 192, 192, 0), (map.Current, map.ViewX, map.ViewY, map.Heading));
        var part = map.Parts[0];
        Assert.True(part.Explores(192, 192));
        Assert.True(part.Explores(192, 192 - 31));
        Assert.False(part.Explores(192, 192 - 32));
        // the quarter up and to the right only
        Assert.True(part.Explores(192 + 20, 192 - 20));
        Assert.False(part.Explores(192 - 5, 192 - 20));
        Assert.False(part.Explores(192, 192 + 5));
    }

    [Fact]
    public void AWallStopsARay()
    {
        var map = OpenMap(level: 5);
        // a wall row across the picture at y = 180
        foreach (var block in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            for (var x = 0; x < AutomapPart.BlockSide / 8; x++)
            {
                if (block / 3 == 1)
                {
                    map.Parts[0].Ground[block][(180 - 128) * 16 + x] = 0;
                }
            }
        }
        map.Update(128, WorldOf(map, 192, 192));
        Assert.True(map.Parts[0].Explores(192, 181));
        Assert.False(map.Parts[0].Explores(192, 180));
        Assert.False(map.Parts[0].Explores(192, 170));
    }

    [Fact]
    public void LevelZerosOverlapBoxesChooseTheirPart()
    {
        // two parts covering the same world; the first overlap box of level 0 names part 1
        var parts = new[] { Part(new Vec3(200000, -20000, 200000), new Vec3(300000, 0, 300000)), Part(new Vec3(200000, -20000, 200000), new Vec3(300000, 0, 300000)) };
        var map = new LevelAutomap(0, parts, FogRays.Game);
        map.Update(0, new Vec3(250000, -5000, 250000));
        Assert.Equal(1, map.Current);
        // outside the boxes neither part is chosen: each is named by a box of level 0
        map.Update(0, new Vec3(210000, -5000, 210000));
        Assert.Equal(-1, map.Current);
    }

    // a map of one part of 3 x 3 blocks, all open ground, over the world box (0..98304, -1000..1000, 0..98304): 256 world units a pixel
    private static LevelAutomap OpenMap(int level) => new(level, [Part(new Vec3(0, -1000, 0), new Vec3(98304, 1000, 98304))], FogRays.Game);

    private static AutomapPart Part(Vec3 min, Vec3 max) =>
        new(min, max, -1, 3, 3, [.. Enumerable.Range(0, 9).Select(_ => Enumerable.Repeat((byte)0xFF, AutomapPart.MaskBytes).ToArray())]);

    // the world place of a pixel's centre: x from the west side, the picture's rows from the north (high z) side
    private static Vec3 WorldOf(LevelAutomap map, int x, int y)
    {
        var p = map.Parts[0];
        var scale = (p.Max.X - p.Min.X) / p.Width;
        return new Vec3(p.Min.X + x * scale + 10, 0, p.Max.Z - y * scale - 10);
    }
}

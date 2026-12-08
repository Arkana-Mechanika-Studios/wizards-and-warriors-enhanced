using WW.Content.Terrain;
using WW.Core;
using WW.Core.Atmosphere;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The sky's place and reach as the original sets them: the horizon's ground 16,384 units ahead (D6GetHorizon_) and the far
/// plane and fade of a view distance (SetSkyFade_) in a sky made for a clock (a recorded scene's, or <c>--clock</c>).
/// </summary>
// new: tests of HorizonGround and SkyScene.AtClock; replaces nothing in the original
public sealed class SkyHorizonTests
{
    /// <summary>
    /// The point lies 16,384 ahead along the heading (the game's sine and cosine), at the ground's height there; off the map the height is read at the map's edge
    /// while the point keeps its place.
    /// </summary>
    [Fact]
    public void TheHorizonIsTheGroundSixteenThousandAhead()
    {
        var game = WalkGameTests.GameFolder();
        if (string.IsNullOrWhiteSpace(game) || !File.Exists(Path.Combine(game, "SPOKE00.TMR")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheHorizonIsTheGroundSixteenThousandAhead needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheHorizonIsTheGroundSixteenThousandAhead needs WW_GAME_DIR");
            return;
        }
        var files = new FolderGameFiles(game);
        var ground = HorizonGround.Load(files, 0) ?? throw new InvalidOperationException("no spoke 0");
        var tiles = TerrainCollisionBuilder.Tiles(TerrainMapReader.Parse(files.Read("SPOKE00.TMR")));

        // the play test's place (x 226,250, z 84,635), heading 0: straight along +z
        var ahead = ground.Point(new SceneVec3(226250f, 2772f, 84635f), 0);
        Assert.Equal((226250f, 84635f + HorizonGround.Ahead), (ahead.X, ahead.Z));
        var at = new Vec3(ahead.X, 0f, ahead.Z);
        Assert.True(tiles.AdjustBase(ref at, force: true));
        Assert.Equal(at.Y, ahead.Y);

        // facing -x from near the west edge: the point is off the map, its height the edge's
        var west = ground.Point(new SceneVec3(1000f, 2000f, 84635f), 768);
        Assert.Equal(1000f + (TrigTables.Game.Sine(768) * HorizonGround.Ahead), west.X, 1);
        var edge = new Vec3(0f, 0f, west.Z);
        Assert.True(tiles.AdjustBase(ref edge, force: true));
        Assert.Equal(edge.Y, west.Y);
    }

    /// <summary>
    /// Sky 2 (play test 9): the steady horizon is the mean of the ground's heights all round the eye, so it is the same whichever way the view looks, while
    /// the original's (straight ahead) jumps with the heading at the play test's spot by the Gates of Valeia; it keeps the point straight ahead's x and z.
    /// </summary>
    [Fact]
    public void TheSteadyHorizonDoesNotMoveWhileTheViewTurns()
    {
        var game = WalkGameTests.GameFolder();
        if (string.IsNullOrWhiteSpace(game) || !File.Exists(Path.Combine(game, "SPOKE00.TMR")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheSteadyHorizonDoesNotMoveWhileTheViewTurns needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheSteadyHorizonDoesNotMoveWhileTheViewTurns needs WW_GAME_DIR");
            return;
        }
        var ground = HorizonGround.Load(new FolderGameFiles(game), 0) ?? throw new InvalidOperationException("no spoke 0");
        var eye = new SceneVec3(218329f, 2698f, 82967f);
        var heights = Enumerable.Range(0, HorizonGround.Around).Select(i => ground.Point(eye, i * 16).Y).ToArray();
        Assert.True(heights.Max() - heights.Min() > 100f, "the ground ahead rises and falls as the view turns");
        for (var heading = 0; heading < 1024; heading += 7)
        {
            var steady = ground.Steady(eye, heading);
            var ahead = ground.Point(eye, heading);
            Assert.Equal((ahead.X, ahead.Z), (steady.X, steady.Z));
            Assert.Equal(heights.Average(), steady.Y, 1);
        }
    }

    /// <summary>
    /// Sliver 1: the outdoor spots where Readme 2 saw thin dark slivers standing in the air (x 225,000 and 290,000 at z 130,000, and
    /// its chosen picture's 270,000) lie on tiles whose four halves are flagged: inside a forest's walls, where the walls and the canopy are drawn from outside
    /// only (RenderTile_), so the view sees through them and the canopies near the eye's height show edge on. The Gates of Valeia's eye is on open ground.
    /// </summary>
    [Fact]
    public void TheSpotsOfTheSliversAreInsideAForestsWalls()
    {
        var game = WalkGameTests.GameFolder();
        if (string.IsNullOrWhiteSpace(game) || !File.Exists(Path.Combine(game, "SPOKE00.TMR")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheSpotsOfTheSliversAreInsideAForestsWalls needs WW_GAME_DIR");
            Console.WriteLine("NOT RUN: TheSpotsOfTheSliversAreInsideAForestsWalls needs WW_GAME_DIR");
            return;
        }
        var files = new FolderGameFiles(game);
        var ground = HorizonGround.Load(files, 0) ?? throw new InvalidOperationException("no spoke 0");
        var tiles = TerrainCollisionBuilder.Tiles(TerrainMapReader.Parse(files.Read("SPOKE00.TMR")));
        foreach (var x in new[] { 225000f, 270000f, 290000f })
        {
            Assert.Equal(0x0F, ground.WallsAt(x, 130000f) & 0x0F);
            Assert.Equal(tiles.WallFlags[((130000 >> 10) * tiles.Width) + ((int)x >> 10)], ground.WallsAt(x, 130000f));
        }
        Assert.Equal(0, ground.WallsAt(218329f, 82967f) & 0x0F);
        Assert.Equal(0, ground.WallsAt(-5f, 82967f));         // off the map
    }

    /// <summary>
    /// A sky made for a clock reaches as far as its view distance: the far plane at the tiles times 1,024 and the fade within it; a scene that has a far plane of its
    /// own (the walk's) keeps its own view distance.
    /// </summary>
    [Fact]
    public void ASkyAtAClockReachesItsViewDistance()
    {
        var twelve = SkyScene.AtClock(default, 1200, 12);
        Assert.Equal(12 * 1024f, twelve.YonDistance);
        Assert.True(twelve.LightFadeOff <= twelve.YonDistance && twelve.LightFullOff < twelve.LightFadeOff);
        Assert.Equal(128, twelve.FogPercent);                                   // by day
        var walk = SkyScene.AtClock(default(SceneAtmosphere) with { YonDistance = 8 * 1024f }, 1200, 12);
        Assert.Equal(8 * 1024f, walk.YonDistance);
        Assert.Equal(Sky.DefaultViewDistance * 1024f, SkyScene.AtClock(default, 1200).YonDistance);
    }
}

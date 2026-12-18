using System.Numerics;
using WW.Host.Sdl.Gpu;
using WW.HostApi;

namespace WW.Host.Tests;

/// <summary>The sky's sun and moon (SetSunPosition_, SetMoonPosition_, SunMoonDraw_): their turns by the time of day and their places for the sky shader.</summary>
// new: tests of SkyPass; replaces nothing in the original
public sealed class SkyPassTests
{
    /// <summary>The sun is overhead at noon and at 6:00 a quarter of its turn short of it (angle 96 of 1024); the moon is overhead at midnight.</summary>
    [Fact]
    public void TheSunAndMoonTurnWithTheClock()
    {
        AssertNear(new Vector3(0, 1, 0), SkyDirections.Sun(1200));
        AssertNear(Turn(96), SkyDirections.Sun(600));            // (160 * -360 / 360 + 1280) % 1024
        AssertNear(new Vector3(0, 1, 0), SkyDirections.Moon(0));
        AssertNear(Turn(1280 % 1024 + (160 * 60 / 240)), SkyDirections.Moon(100));
        AssertNear(Turn(840), SkyDirections.Moon(1300));                       // after noon: 160 * (780 - 1440) / 240 + 1280
    }

    /// <summary>A body straight ahead is in the view's middle, its half size its rows over the rows a tangent; behind the camera it is not drawn.</summary>
    [Fact]
    public void ABodyAheadIsInTheMiddle()
    {
        var view = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        var place = SkyPass.Place(new Vector3(0, 0, 1), view, 0.75f, 60);
        Assert.Equal(new Vector4(0, 0, 30f / (187f / 0.75f), 1), place);
        Assert.Equal(0, SkyPass.Place(new Vector3(0, 0, -1), view, 0.75f, 60).W);
        // level: the horizon in the middle; the star clip 78 rows above the tree drop's top, which is its rows less 24 above the horizon
        Assert.Equal(new Vector4(0, 187f / 0.75f, 142 - 24 + 78, 0), SkyPass.Rows(view, 0.75f, 142));
    }

    /// <summary>
    /// The horizon is the ground 16,384 ahead as the view sees it (D6GetHorizon_): ground at the eye's height is the level horizon; ground 1,638.4 below it puts
    /// the horizon a tenth of a tangent down (the band and the trees hang lower).
    /// </summary>
    [Fact]
    public void TheHorizonFollowsTheGroundAhead()
    {
        var view = new ViewPoint(new Vector3(0, 2000, 0), new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        Assert.Equal(0f, SkyPass.Rows(view, 0.75f, 142, new SceneVec3(0, 2000, 16384)).X, 5);
        Assert.Equal(-0.1f, SkyPass.Rows(view, 0.75f, 142, new SceneVec3(0, 2000 - 1638.4f, 16384)).X, 5);
        Assert.Equal(0f, SkyPass.Rows(view, 0.75f, 142, new SceneVec3(0, 0, -16384)).X, 5);         // behind the eye: the level horizon
    }

    /// <summary>
    /// Sky 2 (play test 9): at every heading the view's middle shows the original's middle column of the band (its first column the heading cut, 220 more in
    /// the middle of its 440) and of the horizon trees (the heading times 2, 220 more, modulo the strip's width), at any aspect: the columns are the rays'
    /// compass directions, not places across the view.
    /// </summary>
    [Fact]
    public void TheViewsMiddleShowsTheOriginalsMiddleColumnAtEveryHeading()
    {
        var level = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        for (var heading = 0; heading < 1024; heading++)
        {
            var forward = level.Turned(heading).Forward;
            Assert.Equal((heading + 220) & 1023, SkyPass.BandColumn(forward));
            Assert.Equal(((heading * 2) + 220) % 512, (int)MathF.Floor(220.5f + (SkyPass.Compass(forward) * SkyPass.TreesPerStep(512)) - 0.5f + 1e-3f) % 512);
        }
        Assert.Equal(2f, SkyPass.TreesPerStep(512));
        Assert.Equal(700f * 3 / 1024, SkyPass.TreesPerStep(700), 5);     // a whole number of pictures a turn: no seam
    }

    /// <summary>
    /// Sky 2 (play test 9, "the hills move with the camera"): a hill keeps its compass direction. Wherever the view turns or tips, the band's column at the
    /// pixel where a far direction of the world is drawn is that direction's column; turning by 16 steps moves the band's middle by 16 columns, the world's
    /// pace (the original moved it 16 columns a 440-column view of a quarter turn: about half the world's, so its hills slid along with the view).
    /// </summary>
    [Fact]
    public void AHillKeepsItsCompassDirectionWhileTheViewTurnsAndTips()
    {
        var level = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        var hill = Vector3.Normalize(new Vector3(0.6f, 0.05f, 0.8f));
        var column = SkyPass.BandColumn(hill);
        for (var heading = -100; heading <= 100; heading += 4)
        {
            foreach (var tilt in new[] { -60f, 0f, 50f })
            {
                var view = level.Turned(heading).Tilted(tilt);
                var facing = Vector3.Dot(hill, view.Forward);
                if (facing <= 0)
                {
                    continue;
                }
                // the sky shader's ray through the pixel where the hill's direction is drawn (its tangents right and up)
                var ray = view.Forward + (Vector3.Dot(hill, view.Right) / facing * view.Right) + (Vector3.Dot(hill, view.Up) / facing * view.Up);
                Assert.Equal(column, SkyPass.BandColumn(ray));
            }
        }
        Assert.Equal(16, SkyPass.BandColumn(level.Turned(16).Forward) - SkyPass.BandColumn(level.Forward));
    }

    /// <summary>
    /// Sliver 1: the band and the horizon trees run on across their wrap (the band's column 1,023 to 0 north, the trees' last
    /// column to their first) at every heading: rays a sixteenth of a heading unit apart all round show the same or the next column, never a jump, and a
    /// whole turn comes back to the column it started from.
    /// </summary>
    [Fact]
    public void TheBandAndTheTreesRunOnAcrossTheirWrap()
    {
        const int steps = 1024 * 16;
        var (band, trees) = (Columns(0f), TreeColumn(0f));
        for (var n = 1; n <= steps; n++)
        {
            var (nextBand, nextTrees) = (Columns(n * 1024f / steps), TreeColumn(n * 1024f / steps));
            Assert.True(((nextBand - band) & 1023) <= 1, $"the band jumps from column {band} to {nextBand} at {n * 1024f / steps}");
            Assert.True(((nextTrees - trees + 512) % 512) <= 1, $"the trees jump from column {trees} to {nextTrees} at {n * 1024f / steps}");
            (band, trees) = (nextBand, nextTrees);
        }
        Assert.Equal(Columns(0f), band);
        Assert.Equal(TreeColumn(0f), trees);

        // the band's column of the ray at a compass direction, and the trees' (the shader's: the strip 512 wide, the original's middle column in the middle)
        static int Columns(float compass) => SkyPass.BandColumn(Ray(compass));
        static int TreeColumn(float compass) => (int)MathF.Floor(220.5f + (SkyPass.Compass(Ray(compass)) * SkyPass.TreesPerStep(512)) - 0.5f) % 512;
        static Vector3 Ray(float compass) => new(MathF.Sin(compass * MathF.Tau / 1024), 0.05f, MathF.Cos(compass * MathF.Tau / 1024));
    }

    /// <summary>
    /// Turn 2 (play test 7, the sun moving while only turning, the view tipped up 35 degrees by the mouse): through a whole turn of a tipped view the sun
    /// stands the same tangent over the band's horizon (its height's tangent), wherever across the view it is; straight ahead on a level view it is where
    /// the original projects it.
    /// </summary>
    [Fact]
    public void TheSunKeepsItsHeightOverTheBandThroughATurn()
    {
        var (sin, cos) = MathF.SinCos(35f * MathF.PI / 180f);
        var tipped = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, cos, sin, 0, -sin, cos), 2f);
        var sun = Vector3.Normalize(new Vector3(0, 0.58f, 0.81f));
        var height = sun.Y / sun.Z;
        for (var heading = -150; heading <= 150; heading += 5)
        {
            var view = tipped.Turned(heading);
            var horizon = SkyPass.Rows(view, 0.75f, 142).X;
            var place = SkyPass.Place(sun, view, 0.75f, 60, horizon);
            Assert.Equal(1, place.W);
            Assert.Equal(height, place.Y - horizon, 4);
        }
        var level = new ViewPoint(Vector3.Zero, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), 2f);
        Assert.Equal(new Vector2(0, height), new Vector2(SkyPass.Place(sun, level, 0.75f, 60).X, SkyPass.Place(sun, level, 0.75f, 60).Y));
    }

    private static Vector3 Turn(int angle) => new(MathF.Cos(angle * MathF.Tau / 1024), MathF.Sin(angle * MathF.Tau / 1024), 0);

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{expected} != {actual}");
}


namespace WW.Host.Common.Tests;

/// <summary>
/// The window's frame clock: no time is lost between frames, a display's refresh gives every frame the same time, a long
/// frame gives the longest only, and a restart forgets the pause.
/// </summary>
// new: no original counterpart; the clock follows GetFrameRate_ms_'s reading of whole milliseconds (frate.c)
public sealed class FrameClockTests
{
    private const double Refresh144 = 1000.0 / 144;

    [Fact]
    public void FramesOfAFractionalLengthLoseNoTime()
    {
        var now = 0.0;
        var clock = new FrameClock(wallMs: () => now);
        long given = 0;
        for (var frame = 0; frame < 1000; frame++)
        {
            now += Refresh144;
            given += clock.Next();
        }
        Assert.Equal((long)Math.Floor(now), given);                 // a stopwatch truncated each frame gave 6,000 of 6,944
    }

    [Fact]
    public void FramesPacedByTheDisplayAreGivenTheSameTime()
    {
        var now = 0.0;
        var clock = new FrameClock(Refresh144, wallMs: () => now);
        var random = new Random(7);
        var given = new List<uint>();
        for (var frame = 0; frame < 1000; frame++)
        {
            // the loop's reading moves by up to a millisecond around the refresh (when the GPU's wait returns)
            now = ((frame + 1) * Refresh144) + (random.NextDouble() - 0.5);
            given.Add(clock.Next());
        }
        Assert.All(given, ms => Assert.InRange(ms, 6u, 7u));
        Assert.InRange(given.Count(ms => ms == 6), 50, 70);            // 1000 x 6.944 ms: one frame in 18 is given 6
        Assert.InRange(given.Sum(ms => (long)ms), 6942, 6945);
    }

    [Fact]
    public void ALongFrameGivesTheLongestOnlyAndARestartForgetsThePause()
    {
        var now = 0.0;
        var clock = new FrameClock(wallMs: () => now);
        now = 1000;
        Assert.Equal(100u, clock.Next());
        now = 1007.5;
        Assert.Equal(7u, clock.Next());
        now = 5000;
        clock.Restart();
        now = 5007;
        Assert.Equal(7u, clock.Next());
        now = 5007.2;
        Assert.Equal(1u, clock.Next());                                // the shortest: a frame passes some time
    }
}

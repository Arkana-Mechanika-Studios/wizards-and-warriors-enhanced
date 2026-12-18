using WW.Core.PartyMovement;
using WW.Core.Screens;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The direct look every game plays with (<see cref="MouseOptions.Direct"/>, issue #4's "sluggish mouse"): a hand's motion turns the view as far at 30, 60, 144
/// and 240 frames a second; a slow hand (a pixel a frame) turns; the first frame of a motion turns its full share and the frame after it stops turns nothing;
/// over a half-second turn at the original's 30 frames a second it turns about as far as the original's filter. The original's filter (scripted runs, the
/// replays of the original's input) is kept as it was: a pixel a frame never turns it.
/// </summary>
// new: ours; the original's filter is ProcessMouseIO_ (mouse.c), MouseLook.Look
public sealed class DirectMouseLookTests
{
    private static readonly MouseOptions Direct = MouseOptions.Gog with { Direct = true };
    private static readonly int[] Rates = [30, 60, 144, 240];

    [Theory]
    [InlineData(100, 0.5)]
    [InlineData(400, 0.25)]
    [InlineData(1500, 0.4)]
    [InlineData(37, 1.3)]
    public void AHandsMotionTurnsAsFarAtEveryFrameRate(int pixelsPerSecond, double seconds)
    {
        var turns = Rates.Select(hz => Turns(Direct, Hand(pixelsPerSecond, seconds, hz)).Sum()).ToList();
        var pixels = (int)(pixelsPerSecond * seconds);
        foreach (var turned in turns)
        {
            Assert.Equal(pixels * 0.8 * 1.15, turned, 3);
        }
    }

    [Fact]
    public void ASlowHandTurnsEveryPixelAtOnceAndStopsWhenItStops()
    {
        // a pixel a frame for a quarter second at 240 frames a second, then none
        var motion = Enumerable.Repeat(1, 60).Concat(Enumerable.Repeat(0, 20)).ToArray();
        var direct = Turns(Direct, motion);
        Assert.All(direct.Take(60), t => Assert.Equal(0.92, t, 4));       // from the first frame, every frame alike: no dead zone, no ramp
        Assert.All(direct.Skip(60), t => Assert.Equal(0.0, t));             // nothing after the hand stops: no run-on
        // the original's filter drops it all (a turn under 0.7 after the average): kept for the scripted runs and the replays
        Assert.All(Turns(MouseOptions.Gog, motion), t => Assert.Equal(0.0, t));
    }

    [Fact]
    public void AHalfSecondTurnAtTheOriginalsFrameRateTurnsAboutAsFarAsTheOriginalsFilter()
    {
        foreach (var speed in new[] { 300, 1000, 3000 })
        {
            var hand = Hand(speed, 0.5, 30);
            var original = Turns(MouseOptions.Gog, hand).Sum();
            var direct = Turns(Direct, hand).Sum();
            Assert.True(Math.Abs(direct / original - 1) < 0.05, $"{speed} pixels a second: direct {direct:F1}, the original's filter {original:F1}");
        }
    }

    [Fact]
    public void TheDirectLookKeepsTheSensitivityAndTheInversion()
    {
        var motion = new[] { 10, 10 };
        Assert.Equal(2 * Turns(Direct, motion).Sum(), Turns(Direct with { Sensitivity = 2f }, motion).Sum(), 4);
        var look = new MouseLook(Direct with { InvertUpDown = true }, WorldViewArea.Initial);
        var v = new SteeringVectors();
        look.Read(0, new ScreenPointer(300, 200, ScreenButtons.LeftHeld), () => (0, 10), 4, v, (_, _) => 0, default);
        Assert.Equal(-10 * 0.8 * 1.15, v.Turn.X, 4);
    }

    // where a hand moving at a steady speed for a time, then still for a quarter second, is at each frame of a frame rate, in whole pixels (the host keeps
    // the fractions for the next frame): each frame's motion
    private static int[] Hand(int pixelsPerSecond, double seconds, int hz)
    {
        var frames = (int)Math.Ceiling((seconds + 0.25) * hz);
        var moves = new int[frames];
        var before = 0;
        for (var i = 0; i < frames; i++)
        {
            var at = (int)Math.Floor(pixelsPerSecond * Math.Min((i + 1) / (double)hz, seconds) + 1e-9);
            (moves[i], before) = (at - before, at);
        }
        return moves;
    }

    // each frame's sideways turn of a look with the left button held in the view
    private static List<double> Turns(MouseOptions options, IEnumerable<int> motion)
    {
        var look = new MouseLook(options, WorldViewArea.Initial);
        var turns = new List<double>();
        foreach (var x in motion)
        {
            var v = new SteeringVectors();
            look.Read(0, new ScreenPointer(300, 200, ScreenButtons.LeftHeld), () => (x, 0), 4, v, (_, _) => 0, default);
            turns.Add(v.Turn.Y);
        }
        return turns;
    }
}

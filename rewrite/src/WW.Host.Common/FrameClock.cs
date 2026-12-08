using System.Diagnostics;

namespace WW.Host.Common;

/// <summary>
/// The milliseconds each frame (or a screen's turn) of a window gives the game, read as the original reads its frame time: whole milliseconds of one running clock,
/// this frame's reading less the last one's, so that no fraction of a millisecond is lost between frames and game time keeps the wall's pace (a stopwatch read in
/// whole milliseconds and restarted each frame lost the fraction of every frame: at 144 frames a second the game ran at 88 % of real time). A frame is given
/// <see cref="Shortest"/> to <see cref="Longest"/> milliseconds; beyond the longest (a pause, a level's load) the time is dropped.
/// With a display that paces the frames (<see cref="FrameClock(double, uint, uint, Func{double})"/>'s refresh), a frame that took close to a whole number of refreshes is counted
/// as exactly that, so that every shown picture moves the game on by the same time and motion is even on the display; the counted time follows the wall's within
/// two refreshes (it is set back to the wall's beyond that).
/// </summary>
// orig: GetFrameRate_ms_ (frate.c): g_frameMS = timeGetTime - frametime0, frametime0 = the reading
// the counting by refreshes is ours (the original presents without waiting for the display)
internal sealed class FrameClock
{
    // a frame within this of a whole number of refreshes was paced by the display
    private const double PacedWithinMs = 1.5;

    private readonly Func<double> _wall;      // the wall's milliseconds
    private readonly double _refreshMs;
    private double _lastWall;       // the wall's milliseconds at the last reading
    private double _counted;        // the milliseconds counted to the frames so far, fractions kept
    private long _given;            // the whole milliseconds given to the frames so far

    /// <summary>
    /// A clock of frames; <paramref name="refreshMs"/> is the display's refresh period when it paces the frames (vsync), else 0; <paramref name="wallMs"/> reads the
    /// wall's milliseconds (a stopwatch started now when left out: the tests give their own).
    /// </summary>
    public FrameClock(double refreshMs = 0, uint shortest = 1, uint longest = 100, Func<double>? wallMs = null)
    {
        var stopwatch = wallMs is null ? Stopwatch.StartNew() : null;
        _wall = wallMs ?? (() => stopwatch!.Elapsed.TotalMilliseconds);
        _lastWall = _wall();
        _counted = _lastWall;
        _given = (long)Math.Floor(_counted);
        _refreshMs = refreshMs;
        Shortest = shortest;
        Longest = longest;
    }

    /// <summary>The fewest milliseconds a frame is given.</summary>
    public uint Shortest { get; }

    /// <summary>The most milliseconds a frame is given.</summary>
    public uint Longest { get; }

    /// <summary>The refresh period of a display that refreshes at <paramref name="hertz"/> when <paramref name="paced"/> (vsync), else 0 (no counting by refreshes).</summary>
    public static double RefreshMs(float hertz, bool paced) => paced && hertz >= 20 ? 1000.0 / hertz : 0;

    /// <summary>The milliseconds of the frame that ends now: the time since the last reading (see the class).</summary>
    public uint Next()
    {
        var wall = _wall();
        var took = wall - _lastWall;
        _lastWall = wall;
        var refreshes = _refreshMs > 0 ? Math.Round(took / _refreshMs) : 0;
        _counted += refreshes >= 1 && Math.Abs(took - (refreshes * _refreshMs)) < PacedWithinMs ? refreshes * _refreshMs : took;
        if (Math.Abs(_counted - wall) > 2 * _refreshMs)
        {
            _counted = wall;
        }
        var ms = (long)Math.Floor(_counted) - _given;
        if (ms > Longest)
        {
            _given = (long)Math.Floor(_counted);
            return Longest;
        }
        ms = Math.Max(ms, Shortest);
        _given += ms;
        return (uint)ms;
    }

    /// <summary>The clock goes on from now (after a pause: a menu over the walk): the next frame is given its own time only.</summary>
    public void Restart()
    {
        _lastWall = _wall();
        _counted = _lastWall;
        _given = (long)Math.Floor(_counted);
    }
}

namespace WW.Core.Screens;

/// <summary>
/// The fixed pace of what the original's screens do once a redraw of their loop (the town's panorama turning a frame, the creation screen's gesture draw): one
/// step each <see cref="RedrawMs"/> of the turns' time, whatever the display's refresh. The turns' time is passed in (<see cref="Pass"/>), the steps due are
/// taken out (<see cref="Take"/>); a fresh or restarted pace is due at once, as the original's first redraw steps at once.
/// </summary>
// new: the original paces none of these: its menus' loops run unpaced (the GOG EXE adds only a 2 ms Sleep a blit), so they step at the
// machine's rate; ours ran at the display's (vsync) and turned the town 2.4 times as fast at 144 Hz as at 60 Hz (original-register.md 8.20)
public sealed class RedrawPace
{
    /// <summary>
    /// The milliseconds of one step: the game's design frame (CheckW95Msg_'s time_throttle = g_frameMS / 45.0, d6win95.c) and the time of every turn of the
    /// oracle's recordings of the town and creation (45 ms; a visit's first turn longer), so that each recorded turn still steps once.
    /// </summary>
    // new: a chosen rate (a deviation from the unpaced original, original-register.md 8.20); the panorama movies' own header says 15 frames a second
    // (townavi/townhubN.avi: 66,667 us a frame), which the original never reads
    public const int RedrawMs = 45;

    private int _dueMs = RedrawMs;                     // the time passed and not yet stepped

    /// <summary>Due at once again (a step at the next <see cref="Take"/>), the time passed before forgotten.</summary>
    public void Restart() => _dueMs = RedrawMs;

    /// <summary>A turn's milliseconds pass.</summary>
    public void Pass(int elapsedMs) => _dueMs += Math.Max(0, elapsedMs);

    /// <summary>The steps due, at most <paramref name="most"/>; the time left over is kept, less than one step's.</summary>
    public int Take(int most = int.MaxValue)
    {
        var steps = Math.Min(most, _dueMs / RedrawMs);
        _dueMs = Math.Min(_dueMs - (steps * RedrawMs), RedrawMs - 1);
        return steps;
    }
}

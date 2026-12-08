namespace WW.Core.PartyMovement;

/// <summary>
/// The movement actions held this frame, as the bound keys leave them: the top seam of the party's steering. In the original the console commands bound to the
/// keys (<c>+forward</c> and the like) set these flags; a host hands them over each frame.
/// </summary>
// orig: _player_forward (body.c); the twelve flag bytes _player_forward .. _player_run, as the original behaves; tests: WorldMoveOracleTests
public readonly record struct MovementKeys(
    bool Forward, bool Back, bool MoveRight, bool MoveLeft, bool Up, bool Down, bool Jump, bool LookUp, bool LookDown, bool LookRight, bool LookLeft, bool Run)
{
    /// <summary>Whether any of the four walking keys is held: the view bobs only then.</summary>
    public bool Walks => Forward || Back || MoveRight || MoveLeft;
}

/// <summary>The time of one frame as the movement code reads it.</summary>
/// <param name="Milliseconds"><c>g_frameMS</c>: the frame's length in milliseconds.</param>
/// <param name="Throttle"><c>time_throttle</c>: the frame's length in 45 ms units.</param>
/// <param name="Seconds"><c>g_sysframetime</c>: the frame's length in seconds.</param>
// orig: _g_sysframetime (frate.c); with g_frameMS and time_throttle, set once per frame by the frame-rate code; tests: WorldMoveOracleTests
public readonly record struct FrameClock(int Milliseconds, float Throttle, float Seconds);

/// <summary>What the frame's input asks of the steered member: the turn (pitch, heading, roll) and the step (right, up, forward, in its own frame).</summary>
// orig: _gMoveRVec (d6glob.c), _gMoveTVec (d6glob.c), _g_CC_MouseAdj (d6glob.c); tests: WorldMoveOracleTests
public sealed class SteeringVectors
{
    /// <summary><c>gMoveRVec</c>: the turn this frame.</summary>
    public Vec3 Turn;
    /// <summary><c>gMoveTVec</c>: the step this frame; the move rotates it into the world in place.</summary>
    public Vec3 Step;
    /// <summary><c>g_CC_MouseAdj</c>: the turn as the camera control reads it.</summary>
    public Vec3 MouseAdjust;
    /// <summary>The view's roll (<c>gCamera</c> angle[2]): the lean into a sideways step.</summary>
    public float ViewRoll;
}

using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common;

/// <summary>The playing window's camera commands.</summary>
// new: no original counterpart
internal enum CameraMode
{
    /// <summary>The party's own view: the scene's camera, as the game computes it.</summary>
    Party,

    /// <summary>A camera that flies anywhere; the walking keys move it, not the party.</summary>
    Free,

    /// <summary>Straight down over the party, turned with it.</summary>
    Overhead,

    /// <summary>High behind the party, looking down at it: a tactical, isometric-like view.</summary>
    Behind,

    /// <summary>Follow the controlled character. Available without the debug views.</summary>
    Follow,

    /// <summary>A high, centered view of the controlled member and nearby activity.</summary>
    Strategic,

    /// <summary>Move the follow camera to the other shoulder or the center.</summary>
    Shoulder,
}

/// <summary>The debug camera's held keys for a frame.</summary>
/// <param name="Forward">Fly forward (free).</param>
/// <param name="Back">Fly back (free).</param>
/// <param name="Left">Fly left (free).</param>
/// <param name="Right">Fly right (free).</param>
/// <param name="Up">Fly up (free).</param>
/// <param name="Down">Fly down (free).</param>
/// <param name="TurnLeft">Turn left (free).</param>
/// <param name="TurnRight">Turn right (free).</param>
/// <param name="PitchUp">Look up (free).</param>
/// <param name="PitchDown">Look down (free).</param>
/// <param name="Fast">Four times as fast (free).</param>
/// <param name="Closer">Nearer the party (overhead, behind).</param>
/// <param name="Farther">Farther from the party (overhead, behind).</param>
/// <param name="OrbitLeft">Turn around the party (overhead, behind).</param>
/// <param name="OrbitRight">Turn around the party the other way.</param>
// new: no original counterpart
internal readonly record struct CameraKeys(bool Forward, bool Back, bool Left, bool Right, bool Up, bool Down, bool TurnLeft, bool TurnRight, bool PitchUp, bool PitchDown, bool Fast,
    bool Closer, bool Farther, bool OrbitLeft, bool OrbitRight)
{
    public float OrbitPixels { get; init; }
    public bool Recenter { get; init; }
}

/// <summary>
/// A camera of the host only, for looking at the levels and a fight from elsewhere. It changes the picture and
/// nothing else: the game's camera, the pick (always made from the game's camera), the input the game gets and the per-frame hash are the same in every mode.
/// In <see cref="CameraMode.Free"/> the walking keys fly the camera and the party gets none (as if no key were held).
/// </summary>
// new: no original counterpart; a host tool, not a port
internal sealed class DebugCamera
{
    private const float FlySpeed = 2500f;              // world units a second
    private const float TurnSpeed = 1.6f;               // radians a second
    private const float ZoomStep = 1.1f;                // a wheel notch or a key's step
    private const float ClosestRange = 600f, FarthestRange = 60000f;
    private const float BehindPitch = -0.66f;           // about 38 degrees down
    private const float OverheadPitch = -1.5533f;       // 89 degrees down: straight, and still a heading

    private Vector3 _eye;
    private float _yaw, _pitch;
    private float _overheadHeight = 7000f, _behindRange = 4000f, _orbit;

    /// <summary>The mode drawn.</summary>
    public CameraMode Mode { get; private set; } = CameraMode.Party;

    /// <summary>Whether the walking keys are the camera's (they go to the party in every other mode).</summary>
    public bool TakesWalkKeys => Mode == CameraMode.Free;

    /// <summary>
    /// Whether the view is a tactical one (overhead, behind and above): a click picks what is under the cursor in it (<see cref="WW.HostApi.PickSource.Tactical"/>, a
    /// registered difference from the original; the user's decision of 2026-11-14). Free flight and the party's view pick as the game does.
    /// </summary>
    public bool IsTactical => Mode is CameraMode.Overhead or CameraMode.Behind;

    /// <summary>A line for the picture: the mode and the key back.</summary>
    public string Label => Mode switch
    {
        CameraMode.Free => "debug camera: free (WASD QE arrows, Shift fast; F7 back to the party's view)",
        CameraMode.Overhead => "tactical: overhead, clicks pick here ([ ] turn, - = or wheel height; F7 back)",
        CameraMode.Behind => "tactical: behind and above, clicks pick here ([ ] turn, - = or wheel distance; F7 back)",
        _ => "",
    };

    /// <summary>Picks a mode: the key of the mode shown, or F7, goes back to the party's view. Free flight starts where the party's view is.</summary>
    public void Select(CameraMode mode, in ViewPoint party)
    {
        mode = mode == Mode ? CameraMode.Party : mode;
        if (mode == CameraMode.Free)
        {
            _eye = party.Eye;
            (_yaw, _pitch) = (Heading(party), MathF.Asin(Math.Clamp(party.Forward.Y, -1f, 1f)));
        }
        Mode = mode;
    }

    /// <summary>Moves the camera by a frame's keys and wheel and returns the view to draw from (the party's own in <see cref="CameraMode.Party"/>).</summary>
    public ViewPoint View(in ViewPoint party, CameraKeys keys, float seconds, float wheel)
    {
        var zoom = MathF.Pow(ZoomStep, -wheel) * (keys.Closer ? 1 / (1 + (seconds * 2)) : 1) * (keys.Farther ? 1 + (seconds * 2) : 1);
        _orbit += ((keys.OrbitLeft ? 1 : 0) - (keys.OrbitRight ? 1 : 0)) * TurnSpeed * seconds;
        switch (Mode)
        {
            case CameraMode.Free:
                _yaw += ((keys.TurnRight ? 1 : 0) - (keys.TurnLeft ? 1 : 0)) * TurnSpeed * seconds;
                _pitch = Math.Clamp(_pitch + (((keys.PitchUp ? 1 : 0) - (keys.PitchDown ? 1 : 0)) * TurnSpeed * seconds), -1.55f, 1.55f);
                var axes = Axes(_yaw, _pitch);
                var move = (Forward(axes) * Step(keys.Forward, keys.Back)) + (RightOf(axes) * Step(keys.Right, keys.Left)) + (Vector3.UnitY * Step(keys.Up, keys.Down));
                _eye += move * FlySpeed * (keys.Fast ? 4 : 1) * seconds;
                return new ViewPoint(_eye, axes, party.Zoom);
            case CameraMode.Overhead:
                _overheadHeight = Math.Clamp(_overheadHeight * zoom, ClosestRange, FarthestRange);
                return new ViewPoint(party.Eye + new Vector3(0, _overheadHeight, 0), Axes(Heading(party) + _orbit, OverheadPitch), party.Zoom);
            case CameraMode.Behind:
                _behindRange = Math.Clamp(_behindRange * zoom, ClosestRange, FarthestRange);
                var behind = Axes(Heading(party) + _orbit, BehindPitch);
                return new ViewPoint(party.Eye - (Forward(behind) * _behindRange), behind, party.Zoom);
            default:
                return party;
        }
    }

    private static float Step(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);

    // the party view's heading: its forward's turn about the vertical, 0 along +z
    private static float Heading(in ViewPoint view) => MathF.Atan2(view.Forward.X, view.Forward.Z);

    /// <summary>
    /// The view rotation for a heading and a pitch (radians; pitch up positive): columns right, up, forward, as the scene's camera matrix has them (camera space = world
    /// offset times the matrix; right = up x forward, the game's own handedness).
    /// </summary>
    public static SceneMatrix Axes(float yaw, float pitch)
    {
        var forward = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var right = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
        var up = Vector3.Cross(forward, right);
        return new SceneMatrix(right.X, up.X, forward.X, right.Y, up.Y, forward.Y, right.Z, up.Z, forward.Z);
    }

    private static Vector3 Forward(SceneMatrix m) => new(m.M13, m.M23, m.M33);

    private static Vector3 RightOf(SceneMatrix m) => new(m.M11, m.M21, m.M31);
}

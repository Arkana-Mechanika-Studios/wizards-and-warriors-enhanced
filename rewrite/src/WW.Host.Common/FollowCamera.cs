using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: Reveal just this body and its gear. The shared scene stays in first-person form for other views and replays.
internal readonly record struct FollowSubject(int Slot, int Frame)
{
    public StrategicFocus? Strategy { get; init; }
    public StrategicFacing? Facing { get; init; }
    public int? Avatar { get; init; }
    public int BodySlot => Avatar ?? Slot;

    public bool Owns(in SceneObject obj) => obj.Parent.IsNone
        ? obj.Kind == SceneObjectKind.Creature && obj.Id.Value == BodySlot
        : obj.Kind == SceneObjectKind.Item && obj.Parent.Value == BodySlot;

    public SceneObject Reveal(in SceneObject obj) => obj with
    {
        Visible = true,
        Frame = obj.Parent.IsNone ? Frame : obj.Frame,
    };

    // The game turns a member's whole matrix to aim. Its right axis is
    // independent of look pitch, even when looking straight up or down.
    // Level the drawn parent before placing equipment and projecting shadows.
    public static SceneObject ForDrawing(in SceneObject obj, int partyCount, FollowSubject? subject, out bool local)
    {
        local = subject?.Owns(obj) == true;
        var drawn = local ? subject.GetValueOrDefault().Reveal(obj) : obj;
        if (!drawn.Visible && subject?.Strategy is not null && StrategicFocus.VisibleFromAbove(obj))
            return drawn with { Visible = true };
        if (obj.Kind != SceneObjectKind.Creature || (uint)obj.Id.Value >= partyCount || !obj.Parent.IsNone)
            return drawn;

        var r = obj.Orientation;
        if (subject is { Facing: { } facing, Strategy: { } focus })
        {
            var direction = local ? focus.Heading : facing.Direction(obj.Id.Value);
            if (direction != default)
                return drawn with { Orientation = new SceneMatrix(direction.Y, 0, -direction.X, 0, 1, 0, direction.X, 0, direction.Y) };
        }
        if (r.M32 == 0 || r.M12 != 0) return drawn;
        return drawn with { Orientation = new SceneMatrix(r.M11, 0, r.M13, 0, 1, 0, -r.M13, 0, r.M11) };
    }
}

// new: One controller per window. Movement, aiming rules and sound still belong to the player's original camera.
internal sealed class FollowCamera
{
    private const float NormalDistance = 3020f;
    private const float MinClearance = 1150f;
    private const float RecoverySpeed = 4700f;
    private float _distance = NormalDistance;
    private float _requestedDistance = NormalDistance;
    private float _orbit;
    private float _mouseOrbit;
    private float _clearance = float.PositiveInfinity;
    private Vector3 _lastEye;
    private int _slot = -1;
    private int _avatar = -1;
    private readonly StrategicFacing _facing = new();
    private int _spoke;
    private bool _lowered;

    private int _shoulder = 1;

    public FollowCamera(CameraMode start = CameraMode.Party) => Select(start);

    public bool Enabled { get; private set; }

    public static bool IsPlayMode(CameraMode mode) =>
        mode is CameraMode.Party or CameraMode.Follow or CameraMode.Strategic or CameraMode.Shoulder;

    public void Select(CameraMode mode)
    {
        var high = _distance > StrategicCamera.ShoulderLimit;
        if (mode == CameraMode.Shoulder)
        {
            if (Enabled && !high)
            {
                _shoulder = _shoulder switch { 1 => -1, -1 => 0, _ => 1 };
            }
            return;
        }
        var strategic = mode == CameraMode.Strategic;
        Enabled = (strategic || mode == CameraMode.Follow) && (!Enabled || strategic != high);
        if (Enabled && strategic != high)
        {
            _distance = strategic ? StrategicCamera.NormalDistance : NormalDistance;
        }
        Reset();
    }

    // Keep the player's zoom on map changes, but never interpolate from a different character or room.
    public void Reset()
    {
        _slot = -1;
        _avatar = -1;
        _facing.Reset();
        _orbit = 0;
        _mouseOrbit = 0;
        _requestedDistance = _distance;
        _lowered = false;
        _clearance = float.PositiveInfinity;
    }

    public ViewPoint View(in SceneFrame scene, WalkOverlay overlay, CameraSpace? space, CameraKeys keys, float seconds, float wheel, int? soloFrame = null)
    {
        var first = ViewPoint.Of(scene.Camera);
        var slot = overlay.Members.FirstOrDefault(m => m.Steered)?.Slot;
        if (!Enabled || slot is not int id || (uint)id >= scene.PartyCount || scene.Atmosphere.Underwater)
        {
            Reset();
            return first;
        }
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Id.Value != id || obj.Kind != SceneObjectKind.Creature || obj.ModelId < 0)
            {
                continue;
            }
            // Solo members share one spot. Keep one body through automatic
            // combat turns while the active portrait, pose and orders advance.
            var solo = soloFrame.HasValue && _distance > StrategicCamera.ShoulderLimit;
            var passed = solo && _slot >= 0 && overlay.AutomaticTurnFrom == _slot;
            if ((_slot != id && !passed) || _spoke != scene.Spoke || Vector3.DistanceSquared(first.Eye, _lastEye) > 5000f * 5000f)
            {
                Reset();
            }
            if (!solo || _avatar < 0 || (_avatar != id && !overlay.Members.Any(m => m.Slot == _avatar && m.HitPoints > 0)))
                _avatar = id;
            var continuing = _slot >= 0;
            (_slot, _spoke, _lastEye) = (id, scene.Spoke, first.Eye);
            var dt = Math.Clamp(seconds, 0f, 0.1f);
            var zoom = (keys.Farther ? 1 : 0) - (keys.Closer ? 1 : 0);
            _requestedDistance = Math.Clamp(_requestedDistance * MathF.Pow(1.12f, zoom * 12 * dt - wheel),
                1750f, StrategicCamera.OutdoorLimit);
            // Ease small wheel steps without delaying a change of view.
            // Mouse orbit stays direct so it stops as soon as the drag ends.
            var ease = continuing && _distance > StrategicCamera.ShoulderLimit &&
                _requestedDistance > StrategicCamera.ShoulderLimit && Math.Abs(_requestedDistance - _distance) > 1;
            _distance = ease ? float.Lerp(_distance, _requestedDistance, 1 - MathF.Exp(-20 * dt)) : _requestedDistance;
            var turn = (keys.OrbitLeft ? 1 : 0) - (keys.OrbitRight ? 1 : 0);
            _orbit = turn == 0 ? _orbit * MathF.Exp(-9 * dt) : Math.Clamp(_orbit + (turn * dt * 2.5f), -MathF.PI, MathF.PI);
            // Mouse drags stay where released. The brackets still provide a
            // temporary look around that resting angle.
            if (keys.Recenter || _distance <= StrategicCamera.ShoulderLimit) _mouseOrbit = 0;
            else _mouseOrbit = MathF.IEEERemainder(_mouseOrbit + keys.OrbitPixels * (MathF.PI / 480), MathF.Tau);
            return Place(scene, first, new FollowSubject(id, soloFrame ?? obj.Frame), space, dt, obj.Position.Y);
        }
        Reset();
        return first;
    }

    private ViewPoint Place(in SceneFrame scene, ViewPoint first, FollowSubject subject, CameraSpace? space, float dt, float feet)
    {
        var strategic = _distance > StrategicCamera.ShoulderLimit;
        // The horizontal view direction reverses past vertical. Keep the
        // overhead camera steady when a walk levels an extreme look angle.
        var yaw = (strategic ? MathF.Atan2(-first.Right.Z, first.Right.X) : MathF.Atan2(first.Forward.X, first.Forward.Z)) + _orbit + _mouseOrbit;
        var look = Math.Clamp(MathF.Asin(Math.Clamp(first.Forward.Y, -1, 1)), -0.8f, 0.8f);
        var level = new ViewPoint(first.Eye, DebugCamera.Axes(yaw, 0), first.Zoom);
        var normal = Offset(level, look, lowered: false);
        var pitch = look - 0.405f;
        if (strategic)
        {
            _facing.Update(scene);
            subject = subject with { Avatar = _avatar, Facing = _facing };
            var focus = StrategicFocus.Of(scene, first, _distance, space, subject.BodySlot, feet);
            var heading = _facing.Direction(subject.Slot);
            if (heading != default) focus = focus with { Heading = heading };
            subject = subject with { Strategy = focus };
            if (focus.Room is not null)
            {
                _distance = Math.Min(_distance, StrategicCamera.Farthest);
                _requestedDistance = Math.Min(_requestedDistance, StrategicCamera.Farthest);
                var inside = StrategicCamera.Inside(level, _distance);
                _clearance = float.PositiveInfinity;
                // The original eye can drop to the feet at a step. Keep the high view steady.
                var anchor = first.Eye;
                anchor.Y = Math.Max(anchor.Y, feet + 1152);
                var raised = anchor + inside.Offset;
                subject = subject with { Strategy = focus with { RaisedEye = raised } };
                return new ViewPoint(raised, DebugCamera.Axes(yaw, inside.Pitch), first.Zoom) { Subject = subject };
            }
            (normal, pitch) = StrategicCamera.Raise(scene, level, space, _distance, focus.Amount, normal, pitch);
        }
        var limit = space?.Clearance(scene, first.Eye, normal) ?? normal.Length();
        if (!strategic && space is not null && limit < normal.Length() - 1f)
        {
            // A low ceiling can block every elevated angle. Try shoulder height before moving against the player's back.
            var low = Offset(level, look, lowered: true);
            var lowerLimit = space.Clearance(scene, first.Eye, low);
            _lowered = lowerLimit > limit + (_lowered ? 0f : 200f);
            if (_lowered)
            {
                normal = low;
                limit = lowerLimit;
                pitch = look - 0.315f;
            }
        }
        else
        {
            _lowered = false;
        }

        // Retract at once and ease out once clear. Hide the body while there is no space to see past it.
        _clearance = Math.Min(limit, _clearance + (dt * RecoverySpeed));
        if (_clearance < MinClearance)
        {
            return first;
        }
        var eye = first.Eye + (Vector3.Normalize(normal) * _clearance);
        // Leave the bottom quarter for the dialogue panel, even with a tall character.
        var zoom = first.Zoom * (1 + 0.16f * (subject.Strategy?.Amount ?? 0));
        return new ViewPoint(eye, DebugCamera.Axes(yaw, pitch), zoom) { Subject = subject };
    }

    private Vector3 Offset(ViewPoint level, float look, bool lowered)
    {
        var back = _distance * (lowered ? 0.92f : 1f);
        var height = back * (lowered ? 0.05f : 0.256f);
        var side = _shoulder * back * (lowered ? 0.245f : 0.277f);
        var (sin, cos) = MathF.SinCos(look);
        return (level.Right * side) - (level.Forward * ((back * cos) + (height * sin))) + (Vector3.UnitY * ((height * cos) - (back * sin)));
    }
}

using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: Each window sees the same world positions, even on a guest. Track the
// direction travelled without turning the camera or changing weapon aim.
internal sealed class StrategicFacing
{
    // new: The last sample, the movement axes and the direction shown on screen.
    private readonly record struct Track(Vector2 Position, Vector2 Yaw, Vector2 Direction);
    private Track[] _members = [];

    public void Reset() => Array.Clear(_members);

    public Vector2 Direction(int slot) => _members[slot].Direction;

    public void Update(in SceneFrame scene)
    {
        if (_members.Length != scene.PartyCount) _members = new Track[scene.PartyCount];
        foreach (ref readonly var body in scene.ObjectSpan)
        {
            var slot = body.Id.Value;
            if (body.Kind != SceneObjectKind.Creature || (uint)slot >= _members.Length || !body.Parent.IsNone) continue;
            ref var last = ref _members[slot];
            var at = new Vector2(body.Position.X, body.Position.Z);
            var yaw = GroundHeading(body.Orientation);
            var step = at - last.Position;
            var distance = step.LengthSquared();
            // Hold the last direction at rest, including duplicate network
            // pictures. An explicit turn or teleport establishes a new heading.
            // Accumulate small steps. A last few units of braking in reverse
            // should not turn a stopped character all the way around.
            if (last.Yaw == default || distance > 1600 * 1600)
                last = new Track(at, yaw, yaw);
            else if (distance >= 52 * 52)
                last = new Track(at, yaw, Vector2.Normalize(step));
            else if (yaw != last.Yaw)
                last = new Track(at, yaw, yaw);
        }
    }

    // The right axis is independent of head pitch, even past vertical.
    public static Vector2 GroundHeading(SceneMatrix matrix) => new(-matrix.M13, matrix.M11);
}

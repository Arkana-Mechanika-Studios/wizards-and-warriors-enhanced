using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common;

// new: Keep the member's original eye and heading even when the renderer uses the raised camera.
internal readonly record struct StrategicFocus(Vector3 Eye, Vector2 Heading, float Amount)
{
    private HashSet<SceneObjectId>? Hidden { get; init; }
    public StrategicRoom? Room { get; init; }
    public Vector3? RaisedEye { get; init; }

    public bool Hides(in SceneObject obj) => Hidden?.Contains(obj.Parent.IsNone ? obj.Id : obj.Parent) == true;

    public static StrategicFocus Of(in SceneFrame scene, ViewPoint first, float distance, CameraSpace? space, int slot, float feet)
    {
        var t = Math.Clamp((distance - StrategicCamera.ShoulderLimit) / (StrategicCamera.NormalDistance - StrategicCamera.ShoulderLimit), 0, 1);
        var heading = new Vector2(first.Forward.X, first.Forward.Z);
        var direction = heading.LengthSquared() > 0 ? Vector2.Normalize(heading) : Vector2.UnitY;
        // Keep the cutaway and the rings until the actual switch to
        // shoulder view. A second threshold here made the roof flash back.
        var room = space?.Room(scene, first.Eye, feet);
        return new StrategicFocus(first.Eye, direction, room is null ? t * t * (3 - 2 * t) : 1)
        {
            Hidden = space is null ? null : Blocked(scene, first.Eye, space, slot, room),
            Room = room,
        };
    }

    // Test from the player's eye. Keep this result with the displayed frame so a later
    // click cannot pick a creature or its equipment through a wall or another floor.
    private static HashSet<SceneObjectId>? Blocked(in SceneFrame scene, Vector3 eye, CameraSpace space, int slot, StrategicRoom? room)
    {
        HashSet<SceneObjectId>? hidden = null;
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (!obj.Parent.IsNone || obj.Id.Value == slot || obj.Kind is not (SceneObjectKind.Creature or SceneObjectKind.Item))
            {
                continue;
            }
            var p = obj.Position;
            var target = new Vector3(p.X, p.Y + (obj.Kind == SceneObjectKind.Creature ? 850 : 100), p.Z);
            if (!VisibleFromAbove(obj) || room?.Hides(target) == true ||
                Vector3.DistanceSquared(target, eye) > 24000f * 24000f ||
                !space.CanSee(scene, obj.Id, eye, target, room))
            {
                (hidden ??= []).Add(obj.Id);
            }
        }
        return hidden;
    }

    // The first-person camera suppresses overlapping bodies in a session.
    // An attack offer requires a visible world body even at that distance.
    public static bool VisibleFromAbove(in SceneObject obj) =>
        obj.Visible || obj.Interaction.Action == SceneAction.Attack;
}

// new: Share the shoulder camera's zoom controls. Tighten the framing indoors,
// where the walls cut off most of the view at the outdoor distance.
internal static class StrategicCamera
{
    public const float ShoulderLimit = 4800;
    public const float NormalDistance = 8600;
    public const float Farthest = 12500;
    public const float OutdoorLimit = 24000;

    public static (Vector3 Offset, float Pitch) Inside(ViewPoint level, float distance)
    {
        const float angle = 1.16f;
        var offset = Vector3.UnitY * MathF.Sin(angle) - level.Forward * MathF.Cos(angle);
        return (offset * (distance * 0.50f), -angle - 0.07f);
    }

    public static (Vector3 Offset, float Pitch) Raise(in SceneFrame scene, ViewPoint level, CameraSpace? space,
        float distance, float amount, Vector3 shoulder, float pitch)
    {
        var angle = 1.04f + 0.24f * Math.Clamp((distance - NormalDistance) / (Farthest - NormalDistance), 0, 1);
        var height = distance * MathF.Sin(angle);
        var above = space?.Clearance(scene, level.Eye, Vector3.UnitY * height) ?? height;
        var back = Math.Min(distance * MathF.Cos(angle), 3400 + above * 0.25f);
        if (space is not null && above > 2400)
            back = OrbitClearance(scene, level, space, above, back);
        var high = Vector3.UnitY * above - level.Forward * back;
        // Aim slightly below the original eye. This leaves the bottom of the view free for the dialogue panel.
        var down = MathF.Atan2(above + 1000, back);
        return (Vector3.Lerp(shoulder, high, amount), float.Lerp(pitch, -down, amount));
    }

    // Measure both sides of the orbit at fixed world angles. A post
    // should start lifting the view before it crosses the character.
    private static float OrbitClearance(in SceneFrame scene, ViewPoint level, CameraSpace space, float height, float back)
    {
        const float arc = MathF.Tau / 16;
        var heading = MathF.Atan2(level.Forward.X, level.Forward.Z) / arc;
        var start = (int)MathF.Floor(heading);
        var limit = back;
        // Keep both neighbours clear. Ease the next two on each side
        // into the limit as the view approaches them.
        for (var i = start - 2; i <= start + 3; i++)
        {
            var weight = Math.Clamp((3 - Math.Abs(heading - i)) / 2, 0, 1);
            if (weight == 0 || back * (1 - weight) >= limit) continue;
            var (sin, cos) = MathF.SinCos(i * arc);
            var direction = new Vector3(sin, 0, cos);
            var clear = ClearDiagonal(scene, space, level.Eye, direction, height, back);
            limit = Math.Min(limit, float.Lerp(back, clear, weight));
        }
        // A thin obstacle can still lie between two samples.
        return ClearDiagonal(scene, space, level.Eye, level.Forward, height, limit);
    }

    private static float ClearDiagonal(in SceneFrame scene, CameraSpace space, Vector3 eye, Vector3 direction, float height, float back)
    {
        // Sight past the near edge of the member's footprint. A clear
        // line to the original eye alone can still bury the legs in stone.
        var near = direction * SelectionRing.Radius + Vector3.UnitY * 1000;
        var from = eye - near;
        var high = Vector3.UnitY * height + near;
        var desired = high - direction * back;
        if (space.Clearance(scene, from, desired) >= desired.Length() - 1) return back;
        var clear = 0f;
        for (var i = 0; i < 6; i++)
        {
            var test = (back + clear) / 2;
            var candidate = high - direction * test;
            if (space.Clearance(scene, from, candidate) >= candidate.Length() - 1) clear = test;
            else back = test;
        }
        return clear;
    }
}

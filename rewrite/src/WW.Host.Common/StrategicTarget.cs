using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: An approach belongs to one object in the displayed frame. Keep
// values only. Scene buffers are borrowed until the next game update.
internal readonly record struct StrategicTarget(int Pick, SceneInteraction Use, Vector3 At)
{
    public bool Enemy => Use.Action == SceneAction.Attack;

    public static StrategicTarget? Find(in SceneFrame scene, int pick)
    {
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Id.Value != pick || obj.Interaction.Action == SceneAction.None) continue;
            var p = obj.Position;
            return new StrategicTarget(pick, obj.Interaction, new Vector3(p.X, p.Y, p.Z));
        }
        return null;
    }

    public bool Visible(in SceneFrame scene, StrategicFocus focus, CameraSpace space)
    {
        var aim = At + Vector3.UnitY * (Enemy || Use.Action == SceneAction.Talk ? 850 : 100);
        return focus.Room?.Hides(aim) != true && space.CanSee(scene, new SceneObjectId(Pick), focus.Eye, aim, focus.Room);
    }

    public bool Matches(StrategicTarget other)
    {
        // A newly dropped item can still be settling. Allow that short
        // vertical fall without following a rolling object or fleeing NPC.
        var delta = other.At - At;
        if (Use.Action == SceneAction.Take && delta.Y is < 0 and >= -1280) delta.Y = 0;
        var limit = Enemy ? 1600 : 512;
        return Use.Revision == other.Use.Revision && Use.Action == other.Use.Action && delta.LengthSquared() <= limit * limit;
    }

    // Stop on the near side. Try the flanks if that spot is in a wall.
    // The target may be a lever above the floor or an NPC on a slope.
    public bool Approach(StrategicRoute route, CameraSpace space, in SceneFrame scene, StrategicRoom? room, Vector3 feet)
    {
        if (Use.Reach == 0) return false;
        var toward = feet - At;
        toward.Y = 0;
        if (toward.LengthSquared() < 1 || toward.LengthSquared() > WalkSurface.Limit * WalkSurface.Limit) return false;
        var direction = Vector3.Normalize(toward);
        // Talk uses a 3D distance. Leave room for the height difference
        // on a hillside and the walker's ordinary stopping tolerance.
        var reach = (float)Use.Reach;
        if (Use.Action == SceneAction.Talk)
        {
            var rise = feet.Y - At.Y;
            reach = MathF.Sqrt(Math.Max(0, reach * reach - rise * rise));
        }
        var radius = Math.Max(0, reach - 240);
        space.ScanWalk(scene, room, feet, At, route.Surface);
        ReadOnlySpan<float> angles = [0, 0.6f, -0.6f, 1.2f, -1.2f];
        foreach (var angle in angles)
        {
            var point = At + Vector3.Transform(direction, Matrix4x4.CreateRotationY(angle)) * radius;
            if (space.Floor(scene, point, room is not null) is not { } y) continue;
            point.Y = y;
            if (!route.Plan(room, scene.Water, point)) continue;
            var delta = route.Destination - At;
            if (delta.X * delta.X + delta.Z * delta.Z <= (float)Use.Reach * Use.Reach) return true;
        }
        return false;
    }
}

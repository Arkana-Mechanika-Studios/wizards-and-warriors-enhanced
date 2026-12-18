using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Index nearby triangles once per route check. Keep reusable buffers in
// the local window. No scene pointers or animated mesh references survive.
internal sealed class WalkSurface
{
    public const float Limit = 32768;
    public const float Radius = 560;
    public const float TurnRadius = 640;
    public const float Step = 384;
    // Physics can stand on the leading foot two treads before the centre.
    public const float StairReach = Step * 2 + 64;
    private const float Knee = 480;
    private const float Torso = 780;
    private readonly StrategicTiles _tiles = new(scale: 2, extent: 2);
    private readonly StrategicTiles _propTiles = new(scale: 2, extent: 2);
    private readonly List<(ShadowFace Face, CameraSpace.Bounds Box, SurfaceKind Kind)> _faces = [];
    private readonly List<(Vector3 Base, float Clearance, float Height)> _boxes = [];
    private float _reach = Limit + TurnRadius;
    public Vector3 Origin { get; private set; }

    // new: Props can obstruct a walk but cannot support one.
    private enum SurfaceKind { Building, Terrain, Prop }

    // Outdoor tiles can be steeper than a walkable building face. Use the
    // same test at the feet, along the route and at the clicked triangle.
    public static bool SupportsWeight(ShadowFace face, bool terrain)
    {
        var n = Vector3.Cross(face.B - face.A, face.C - face.A);
        return n.Y * n.Y >= (terrain ? 0.25f : 0.65f) * n.LengthSquared();
    }

    public void Clear(Vector3 origin, float reach = Limit + TurnRadius)
    {
        Origin = origin;
        _reach = reach;
        _tiles.Clear();
        _propTiles.Clear();
        _boxes.Clear();
        _faces.Clear();
    }

    public void Collect(MeshBatch batch, Vector3 offset, SceneMatrix? rotation) => Add(batch, offset, rotation, SurfaceKind.Building);

    public void Terrain(MeshBatch batch, Vector3 offset, SceneMatrix? rotation) => Add(batch, offset, rotation, SurfaceKind.Terrain);

    public void Obstacle(MeshBatch batch, Vector3 offset, SceneMatrix rotation) => Add(batch, offset, rotation, SurfaceKind.Prop);

    public void PropBox(Vector3 offset, float clearance, float height)
    {
        _propTiles.Add(new CameraSpace.Bounds(offset, offset), _boxes.Count, clearance + TurnRadius - Radius);
        _boxes.Add((offset, clearance, height));
    }

    private void Add(MeshBatch batch, Vector3 offset, SceneMatrix? rotation, SurfaceKind kind)
    {
        for (var i = 0; i < batch.Indices.Length; i += 3)
        {
            var face = ShadowFace.From(batch, i, offset, rotation);
            var box = face.Bounds;
            if (!box.Near(Vector3.Zero, _reach)) continue;
            _tiles.Add(box, _faces.Count, TurnRadius);
            _faces.Add((face, box, kind));
        }
    }

    // Follow the highest solid surface under head height. A low ceiling or
    // the underside of an adjacent storey must not become a step.
    public float? Floor(Vector3 point, out bool terrain, bool descending = false, bool onStairs = false)
    {
        terrain = false;
        if (_tiles.Near(point) is not { } nearby) return null;
        var start = point + Vector3.UnitY * StrategicTreads.Headroom;
        // While descending, inertia can leave the feet above the hillside.
        // Only the current position gets this allowance. Every step ahead
        // still needs continuous support and the usual height limit.
        var drop = descending ? 1024 : onStairs ? StairReach : Step;
        var down = -Vector3.UnitY * (StrategicTreads.Headroom + drop + 1);
        var best = 1f;
        var level = false;
        foreach (var i in nearby)
        {
            var (face, box, kind) = _faces[i];
            if (kind == SurfaceKind.Prop || point.X < box.Min.X || point.X > box.Max.X || point.Z < box.Min.Z || point.Z > box.Max.Z)
                continue;
            var hit = CameraSpace.Segment.Hit(start, down, face);
            if (hit >= best) continue;
            best = hit;
            terrain = kind == SurfaceKind.Terrain;
            level = SupportsWeight(face, terrain);
        }
        if (!level) return null;
        var y = start.Y + best * down.Y;
        return y - point.Y <= Step + 0.1f && point.Y - y <= (terrain || onStairs ? drop : Step) + 0.1f ? y : null;
    }

    public bool ClearAt(Vector3 point, float radius, out Vector2 wall, out Vector2 boxExits, float? landing = null)
    {
        wall = boxExits = default;
        if (_tiles.Near(point) is not { } nearby) return false;
        var centre = new Vector2(point.X, point.Z);
        // Physics uses square bounds for trunks and posts, often wider than the model.
        // Allow a member already touching the box to slide along its edge.
        if (_propTiles.Near(point) is { } props)
        {
            foreach (var index in props)
            {
                var (bottom, clearance, height) = _boxes[index];
                if (point.Y > bottom.Y + height || point.Y + StrategicTreads.Headroom < bottom.Y) continue;
                var delta = centre - new Vector2(bottom.X, bottom.Z);
                var edge = Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));
                var limit = Math.Min(clearance + radius - Radius, Math.Max(Math.Abs(bottom.X), Math.Abs(bottom.Z)));
                if (edge >= limit) continue;
                // Either adjacent side can work. A second trunk may block the
                // nearest one. Never project through the centre to the far side.
                var margin = limit + TurnRadius - radius + 1;
                boxExits = new Vector2(Math.Sign(delta.X) * margin, Math.Sign(delta.Y) * margin) - delta;
                return false;
            }
        }
        var nearest = radius * radius;
        NearestWall(nearby, centre, (landing ?? point.Y) + Knee, landing is null, ref nearest, ref wall);
        NearestWall(nearby, centre, point.Y + Torso, landing is null, ref nearest, ref wall);
        return nearest == radius * radius;
    }

    // Both marker adjustments and steps across risers must stop at solid
    // walls, even when a wall consists of several short panels.
    public bool CrossesWall(Vector3 from, Vector3 to)
    {
        if (_tiles.Near(from) is not { } nearby) return true;
        var delta = to - from;
        var low = Math.Min(from.Y, to.Y) + Knee;
        var high = Math.Max(from.Y, to.Y) + Torso;
        foreach (var i in nearby)
        {
            var (face, box, kind) = _faces[i];
            if (box.Max.Y < low || box.Min.Y > high) continue;
            if (kind == SurfaceKind.Terrain && SupportsWeight(face, true)) continue;
            if (CameraSpace.Segment.Crosses(from + Vector3.UnitY * Knee, delta, face) ||
                CameraSpace.Segment.Crosses(from + Vector3.UnitY * Torso, delta, face)) return true;
        }
        return false;
    }

    // A flat wall can span several triangles. An arbitrary triangle edge
    // would send a click near a seam diagonally along the wall.
    private void NearestWall(List<int> nearby, Vector2 centre, float height, bool climbing, ref float nearest, ref Vector2 away)
    {
        foreach (var i in nearby)
        {
            var (face, box, kind) = _faces[i];
            if (box.Max.Y < height || box.Min.Y > height || (kind == SurfaceKind.Terrain && SupportsWeight(face, true)) ||
                face.Slice(height) is not { } wall) continue;
            // The body can span two short treads. Check the actual rise
            // under each footstep instead of treating the next riser as a wall.
            if (climbing && kind == SurfaceKind.Building && box.Max.Y - box.Min.Y <= Step + 0.1f) continue;
            var edge = wall.B - wall.A;
            var length = Math.Max(0.001f, edge.LengthSquared());
            var along = Vector2.Dot(centre - wall.A, edge) / length;
            var closest = wall.A + edge * Math.Clamp(along, 0, 1);
            var distance = Vector2.DistanceSquared(centre, closest);
            if (distance >= nearest) continue;

            // A legal position after coasting can be inside our safety margin.
            // Allow leaving it on the same side of the wall, never crossing it.
            var start = wall.A + edge * Math.Clamp(-Vector2.Dot(wall.A, edge) / length, 0, 1);
            if (Vector2.Dot(centre, start) < 0) continue;
            away = centre - closest;
            nearest = distance;
        }
    }
}

// new: Only the current input sample may consult the displayed water tiles.
internal readonly ref partial struct WalkMap(WalkSurface surface, StrategicRoom? room, SceneWater water,
    float radius = WalkSurface.Radius, float? landing = null)
{
    private Vector3 Origin => surface.Origin;

    private bool CrossesWall(Vector3 from, Vector3 to) => surface.CrossesWall(from - Origin, to - Origin);

    public Vector3? Stand(Vector3 point) =>
        Support(point, out _) is { } at && ClearAt(at, out _, out _) ? at : null;

    private bool ClearAt(Vector3 at, out Vector2 wall, out Vector2 exits) =>
        surface.ClearAt(at - Origin, radius, out wall, out exits, landing - Origin.Y);

    private bool Hidden(Vector3 at) => room?.Hides(at) == true;

    private Vector3? Support(Vector3 point, out bool terrain)
    {
        terrain = false;
        var local = point - Origin;
        if (local.X * local.X + local.Z * local.Z > WalkSurface.Limit * WalkSurface.Limit ||
            surface.Floor(local, out terrain) is not float y) return null;
        local.Y = y;
        var at = local + Origin;
        if (landing is float level && Math.Abs(at.Y - level) > WalkSurface.Step) return null;
        // The cutaway hides other storeys at a crossing. They can still
        // carry a route if each step reaches them on continuous ground.
        if (room is null && Wet(at)) return null;
        return at;
    }

    public bool Clear(Vector3 from, Vector3 to) =>
        Traverse(from, to) is { } end && Math.Abs(end.Y - to.Y) <= 48;

    // Measure the rise per footstep, not over an entire search cell.
    public Vector3? Traverse(Vector3 from, Vector3 to)
    {
        var spacing = room is null ? StrategicRoom.Spacing : StrategicRoom.Spacing / 2;
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, to) / spacing));
        var last = from;
        for (var i = 1; i <= steps; i++)
        {
            var at = Vector3.Lerp(from, to, (float)i / steps);
            at.Y = last.Y;
            if (Stand(at) is not { } next || CrossesWall(last, next)) return null;
            last = next;
        }
        return last;
    }

    private bool Wet(Vector3 at)
    {
        var x = (int)MathF.Floor(at.X / TerrainMesh.TileSize);
        var z = (int)MathF.Floor(at.Z / TerrainMesh.TileSize);
        if ((uint)x >= water.Width || (uint)z >= water.Height) return false;
        var index = water.TileSpan[z * water.Width + x].Wave;
        if (index == 0) return false;
        if (index >= water.WaveCount) return true;
        // The tile can also hold dry land or a bridge above the highest wave.
        var wave = water.WaveSpan[index];
        return at.Y <= wave.Rest + 2 * Math.Abs(wave.Amplitude);
    }
}

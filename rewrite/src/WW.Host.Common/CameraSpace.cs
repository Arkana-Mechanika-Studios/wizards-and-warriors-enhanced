using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Guests have no simulation world. Trace the same local meshes for every window, including doors at their current transforms.
internal sealed partial class CameraSpace(SceneAssets assets, IReadOnlyList<string> models, IReadOnlyList<string> buildings)
{
    private const float Margin = 135f;
    private const float Chunk = TerrainMesh.TileSize * TerrainMesh.ChunkTiles;
    private readonly Dictionary<MeshBatch, Bounds> _bounds = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MeshBatch, Bounds[]> _sections = new(ReferenceEqualityComparer.Instance);
    private const int SectionIndices = 3 * 16;
    private readonly List<WorldMesh> _world = [];

    private PartyShadow? _shadow;
    private StrategicFloor? _floor;
    private readonly StrategicRoomCache _rooms = new();
    private readonly Dictionary<SceneObjectId, (Vector3 Target, bool Visible)> _rays = [];
    private readonly PartyLighting _lighting = new(assets, models);

    // Draw before asking for another member. The renderer reuses the shadow picture.
    public MeshBatch? Shadow(in SceneFrame scene, in SceneObject body, SceneVec3? motion, int? clock = null, FollowSubject? subject = null)
    {
        if (body.Kind != SceneObjectKind.Creature || (uint)body.Id.Value >= scene.PartyCount || !body.Visible ||
            (uint)body.ModelId >= models.Count || !body.Parent.IsNone ||
            Vector3.DistanceSquared(subject?.Strategy?.Eye ?? Point(scene.Camera.Position), Point(body.Position)) > 18000f * 18000f)
        {
            return null;
        }
        var pose = assets.PosedModel(models[body.ModelId], body.Frame, body.TexturePhases, body.HiddenGroups, keep: true, member: motion.HasValue);
        var feet = Point(body.Position);
        var buildingsOnly = subject?.Strategy?.Room?.HasBuildingFloor == true;
        if (pose.Count == 0 || Floor(scene, feet, buildingsOnly) is not float ground)
        {
            return null;
        }
        var lights = _lighting.At(this, scene, feet, clock);
        var shadow = _shadow ??= new PartyShadow();
        shadow.Begin(feet.Y - ground);
        VisitSolids(scene, feet, PartyShadow.Reach, shadow.Receive, buildingsOnly);
        var marker = subject?.Strategy is { } focus ? new PartyMarker(focus, subject.Value.Owns(body), feet) : default;
        return shadow.Project(pose, body.Orientation, Point(motion ?? default), lights, marker);
    }

    public StrategicRoom? Room(in SceneFrame scene, Vector3 eye, float feet)
    {
        if (_rooms.Find(scene, eye, feet) is { } cached)
        {
            return cached;
        }
        var up = Vector3.UnitY * StrategicCamera.Farthest;
        // The crypt entrance stairs still belong to the outdoor map. Look for an
        // actual building overhead there, ignoring the terrain and tree canopy.
        var hit = TraceWorld(scene, eye, up, camera: false, buildingsOnly: true);
        // A shaft may extend past the probe. Stay in the indoor view while
        // crossing the opening, even when the ceiling is out of range.
        if (hit >= 1 && scene.InteriorBspId < 0)
        {
            return null;
        }
        var floor = _floor ??= new StrategicFloor();
        floor.Clear();
        // The outdoor terrain can run straight through a building's stairwell.
        VisitSolids(scene, eye, StrategicRoom.Radius, floor.Collect, buildingsOnly: true);
        var room = floor.Build(eye, feet, hit * up.Y < 64 ? StrategicRoom.Radius : hit * up.Y);
        _rooms.Remember(scene, feet, room);
        _rays.Clear();
        return room;
    }

    private void VisitSolids(in SceneFrame scene, Vector3 centre, float radius, Action<MeshBatch, Vector3, SceneMatrix?> visit,
        bool buildingsOnly = false, Action<MeshBatch, Vector3, SceneMatrix?>? terrain = null)
    {
        var reach = new Vector3(radius);
        foreach (var mesh in World(scene, new Bounds(centre - reach, centre + reach), buildingsOnly))
        {
            var local = mesh.Local(centre);
            var collect = mesh.Terrain && terrain is not null ? terrain : visit;
            for (var i = 0; i < mesh.Batches.Count; i++)
            {
                var batch = mesh.Batches[i];
                if ((batch.Style & (MeshStyle.Translucent | MeshStyle.Masked)) == 0 && Box(batch).Near(local, radius))
                {
                    collect(batch, mesh.Origin - centre, mesh.Rotation);
                }
            }
        }
    }

    public float Clearance(in SceneFrame scene, Vector3 eye, Vector3 offset) =>
        Distance(offset, TraceWorld(scene, eye, offset, camera: true));

    // Trace to the flame, ignoring its own prop and a small tolerance for a fixture recessed in the wall.
    public bool LightReaches(in SceneFrame scene, Vector3 from, Vector3 offset, bool buildingsOnly = false) =>
        (1 - TraceWorld(scene, from, offset, camera: false, buildingsOnly)) * offset.Length() <= 48f;

    // The room fixes the eye and walls. A moving target needs a new ray even
    // if it occupies a slot that was visible on the previous draw.
    public bool CanSee(in SceneFrame scene, SceneObjectId id, Vector3 eye, Vector3 target, StrategicRoom? room)
    {
        if (room is null) return LightReaches(scene, eye, target - eye);
        if (_rays.TryGetValue(id, out var ray) && ray.Target == target) return ray.Visible;
        var visible = LightReaches(scene, eye, target - eye, room.HasBuildingFloor);
        _rays[id] = (target, visible);
        return visible;
    }

    // The ground probe needs an exact height. The clearance probe also checks the camera's edges and props.
    public float? Floor(in SceneFrame scene, Vector3 at, bool buildingsOnly = false)
    {
        var from = at + Vector3.UnitY * 540;
        const float reach = 3100;
        var hit = TraceWorld(scene, from, -Vector3.UnitY * reach, camera: false, buildingsOnly);
        return hit < 1 ? from.Y - hit * reach : null;
    }

    // new: The same terrain chunks and moving building parts receive shadows and stop camera rays.
    private readonly record struct WorldMesh(IReadOnlyList<MeshBatch> Batches, Vector3 Origin = default,
        SceneMatrix? Rotation = null, bool Terrain = false)
    {
        public Vector3 Local(Vector3 point) => Rotation is { } r ? Inverse(point - Origin, r) : point - Origin;
    }

    private List<WorldMesh> World(in SceneFrame scene, Bounds box, bool buildingsOnly = false)
    {
        _world.Clear();
        if (!buildingsOnly && assets.Terrain(scene.Spoke) is { } terrain)
        {
            var lastX = Math.Min(terrain.Width / TerrainMesh.ChunkTiles - 1, (int)(box.Max.X / Chunk));
            var lastZ = Math.Min(terrain.Height / TerrainMesh.ChunkTiles - 1, (int)(box.Max.Z / Chunk));
            for (var z = Math.Max(0, (int)(box.Min.Z / Chunk)); z <= lastZ; z++)
            {
                for (var x = Math.Max(0, (int)(box.Min.X / Chunk)); x <= lastX; x++)
                {
                    _world.Add(new WorldMesh(terrain.Chunk(x, z), Terrain: true));
                }
            }
        }
        foreach (ref readonly var p in scene.PlacementSpan)
        {
            // Some placement boxes miss part of their own interior, including the temple lift.
            var outside = box.Max.X < p.MinX || box.Min.X > p.MaxX || box.Max.Z < p.MinZ || box.Min.Z > p.MaxZ;
            if ((outside && p.BspId != scene.InteriorBspId) ||
                (uint)p.BspId >= buildings.Count || assets.Building(buildings[p.BspId]) is not { } building)
            {
                continue;
            }
            var origin = Point(p.Origin);
            for (var i = 0; i < building.ModelBatches.Count; i++)
            {
                var mesh = new WorldMesh(building.ModelBatches[i], origin);
                foreach (ref readonly var model in scene.ModelSpan)
                {
                    if (model.BspId == p.BspId && model.Model == i)
                    {
                        mesh = new WorldMesh(mesh.Batches, origin + Point(model.Offset), model.Rotation);
                        break;
                    }
                }
                _world.Add(mesh);
            }
            _world.Add(new WorldMesh(assets.Floor(scene.Spoke, buildings[p.BspId], p.Origin)));
        }
        return _world;
    }

    private float TraceWorld(in SceneFrame scene, Vector3 eye, Vector3 offset, bool camera, bool buildingsOnly = false)
    {
        var line = new Segment(eye, offset, camera);
        float nearest = 1;
        foreach (var mesh in World(scene, line.Box, buildingsOnly))
        {
            var local = mesh.Rotation is { } rotation
                ? line.InModel(mesh.Origin, rotation)
                : new Segment(eye - mesh.Origin, offset, camera);
            Trace(mesh.Batches, local, ref nearest);
        }

        if (!camera)
        {
            return nearest;
        }
        // Tree trunks and foliage can sit between the terrain walls and the player. Don't retract for nearby party members.
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Kind != SceneObjectKind.Prop || !obj.Visible || (uint)obj.ModelId >= models.Count || !obj.Parent.IsNone ||
                !line.Box.Near(Point(obj.Position), 4000f))
            {
                continue;
            }
            var local = line.InModel(Point(obj.Position), obj.Orientation);
            var batches = assets.PosedModel(models[obj.ModelId], obj.Frame, obj.TexturePhases, obj.HiddenGroups, keep: true);
            Trace(batches, local, ref nearest, cache: false);
        }
        return nearest;
    }

    private static Vector3 Point(SceneVec3 v) => new(v.X, v.Y, v.Z);

    private static Vector3 Inverse(Vector3 v, SceneMatrix r) => new(
        v.X * r.M11 + v.Y * r.M12 + v.Z * r.M13,
        v.X * r.M21 + v.Y * r.M22 + v.Z * r.M23,
        v.X * r.M31 + v.Y * r.M32 + v.Z * r.M33);

    private Bounds Box(MeshBatch batch)
    {
        if (!_bounds.TryGetValue(batch, out var box))
        {
            _bounds.Add(batch, box = Bounds.Of(batch));
        }
        return box;
    }

    private static float Distance(Vector3 offset, float fraction) =>
        Math.Max(0, offset.Length() * fraction - (fraction < 1 ? Margin : 0));

    private void Trace(IReadOnlyList<MeshBatch> batches, in Segment line, ref float nearest, bool cache = true)
    {
        for (var i = 0; i < batches.Count; i++)
        {
            var batch = batches[i];
            if ((batch.Style & MeshStyle.Translucent) != 0)
            {
                continue;
            }
            if (cache && !line.Box.Overlaps(Box(batch)))
            {
                continue;
            }
            if (!cache || batch.Indices.Length <= SectionIndices)
            {
                line.Trace(batch, ref nearest);
                continue;
            }
            var sections = Sections(batch);
            for (var j = 0; j < sections.Length; j++)
            {
                if (line.Box.Overlaps(sections[j]))
                {
                    var first = j * SectionIndices;
                    line.Trace(batch, ref nearest, first, first + SectionIndices);
                }
            }
        }
    }

    // A single batch can span an entire building. Split its static local
    // geometry once so a short ray only tests nearby groups of triangles.
    private Bounds[] Sections(MeshBatch batch)
    {
        if (_sections.TryGetValue(batch, out var sections)) return sections;
        sections = new Bounds[(batch.Indices.Length + SectionIndices - 1) / SectionIndices];
        for (var i = 0; i < sections.Length; i++)
        {
            var first = i * SectionIndices;
            sections[i] = Bounds.Of(batch, first, first + SectionIndices);
        }
        _sections.Add(batch, sections);
        return sections;
    }

    // new: Reject mesh batches outside the camera path before testing their faces.
    internal readonly record struct Bounds(Vector3 Min, Vector3 Max)
    {
        public bool Overlaps(Bounds box) =>
            Min.X <= box.Max.X && Max.X >= box.Min.X && Min.Y <= box.Max.Y && Max.Y >= box.Min.Y &&
            Min.Z <= box.Max.Z && Max.Z >= box.Min.Z;

        public bool Near(Vector3 point, float reach) => Vector3.DistanceSquared(point, Vector3.Clamp(point, Min, Max)) <= reach * reach;

        public static Bounds Of(MeshBatch batch, int first = 0, int end = int.MaxValue)
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (int i = first; i < Math.Min(end, batch.Indices.Length); i++)
            {
                var vertex = new Vector3(batch.Vertices.AsSpan(batch.Indices[i] * MeshBatch.Stride, 3));
                min = Vector3.Min(vertex, min);
                max = Vector3.Max(vertex, max);
            }
            return new Bounds(min, max);
        }
    }

    // new: Test the center and the edges of a small camera footprint against both sides of each face.
    internal readonly struct Segment(Vector3 start, Vector3 delta, bool edges = true)
    {
        public Bounds Box { get; } = new(Vector3.Min(start, start + delta) - new Vector3(Margin),
            Vector3.Max(start, start + delta) + new Vector3(Margin));

        public Segment InModel(Vector3 origin, SceneMatrix rotation) =>
            new(Inverse(start - origin, rotation), Inverse(delta, rotation), edges);

        public void Trace(MeshBatch batch, ref float nearest, int first = 0, int end = int.MaxValue)
        {
            Vector3 Vertex(int i) => new(batch.Vertices.AsSpan(batch.Indices[i] * MeshBatch.Stride, 3));
            for (int i = first; i < Math.Min(end, batch.Indices.Length); i += 3)
            {
                var a = Vertex(i);
                var b = Vertex(i + 1);
                var c = Vertex(i + 2);
                var bounds = new Bounds(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
                if (!Box.Overlaps(bounds))
                {
                    continue;
                }
                var ab = b - a;
                var ac = c - a;
                var from = start - a;
                Intersect(from, ab, ac, delta, ref nearest);
                if (!edges)
                {
                    continue;
                }
                Intersect(from, ab, ac, delta + Vector3.UnitY * 90, ref nearest);
                Intersect(from, ab, ac, delta - Vector3.UnitY * 90, ref nearest);
                var side = MathF.Abs(delta.X) > MathF.Abs(delta.Z) ? Vector3.UnitZ : Vector3.UnitX;
                Intersect(from, ab, ac, delta + side * 90, ref nearest);
                Intersect(from, ab, ac, delta - side * 90, ref nearest);
            }
        }

        public static bool Crosses(Vector3 start, Vector3 delta, ShadowFace face) => Hit(start, delta, face) < 1;

        public static float Hit(Vector3 start, Vector3 delta, ShadowFace face)
        {
            var nearest = 1f;
            Intersect(start - face.A, face.B - face.A, face.C - face.A, delta, ref nearest);
            return nearest;
        }

        // Moller-Trumbore segment intersection. Keep the fraction along the camera arm.
        private static void Intersect(Vector3 from, Vector3 ab, Vector3 ac, Vector3 direction, ref float nearest)
        {
            var p = Vector3.Cross(direction, ac);
            var det = Vector3.Dot(ab, p);
            if (MathF.Abs(det) < 0.0001f)
            {
                return;
            }
            var u = Vector3.Dot(from, p) / det;
            if (u < 0 || u > 1)
            {
                return;
            }
            var q = Vector3.Cross(from, ab);
            var v = Vector3.Dot(direction, q) / det;
            var t = Vector3.Dot(ac, q) / det;
            if (v >= 0 && u + v <= 1 && t >= 0 && t < nearest)
            {
                nearest = t;
            }
        }
    }
}

using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Project each light separately. In the light's view, a ray has fixed pixel coordinates
// and travels downwards in height. This works for vertical walls as well as floors.
internal sealed class PartyShadow
{
    internal const float Reach = 5400;
    private readonly ShadowMap _map = new();
    private readonly ShadowAtlas _atlas = new();
    private readonly List<ShadowFace> _faces = [];
    private readonly List<ShadowFace> _projected = [];
    private Vector3[] _points = [];
    private float _strength;

    public void Begin(float lift)
    {
        _faces.Clear();
        _atlas.Clear();
        _strength = 255 * Math.Clamp(1 - lift / 2000, 0, 1);
    }

    // Work relative to the member. The draw call and the GPU's culling both use that origin.
    public void Receive(MeshBatch batch, Vector3 offset, SceneMatrix? rotation)
    {
        var bounds = new CameraSpace.Bounds(new Vector3(-Reach, ShadowMap.Lowest, -Reach), new Vector3(Reach, 2400, Reach));
        for (var i = 0; i < batch.Indices.Length; i += 3)
        {
            var face = ShadowFace.From(batch, i, offset, rotation);
            if (bounds.Overlaps(face.Bounds))
            {
                _faces.Add(face);
            }
        }
    }

    public MeshBatch? Project(IReadOnlyList<MeshBatch> pose, SceneMatrix rotation, Vector3 motion,
        (ShadowLight Main, ShadowLight Other) lights, PartyMarker marker = default)
    {
        if (_strength < 1 || _faces.Count == 0)
        {
            return null;
        }
        Paint(pose, rotation, motion, lights.Main);
        Paint(pose, rotation, motion, lights.Other);
        // Fade in the contact shadow as the last source weakens.
        var contact = ShadowLight.Contact.Opacity - lights.Main.Opacity - lights.Other.Opacity;
        Paint(pose, rotation, motion, new ShadowLight(Vector2.Zero, contact));
        if (marker.Visible) PaintMarker(marker);
        return _atlas.Mesh();
    }

    private void PaintMarker(PartyMarker marker)
    {
        var arrowOnly = false;
        if (marker.Focus is { Room.HasBuildingFloor: true, RaisedEye: { } eye } && eye.Y > marker.Feet.Y + 1600)
        {
            SelectionRing.Draw(marker, eye, _faces, _map, _atlas);
            if (!marker.Local) return;
            arrowOnly = true;
        }
        var projection = marker.Projection();
        _map.Clear();
        marker.Paint(_map, projection, arrowOnly);
        // Indoors the arrow crosses stair risers. Outdoors it should stay on terrain, even beside a gate.
        ProjectSurfaces(projection, marker.Colour, groundOnly: marker.Focus.Room?.HasBuildingFloor != true);
    }

    private void Paint(IReadOnlyList<MeshBatch> pose, SceneMatrix rotation, Vector3 motion, ShadowLight light)
    {
        if (light.Opacity * _strength < 1)
        {
            return;
        }
        var projection = new ShadowProjection(light.Slope);
        _map.Clear();
        for (var i = 0; i < pose.Count; i++)
        {
            var batch = pose[i];
            var count = batch.Vertices.Length / MeshBatch.Stride;
            if (_points.Length < count)
            {
                _points = new Vector3[count];
            }
            for (var j = 0; j < count; j++)
            {
                var v = new Vector3(batch.Vertices.AsSpan(j * MeshBatch.Stride, 3));
                _points[j] = projection.Pixel(ShadowFace.Rotate(v + motion, rotation));
            }
            var indices = batch.Indices;
            for (var j = 0; j < indices.Length; j += 3)
            {
                _map.Cast(new ShadowFace(_points[indices[j]], _points[indices[j + 1]], _points[indices[j + 2]]));
            }
        }
        _map.Soften(_strength * light.Opacity);
        ProjectSurfaces(projection, default);
    }

    private void ProjectSurfaces(ShadowProjection projection, (byte R, byte G, byte B) colour, bool groundOnly = false)
    {
        _projected.Clear();
        foreach (var face in _faces)
        {
            if (groundOnly && face.IsWall(out _)) continue;
            var projected = projection.Project(face);
            _projected.Add(projected);
            _map.Receive(projected, _projected.Count);
        }
        _atlas.Add(_map, _projected, projection, colour);
    }
}

// new: Centre the image on the torso and leave room for the hands and feet as the light moves.
internal readonly struct ShadowProjection(Vector2 slope, float radius = 1150, bool marker = false)
{
    private const float Centre = ShadowMap.Size / 2f;
    private readonly float _origin = marker ? 0 : 850;
    private readonly float _scale = Centre / (marker ? radius : radius + 950 * slope.Length());

    public ShadowFace Project(ShadowFace face) => new(Pixel(face.A), Pixel(face.B), Pixel(face.C));

    public Vector3 Pixel(Vector3 point) => new(
        Centre + (point.X + slope.X * (point.Y - _origin)) * _scale,
        Centre + (point.Z + slope.Y * (point.Y - _origin)) * _scale, point.Y);

    public Vector3 Position(Vector3 pixel, float bias = 6)
    {
        // Bias towards the light so adjoining walls and floors stay joined without depth fighting.
        var height = pixel.Z + bias;
        return new Vector3((pixel.X - Centre) / _scale - slope.X * (height - _origin),
            height, (pixel.Y - Centre) / _scale - slope.Y * (height - _origin));
    }
}

// new: A triangle in member space or in the light's image, where Z stores height.
internal readonly record struct ShadowFace(Vector3 A, Vector3 B, Vector3 C)
{
    public CameraSpace.Bounds Bounds => new(Vector3.Min(A, Vector3.Min(B, C)), Vector3.Max(A, Vector3.Max(B, C)));

    public bool IsWall(out float normalY)
    {
        var normal = Vector3.Cross(B - A, C - A);
        normalY = normal.Y;
        return normalY * normalY < 0.30f * normal.LengthSquared();
    }

    // The horizontal section is shared by the cutaway and body clearance checks.
    public (Vector2 A, Vector2 B)? Slice(float height)
    {
        var delta = Vector3.UnitY * height;
        var (a, b, c) = (A - delta, B - delta, C - delta);
        // Put the lone corner on its side of the plane first.
        if ((a.Y < 0) == (b.Y < 0))
        {
            if ((a.Y < 0) == (c.Y < 0)) return null;
            (a, c) = (c, a);
        }
        else if ((a.Y < 0) == (c.Y < 0)) (a, b) = (b, a);
        return (Crossing(a, b), Crossing(a, c));
    }

    private static Vector2 Crossing(Vector3 a, Vector3 b)
    {
        var p = Vector3.Lerp(a, b, a.Y / (a.Y - b.Y));
        return new Vector2(p.X, p.Z);
    }

    public static ShadowFace From(MeshBatch batch, int start, Vector3 offset, SceneMatrix? rotation)
    {
        Vector3 Point(int i)
        {
            var v = new Vector3(batch.Vertices.AsSpan(batch.Indices[i] * MeshBatch.Stride, 3));
            return offset + (rotation is { } r ? Rotate(v, r) : v);
        }
        return new ShadowFace(Point(start), Point(start + 1), Point(start + 2));
    }

    public static Vector3 Rotate(Vector3 v, SceneMatrix r) => new(
        v.X * r.M11 + v.Y * r.M21 + v.Z * r.M31,
        v.X * r.M12 + v.Y * r.M22 + v.Z * r.M32,
        v.X * r.M13 + v.Y * r.M23 + v.Z * r.M33);
}

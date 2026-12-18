using System.Numerics;

namespace WW.Host.Common;

// new: An indoor selection ring has one footprint even when it crosses
// several treads. Only the parts supported by the current storey get ink.
internal static class SelectionRing
{
    public const float Radius = 610;
    // Clear the next tread and its overhanging lip, below the raised eye.
    public const float Clearance = 980;
    private const float Margin = 64;
    private const float Texel = 24;
    private const int Centre = ShadowMap.Size / 2;
    public const int HalfSize = 30;

    public static void Draw(PartyMarker marker, Vector3 camera, List<ShadowFace> faces, ShadowMap map, ShadowAtlas atlas)
    {
        var radius = Fit(faces);
        var projection = new ShadowProjection(Vector2.Zero, Centre * Texel, marker: true);
        map.Clear();
        map.BeginMarker(marker, projection);
        for (var y = Centre - HalfSize; y < Centre + HalfSize; y++)
        {
            for (var x = Centre - HalfSize; x < Centre + HalfSize; x++)
            {
                var offset = new Vector2(x + 0.5f - Centre, y + 0.5f - Centre) * Texel;
                var alpha = marker.Opacity(PartyMarker.RingWeight(offset, radius));
                if (alpha > 0) map.Mark(x, y, alpha);
            }
        }
        foreach (var face in faces)
        {
            map.Receive(projection.Project(face), 1);
        }
        if (!map.Owner.AsSpan().Contains(1)) return;
        atlas.AddRing(map, marker.Colour, projection, camera - marker.Feet);
    }

    // Measure to the closest point on a wall at torso height. Low
    // risers should carry the ring without changing its size.
    private static float Fit(List<ShadowFace> faces)
    {
        var distance = (Radius + Margin) * (Radius + Margin);
        foreach (var face in faces)
        {
            if (face.Slice(850) is not { } edge) continue;
            var line = edge.B - edge.A;
            var length = line.LengthSquared();
            if (length < 1) continue;
            var t = Math.Clamp(-Vector2.Dot(edge.A, line) / length, 0, 1);
            distance = Math.Min(distance, (edge.A + line * t).LengthSquared());
        }
        return Math.Max(380, MathF.Sqrt(distance) - Margin);
    }
}

using System.Numerics;

namespace WW.Host.Common;

// new: Project a ring onto the same ground as the shadow. The local arrow follows
// the character's heading while the player looks around with the camera.
internal readonly record struct PartyMarker(StrategicFocus Focus, bool Local, Vector3 Feet)
{
    public bool Visible => Focus.Amount > 0.01f;
    public (byte R, byte G, byte B) Colour => Local ? ((byte)255, (byte)210, (byte)92) : ((byte)93, (byte)207, (byte)255);

    // Project from the direction of the raised camera so the visible riser
    // receives the part of the ring between the two treads. Avoid grazing rays
    // for distant companions and for the lower shoulder view.
    public ShadowProjection Projection()
    {
        var slope = Vector2.Zero;
        if (Focus.RaisedEye is { } eye && eye.Y > Feet.Y + 1000)
        {
            var delta = Feet - eye;
            slope = new Vector2(delta.X, delta.Z) / -delta.Y;
            if (slope.LengthSquared() > 1) slope = Vector2.Normalize(slope);
        }
        return new ShadowProjection(slope, radius: 1850, marker: true);
    }

    public void Paint(ShadowMap map, ShadowProjection projection, bool arrowOnly = false)
    {
        map.BeginMarker(this, projection);
        // Keep the soft border free for the neighbouring texels used by the atlas.
        for (var y = 2; y < ShadowMap.Size - 2; y++)
        {
            for (var x = 2; x < ShadowMap.Size - 2; x++)
            {
                var point = projection.Position(new Vector3(x + 0.5f, y + 0.5f, 0), bias: 0);
                var offset = new Vector2(point.X, point.Z);
                var weight = arrowOnly ? 0 : RingWeight(offset, SelectionRing.Radius);
                if (Local)
                {
                    var forward = Vector2.Dot(offset, Focus.Heading);
                    var side = MathF.Abs(offset.X * Focus.Heading.Y - offset.Y * Focus.Heading.X);
                    var tip = Math.Min(1590 - forward - side * 1.25f, forward - 1270 + side * 0.35f);
                    weight = Math.Max(weight, Math.Clamp(tip / 32, 0, 1));
                }
                if (weight > 0)
                {
                    map.Mark(x, y, Opacity(weight));
                }
            }
        }
    }

    public byte Opacity(float weight) => (byte)(weight * Focus.Amount * (Local ? 220 : 195));

    public static float RingWeight(Vector2 offset, float radius) =>
        Math.Clamp((55 - MathF.Abs(offset.Length() - radius)) / 32, 0, 1);

    public bool CanPaint(Vector3 point)
    {
        if (Focus.Room is not { HasBuildingFloor: true } room) return point.Y <= 540;
        var floor = room.FloorAt(new Vector2(Feet.X + point.X, Feet.Z + point.Z));
        return floor.HasValue && Math.Abs(Feet.Y + point.Y - floor.Value) <= StrategicTreads.Step;
    }
}

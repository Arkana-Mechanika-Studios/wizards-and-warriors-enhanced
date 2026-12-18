using System.Numerics;

namespace WW.Host.Common;

// new: Fit the first click to the space available beside scenery.
// The route can then steer and replan towards a fixed point.
internal readonly ref partial struct WalkMap
{
    // Resolve the initial click only. A later obstruction cannot move the goal.
    public Vector3? Destination(Vector3 click, bool allowShift = true)
    {
        if (Support(click, out _) is not { } surfacePoint || Math.Abs(surfacePoint.Y - click.Y) > 48 ||
            (allowShift && Hidden(surfacePoint))) return null;
        if (ClearAt(surfacePoint, out var away, out var exits)) return surfacePoint;
        if (!allowShift) return null;
        if (exits != default)
        {
            var first = Vector3.UnitX * exits.X;
            var second = Vector3.UnitZ * exits.Y;
            if (Math.Abs(exits.Y) < Math.Abs(exits.X)) (first, second) = (second, first);
            return BesideBox(surfacePoint, first) ?? BesideBox(surfacePoint, second);
        }
        // At an inside corner, moving clear of one face can bring the
        // character too close to the other. Bound the total adjustment.
        var at = surfacePoint;
        for (var face = 0; face < 2; face++)
        {
            var distance = away.Length();
            if (distance < 1) return null;
            var shift = Math.Min(WalkSurface.Radius, WalkSurface.TurnRadius + 1 - distance);
            var offset = new Vector3(away.X, 0, away.Y) * (shift / distance);
            var total = (at - surfacePoint) with { Y = 0 };
            if ((total + offset).Length() > WalkSurface.Radius + 0.01f || Shift(at, offset) is not { } moved) return null;
            at = moved;
            if (ClearAt(at, out away, out _)) return at;
        }
        return null;
    }

    // Some tree boxes extend more than a character width past the artwork.
    // Limit the adjustment to one body width on continuous ground.
    private Vector3? BesideBox(Vector3 click, Vector3 offset) =>
        offset.Length() is > 0 and <= 2 * WalkSurface.Radius && Shift(click, offset) is { } at ? Stand(at) : null;

    private Vector3? Shift(Vector3 click, Vector3 offset)
    {
        var steps = (int)MathF.Ceiling(offset.Length() / StrategicRoom.Spacing);
        var at = click;
        for (var i = 1; i <= steps; i++)
        {
            var next = (click + offset * ((float)i / steps)) with { Y = at.Y };
            if (Support(next, out var terrain) is not { } sample || (!terrain && Math.Abs(sample.Y - click.Y) > 48) ||
                Hidden(sample) || CrossesWall(at, sample)) return null;
            at = sample;
        }
        return at;
    }
}

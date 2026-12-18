using System.Numerics;

namespace WW.Host.Common;

// new: Keep the drawing grid small. When the walk changes triangles, check the
// halfway point too. It can hold a short tread, a real gap or a low ceiling.
internal sealed class StrategicTreads
{
    public const float Step = 544;
    public const float Headroom = 1050;
    public const float MaxWallDrop = 2560;
    private const int Size = StrategicRoom.Size;
    private const int Centre = Size / 2;
    private readonly List<Sample>?[] _columns = new List<Sample>?[Size * Size];
    private readonly StrategicTiles _tiles = new();
    private readonly List<Triangle> _faces = [];
    private readonly List<Sample> _middle = [];

    // new: Two points on the same triangle need no probe between them.
    internal readonly record struct Sample(float Height, int Face);

    public void Clear()
    {
        foreach (var column in _columns)
        {
            column?.Clear();
        }
        _faces.Clear();
        _tiles.Clear();
    }

    public void Add(ShadowFace face)
    {
        static int First(float v) => Math.Max(0, Centre + (int)MathF.Ceiling(v / StrategicRoom.Spacing));
        static int Last(float v) => Math.Min(Size - 1, Centre + (int)MathF.Floor(v / StrategicRoom.Spacing));
        var index = _faces.Count;
        var triangle = new Triangle(face);
        _faces.Add(triangle);
        _tiles.Add(face.Bounds, index);
        var (min, max) = face.Bounds;
        for (var z = First(min.Z); z <= Last(max.Z); z++)
        {
            for (var x = First(min.X); x <= Last(max.X); x++)
            {
                if (triangle.TryHeight((x - Centre) * StrategicRoom.Spacing, (z - Centre) * StrategicRoom.Spacing, out var y))
                {
                    (_columns[z * Size + x] ??= []).Add(new Sample(y, index));
                }
            }
        }
    }

    public bool TryStand(int previous, Sample from, int index, out Sample ground, out float roof)
    {
        ground = default;
        roof = StrategicRoom.Radius;
        if (_columns[index] is not { Count: > 0 } column) return false;

        // The game can lift the character on the leading foot before the centre
        // of the body reaches that step. Allow the extra drop only at the start.
        var start = index == previous;
        var best = float.PositiveInfinity;
        foreach (var candidate in column)
        {
            var rise = candidate.Height - from.Height;
            if (Math.Abs(rise) >= best || (start ? rise is < -800 or > Step : Math.Abs(rise) > Step * 2))
            {
                continue;
            }
            var ceiling = CeilingAbove(column, candidate.Height);
            if (ceiling - candidate.Height < Headroom) continue;
            if (!start && from.Face != candidate.Face && !Supported(previous, from, index, candidate)) continue;
            best = Math.Abs(rise);
            ground = candidate;
            roof = ceiling;
        }
        return float.IsFinite(best);
    }

    // An open passage below this tread is a separate storey. Even
    // near the side of a bridge the cutaway must end at the deck.
    public bool HasLowerFloor(int index, float ground)
    {
        if (_columns[index] is not { Count: > 1 } column) return false;
        foreach (var sample in column)
        {
            if (ground - sample.Height is >= Headroom and <= MaxWallDrop + Step &&
                CeilingAbove(column, sample.Height) - sample.Height >= Headroom)
                return true;
        }
        return false;
    }

    // At a shaft opening, the deck can continue beneath a projecting
    // ledge. These samples have room for the floor but not the rider.
    public float? RoofOverLevelFloor(int index, float ground)
    {
        if (_columns[index] is not { Count: > 0 } column) return null;
        foreach (var sample in column)
        {
            if (Math.Abs(sample.Height - ground) > 1) continue;
            return CeilingAbove(column, sample.Height);
        }
        return null;
    }

    private bool Supported(int previous, Sample from, int index, Sample to)
    {
        var mid = (StrategicTiles.Point(previous) + StrategicTiles.Point(index)) * 0.5f;
        if (_tiles.Near(previous) is not { } faces) return false;
        _middle.Clear();
        foreach (var i in faces)
        {
            if (_faces[i].TryHeight(mid.X, mid.Z, out var y))
            {
                _middle.Add(new Sample(y, i));
            }
        }
        foreach (var step in _middle)
        {
            var y = step.Height;
            if (Math.Abs(y - from.Height) <= Step && Math.Abs(y - to.Height) <= Step &&
                CeilingAbove(_middle, y) - y >= Headroom)
            {
                return true;
            }
        }
        return false;
    }

    // Reject the underside of a platform when its top is just above it.
    private static float CeilingAbove(List<Sample> column, float ground)
    {
        var roof = StrategicRoom.Radius;
        foreach (var sample in column)
        {
            if (sample.Height > ground + 64)
            {
                roof = Math.Min(roof, sample.Height);
            }
        }
        return roof;
    }

    // new: Share the same height calculation between the grid and the short probes.
    private readonly struct Triangle(ShadowFace face)
    {
        private readonly Vector3 _a = face.A;
        private readonly Vector3 _ab = face.B - face.A;
        private readonly Vector3 _ac = face.C - face.A;
        private readonly float _inverse = -1 / Vector3.Cross(face.B - face.A, face.C - face.A).Y;

        public bool TryHeight(float x, float z, out float height)
        {
            var dx = x - _a.X;
            var dz = z - _a.Z;
            var u = (dx * _ac.Z - dz * _ac.X) * _inverse;
            var v = (dz * _ab.X - dx * _ab.Z) * _inverse;
            height = _a.Y + _ab.Y * u + _ac.Y * v;
            return u >= -0.0001f && v >= -0.0001f && u + v <= 1.0001f;
        }
    }
}

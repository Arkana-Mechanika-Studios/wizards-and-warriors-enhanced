using System.Numerics;

namespace WW.Host.Common;

// new: Keep the first surface below the pose at each sample. A wall hides the floor behind
// it, a ceiling above the head gets no shadow, and an empty gap stays empty.
internal sealed class ShadowMap
{
    public const int Size = 96;
    public const float Lowest = -2000;
    private const int Pixels = Size * Size;
    private readonly float[] _caster = new float[Pixels];
    private readonly float[] _rowHeight = new float[Pixels];
    private readonly int[] _rowWeight = new int[Pixels];
    private readonly float[] _surface = new float[Pixels];
    private PartyMarker _marker;
    private ShadowProjection _projection;
    private Vector2 _first, _last;
    public int[] Owner { get; } = new int[Pixels];
    public byte[] Alpha { get; } = new byte[Pixels];
    public bool HasMarker => _marker.Visible;

    public void Clear()
    {
        _marker = default;
        Array.Fill(_caster, float.NegativeInfinity);
        Array.Fill(_surface, float.NegativeInfinity);
        Array.Clear(Owner);
        Array.Clear(Alpha);
    }

    public void Cast(ShadowFace face) => Rasterize(face, 0);
    public void Receive(ShadowFace face, int id) => Rasterize(face, id);

    public void BeginMarker(PartyMarker marker, ShadowProjection projection)
    {
        _marker = marker;
        _projection = projection;
        _first = new Vector2(Size);
        _last = Vector2.Zero;
    }

    public void Mark(int x, int y, byte alpha)
    {
        var i = y * Size + x;
        _caster[i] = float.PositiveInfinity;
        Alpha[i] = alpha;
        var cell = new Vector2(x, y);
        _first = Vector2.Min(_first, cell);
        _last = Vector2.Max(_last, cell);
    }

    public bool OverlapsMarker(CameraSpace.Bounds box) =>
        box.Min.X < _last.X + 1 && box.Max.X >= _first.X &&
        box.Min.Y < _last.Y + 1 && box.Max.Y >= _first.Y;

    public bool CanMarkEdge(int i, Vector3 point) =>
        Alpha[i] != 0 && point.Z >= Lowest && point.Z >= _surface[i] - StrategicTreads.Step &&
        _marker.CanPaint(_projection.Position(point, bias: 0));

    private void Rasterize(ShadowFace face, int id)
    {
        var box = face.Bounds;
        var left = Math.Max(0, (int)MathF.Ceiling(box.Min.X - 0.5f));
        var top = Math.Max(0, (int)MathF.Ceiling(box.Min.Y - 0.5f));
        var right = Math.Min(Size - 1, (int)MathF.Floor(box.Max.X - 0.5f));
        var bottom = Math.Min(Size - 1, (int)MathF.Floor(box.Max.Y - 0.5f));
        if (right < left || bottom < top)
        {
            return;
        }

        var ab = face.B - face.A;
        var ac = face.C - face.A;
        var area = ab.X * ac.Y - ab.Y * ac.X;
        if (Math.Abs(area) < 0.0001f)
        {
            return;
        }
        var inverse = 1 / area;
        for (var y = top; y <= bottom; y++)
        {
            var dy = y + 0.5f - face.A.Y;
            for (var x = left; x <= right; x++)
            {
                var i = y * Size + x;
                if (id != 0 && Alpha[i] == 0)
                {
                    continue;
                }
                var dx = x + 0.5f - face.A.X;
                var u = (dx * ac.Y - dy * ac.X) * inverse;
                var v = (dy * ab.X - dx * ab.Y) * inverse;
                if (u < -0.00001f || v < -0.00001f || u + v > 1.00001f)
                {
                    continue;
                }
                var height = face.A.Z + u * ab.Z + v * ac.Z;
                if (id == 0)
                {
                    _caster[i] = Math.Max(_caster[i], height);
                }
                else if (height <= _caster[i] && height > _surface[i] && height >= Lowest)
                {
                    if (_marker.Visible && !_marker.CanPaint(_projection.Position(new Vector3(x + 0.5f, y + 0.5f, height), bias: 0)))
                    {
                        continue;
                    }
                    _surface[i] = height;
                    Owner[i] = id;
                }
            }
        }
    }

    // Carry a caster height into the soft fringe too, so it obeys the same wall test.
    public void Soften(float strength)
    {
        ReadOnlySpan<int> weights = [1, 4, 6, 4, 1];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 2; x < Size - 2; x++)
            {
                var i = y * Size + x;
                var height = float.NegativeInfinity;
                var weight = 0;
                for (var k = -2; k <= 2; k++)
                {
                    if (_caster[i + k] > float.NegativeInfinity)
                    {
                        height = Math.Max(height, _caster[i + k]);
                        weight += weights[k + 2];
                    }
                }
                _rowHeight[i] = height;
                _rowWeight[i] = weight;
            }
        }
        for (var y = 2; y < Size - 2; y++)
        {
            for (var x = 2; x < Size - 2; x++)
            {
                var i = y * Size + x;
                var weight = 0;
                for (var k = -2; k <= 2; k++)
                {
                    var j = i + k * Size;
                    _caster[i] = Math.Max(_caster[i], _rowHeight[j]);
                    weight += weights[k + 2] * _rowWeight[j];
                }
                Alpha[i] = (byte)(strength * weight / 256);
            }
        }
    }
}

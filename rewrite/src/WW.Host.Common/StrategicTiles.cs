using System.Numerics;

namespace WW.Host.Common;

// new: Restrict short probes between floor samples to the faces in that part of the room.
internal sealed class StrategicTiles(int scale = 1, int extent = 1)
{
    private const int Size = StrategicRoom.Size;
    private const float Spacing = StrategicRoom.Spacing;
    private const int Tile = 4;
    private const int Width = Size / Tile;
    private readonly List<int>?[] _nearby = new List<int>?[Width * Width * extent * extent];
    private int Side => Width * extent;

    public void Clear()
    {
        foreach (var tile in _nearby)
        {
            tile?.Clear();
        }
    }

    public void Add(CameraSpace.Bounds bounds, int face, float padding = Spacing)
    {
        // Include one sample on either side for steps across a tile boundary.
        var (min, max) = bounds;
        var left = Math.Max(0, Index(min.X - padding));
        var right = Math.Min(Side - 1, Index(max.X + padding));
        var first = Math.Max(0, Index(min.Z - padding));
        var last = Math.Min(Side - 1, Index(max.Z + padding));
        for (var z = first; z <= last; z++)
        {
            for (var x = left; x <= right; x++)
            {
                (_nearby[z * Side + x] ??= []).Add(face);
            }
        }
    }

    private int Index(float offset) => (int)MathF.Floor((offset / (Spacing * scale) + Size * extent / 2) / Tile);

    public List<int>? Near(Vector3 point)
    {
        var x = Index(point.X);
        var z = Index(point.Z);
        return (uint)x < Side && (uint)z < Side ? _nearby[z * Side + x] : null;
    }

    public List<int>? Near(int cell) => _nearby[cell / Size / Tile * Width + cell % Size / Tile];

    public static Vector3 Point(int cell, float y = 0) =>
        new((cell % Size - Size / 2) * Spacing, y, (cell / Size - Size / 2) * Spacing);
}

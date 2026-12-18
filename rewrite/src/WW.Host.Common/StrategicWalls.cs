using System.Numerics;

namespace WW.Host.Common;

// new: A thin divider can separate two flights even if their steps are level.
// Check the short walk between samples as well as the view from the character.
internal sealed class StrategicWalls
{
    private readonly StrategicTiles _tiles = new();
    private readonly List<(ShadowFace Face, CameraSpace.Bounds Box)> _faces = [];

    public void Clear()
    {
        _faces.Clear();
        _tiles.Clear();
    }

    public void Add(ShadowFace face)
    {
        var box = face.Bounds;
        _tiles.Add(box, _faces.Count);
        _faces.Add((face, box));
    }

    public bool Separates(int from, int to, float ground)
    {
        if (_tiles.Near(from) is not { Count: > 0 } faces) return false;

        var height = ground + 850;
        var start = StrategicTiles.Point(from, height);
        var end = StrategicTiles.Point(to, height);
        var segment = new CameraSpace.Bounds(Vector3.Min(start, end), Vector3.Max(start, end));
        foreach (var index in faces)
        {
            var (face, box) = _faces[index];
            if (box.Overlaps(segment) && CameraSpace.Segment.Crosses(start, end - start, face))
            {
                return true;
            }
        }
        return false;
    }

    public void Clip(StrategicRoom room)
    {
        foreach (var (face, _) in _faces)
        {
            room.Wall(face);
        }
    }
}

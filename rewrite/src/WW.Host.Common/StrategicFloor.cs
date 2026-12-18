using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;
using Sample = WW.Host.Common.StrategicTreads.Sample;

namespace WW.Host.Common;

// new: Sample the surfaces above each point, then follow the floor under the member
// outwards one step at a time. Only one storey at any point belongs to this view.
internal sealed class StrategicFloor
{
    private const int Size = StrategicRoom.Size;
    private const int Centre = Size / 2;
    private readonly StrategicTreads _treads = new();
    private readonly StrategicWalls _walls = new();
    private readonly Queue<(int Cell, Sample Tread, int Distance)> _frontier = new();
    private readonly HashSet<(int Cell, int Height)> _crossings = [];
    private readonly uint[] _edges = new uint[Size * Size];
    private readonly uint[] _columns = new uint[Size * Size];
    private readonly int[] _distance = new int[Size * Size];

    public void Clear()
    {
        _treads.Clear();
        _walls.Clear();
        _frontier.Clear();
        _crossings.Clear();
    }

    // CameraSpace supplies moving geometry in its current pose, relative to the original eye.
    public void Collect(MeshBatch batch, Vector3 offset, SceneMatrix? rotation)
    {
        for (var i = 0; i < batch.Indices.Length; i += 3)
        {
            var face = ShadowFace.From(batch, i, offset, rotation);
            if (!face.Bounds.Near(Vector3.Zero, StrategicRoom.Radius))
            {
                continue;
            }
            if (face.IsWall(out var normalY))
            {
                _walls.Add(face);
            }
            else if (Math.Abs(normalY) > 0.01f)
            {
                _treads.Add(face);
            }
        }
    }

    public StrategicRoom Build(Vector3 eye, float feet, float ceiling)
    {
        var room = new StrategicRoom(eye, ceiling);
        Array.Clear(_columns);
        var centre = Centre * Size + Centre;
        // A jump or an open shaft can leave the feet unsupported. Keep the last-resort
        // horizontal slice for that frame instead of cutting away the whole scene.
        if (Visit(room, centre, centre, new Sample(feet - eye.Y, -1), 0))
        {
            while (_frontier.TryDequeue(out var step))
            {
                var (i, tread, distance) = step;
                if (i % Size > 0) Visit(room, i, i - 1, tread, distance + 1);
                if (i % Size < Size - 1) Visit(room, i, i + 1, tread, distance + 1);
                if (i >= Size) Visit(room, i, i - Size, tread, distance + 1);
                if (i < Size * (Size - 1)) Visit(room, i, i + Size, tread, distance + 1);
            }
            IncludeEdges(room);
            room.SetColumns(new StrategicColumns(_edges, _columns));
        }
        else
        {
            room.Flat();
        }
        _walls.Clip(room);
        room.ShadeCorners();
        return room;
    }

    // A diagonal wall can share a cell with a much more distant flight overhead.
    // Give that edge to the nearer route. Only extend from the original samples.
    private void IncludeEdges(StrategicRoom room)
    {
        var columns = _columns;
        for (var i = 0; i < columns.Length; i++)
        {
            var nearest = i;
            if (i % Size > 0) nearest = Nearer(columns, nearest, i - 1);
            if (i % Size < Size - 1) nearest = Nearer(columns, nearest, i + 1);
            if (i >= Size) nearest = Nearer(columns, nearest, i - Size);
            if (i < Size * (Size - 1)) nearest = Nearer(columns, nearest, i + Size);
            var column = columns[nearest];
            _edges[i] = column;
            if (column == 0) continue;
            var ground = StrategicRoom.Ground(column);
            // A borrowed edge must not carry a bridge beyond its footprint.
            if (nearest == i && _treads.HasLowerFloor(i, ground))
                _edges[i] = StrategicRoom.MarkStacked(column);
            if (columns[i] != 0) continue;
            if (_treads.RoofOverLevelFloor(i, ground).HasValue) _frontier.Enqueue((i, new Sample(ground, -1), 0));
        }
        IncludeLedges(room);
    }

    // Follow at most one body width of real, level deck under a low lip.
    // Keep these short columns out of the walkable flood above.
    private void IncludeLedges(StrategicRoom room)
    {
        while (_frontier.TryDequeue(out var step))
        {
            var (i, tread, distance) = step;
            if (i % Size > 0) Extend(i - 1, tread, distance);
            if (i % Size < Size - 1) Extend(i + 1, tread, distance);
            if (i >= Size) Extend(i - Size, tread, distance);
            if (i < Size * (Size - 1)) Extend(i + Size, tread, distance);
        }

        void Extend(int cell, Sample tread, int distance)
        {
            if (_edges[cell] != 0 || _treads.RoofOverLevelFloor(cell, tread.Height) is not float roof) return;
            // Around a post, retain only the foot of the wall. A shaft
            // ledge can extend farther where the deck runs under the lip.
            var lip = roof - tread.Height < StrategicTreads.Headroom;
            if (!lip && distance >= 2) return;
            _edges[cell] = room.EncodeColumn(tread.Height, lip ? roof : tread.Height + StrategicTreads.Step);
            if (distance < 3) _frontier.Enqueue((cell, tread, distance + 1));
        }
    }

    private int Nearer(uint[] columns, int current, int neighbour)
    {
        if (columns[neighbour] == 0) return current;
        if (columns[current] == 0) return neighbour;
        if (_distance[current] <= _distance[neighbour] + 1) return current;
        var rise = StrategicRoom.Ground(columns[current]) - StrategicRoom.Ground(columns[neighbour]);
        return Math.Abs(rise) < StrategicTreads.Headroom ? current : neighbour;
    }

    private bool Visit(StrategicRoom room, int previous, int index, Sample from, int distance)
    {
        var visible = _columns[index];
        if (visible != 0 && Math.Abs(StrategicRoom.Ground(visible) - from.Height) <= StrategicTreads.Step)
        {
            return false;
        }
        if (!_treads.TryStand(previous, from, index, out var ground, out var roof) ||
            (previous != index && _walls.Separates(previous, index, Math.Max(from.Height, ground.Height))))
        {
            return false;
        }
        // Breadth first traversal gives the shortest route the visible column.
        // Follow a return flight across it too, without replacing the nearer floor.
        var height = (int)MathF.Round(ground.Height);
        if (visible == 0)
        {
            _distance[index] = distance;
            _columns[index] = room.EncodeColumn(ground.Height, roof);
        }
        else if (!_crossings.Add((index, height)))
        {
            return false;
        }
        _frontier.Enqueue((index, ground, distance));
        return true;
    }
}

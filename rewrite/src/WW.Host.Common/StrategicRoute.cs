using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: A small A* search around a blocked line. Use the same floor and body
// checks for every edge, including diagonal steps and shortcuts after a turn.
internal sealed class StrategicRoute
{
    private const float Spacing = 512;
    private const float DetourAllowance = 3200;
    private const int SearchBudget = 160;
    private readonly PriorityQueue<Cell, float> _open = new();
    private readonly Dictionary<Cell, Node> _nodes = [];
    private readonly Stack<Vector3> _path = new();
    private float? _landing;
    private Vector3 _lastSearch;
    private int _replans;

    // new: Two flights can cross at the same map coordinates. Round only
    // the height in the search key.
    private readonly record struct Cell(int X, int Z, int Level);
    // new: Each step and turn uses the actual height of the tread.
    private readonly record struct Node(Vector3 Point, Cell Parent, float Cost, bool Closed = false);

    public WalkSurface Surface { get; } = new();
    public Vector3 Destination { get; private set; }
    public Vector3 Next => _path.Peek();
    public bool Turning => _path.Count > 1;
    public bool AtTurn(Vector3 feet) => Turning && Math.Abs(feet.Y - Next.Y) <= WalkSurface.StairReach &&
        Vector3.DistanceSquared(feet with { Y = Next.Y }, Next) <= 200 * 200;

    public bool Plan(StrategicRoom? room, SceneWater water, Vector3 goal, bool exact = false)
    {
        _path.Clear();
        _replans = 0;
        return Check(room, water, goal, exact);
    }

    // Rebuild the surface from the latest picture before each check. Advance
    // only when the next leg is clear from the character's actual position.
    public bool Check(StrategicRoom? room, SceneWater water, Vector3 goal, bool exact = false)
    {
        if ((room is { HasBuildingFloor: false } && _path.Count == 0) || !float.IsFinite(Vector3.DistanceSquared(Surface.Origin, goal)) ||
            Surface.Floor(Vector3.Zero, out _, descending: _path.Count > 0 && room is null, onStairs: room is not null) is not float y) return false;
        var here = Surface.Origin + Vector3.UnitY * y;
        if (_path.Count > 0)
        {
            var map = new WalkMap(Surface, room, water, landing: _landing);
            if (KeepPath(map, here)) return true;
            // A long route may encounter more than one obstruction. Replan
            // again only after meaningful progress, never in a tight loop.
            var travel = here - _lastSearch;
            if (_replans >= 3 || (_replans > 0 && travel.X * travel.X + travel.Z * travel.Z < Spacing * Spacing)) return false;
            _lastSearch = here;
            _replans++;
            _path.Clear();
        }
        if (Vector3.DistanceSquared(here, goal) > WalkSurface.Limit * WalkSurface.Limit) return false;
        // Prefer walking around the foot of a staircase on the same
        // landing. Cutting across it can lift the character several treads.
        _landing = room is not null && Math.Abs(here.Y - goal.Y) <= 48 ? here.Y : null;
        if (Find(room, water, here, goal, exact)) return true;
        if (!_landing.HasValue) return false;
        _landing = null;
        return Find(room, water, here, goal, exact);
    }

    private bool Find(StrategicRoom? room, SceneWater water, Vector3 here, Vector3 goal, bool exact)
    {
        var map = new WalkMap(Surface, room, water, landing: _landing);
        if (map.Destination(goal, allowShift: !exact && _replans == 0) is not { } end) return false;
        Destination = end;
        if (map.Clear(here, end))
        {
            _path.Push(end);
            return true;
        }
        // Leave extra room for inertia when rounding a corner. Rechecks use
        // normal body clearance so a little drift need not cancel the walk.
        var turns = new WalkMap(Surface, room, water, WalkSurface.TurnRadius, _landing);
        var longWalk = room is null && Vector3.DistanceSquared(here, end) > 12000 * 12000;
        if (turns.Stand(end) is not null && Search(turns, here, end, longWalk ? Spacing * 2 : Spacing)) return true;
        return Search(map, here, end, Spacing);
    }

    private bool KeepPath(WalkMap map, Vector3 here)
    {
        if (!AtTurn(here)) return map.Clear(here, Next);
        var bend = _path.Pop();
        if (map.Clear(here, Next)) return true;
        // Reaching the edge of the turn radius does not mean we are past
        // the corner yet. Finish the approach before discarding the bend.
        _path.Push(bend);
        return Vector3.DistanceSquared(here with { Y = bend.Y }, bend) > 64 * 64 && map.Clear(here, bend);
    }

    private bool Search(WalkMap map, Vector3 here, Vector3 goal, float spacing)
    {
        _open.Clear();
        _nodes.Clear();
        _nodes.Add(default, new Node(here, default, 0));
        _open.Enqueue(default, 0);
        var distance = Vector3.Distance(here, goal);
        var stairs = Math.Abs(goal.Y - here.Y) > WalkSurface.Step;
        var budget = stairs || distance > 10000 ? SearchBudget * 3 : SearchBudget;
        var maxTravel = Math.Max(6400, distance) + (stairs ? 3 : 1) * DetourAllowance;
        while (budget > 0 && _open.TryDequeue(out var key, out _))
        {
            var node = _nodes[key];
            if (node.Closed) continue;
            _nodes[key] = node with { Closed = true };
            budget--;
            // Avoid retracing a long blocked line at every node. The
            // completed route is still simplified against the full geometry.
            if (key != default && Vector3.DistanceSquared(node.Point, goal) < 6400 * 6400 && map.Clear(node.Point, goal))
            {
                BuildPath(map, key, goal);
                return true;
            }
            for (var z = -1; z <= 1; z++)
            {
                for (var x = -1; x <= 1; x++)
                {
                    if (x == 0 && z == 0) continue;
                    var at = node.Point + new Vector3(x * spacing, 0, z * spacing);
                    if (map.Traverse(node.Point, at) is not { } point) continue;
                    var level = (int)MathF.Round((point.Y - here.Y) / WalkSurface.Step);
                    var next = new Cell(key.X + x, key.Z + z, level);
                    var cost = node.Cost + Vector3.Distance(node.Point, point);
                    if (_nodes.TryGetValue(next, out var old) && (old.Closed || old.Cost <= cost)) continue;
                    var estimate = cost + Vector3.Distance(point, goal);
                    if (estimate > maxTravel) continue;
                    _nodes[next] = new Node(point, key, cost);
                    _open.Enqueue(next, estimate);
                }
            }
        }
        return false;
    }

    // Walk the parent chain backwards. Keep only the bends that are needed.
    private void BuildPath(WalkMap map, Cell key, Vector3 goal)
    {
        _path.Push(goal);
        while (key != default)
        {
            var node = _nodes[key];
            if (!map.Clear(_nodes[node.Parent].Point, Next)) _path.Push(node.Point);
            key = node.Parent;
        }
    }
}

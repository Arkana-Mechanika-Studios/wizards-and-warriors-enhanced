using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;
using MoveFlags = WW.Core.Physics.MoveFlags;

namespace WW.Core.Walking;

/// <summary>Bits of a creature's exclusion mask: what the path finder must not use for it.</summary>
// orig: GetMonsterPathExclBits_ (monster.c); the bits as AStar_ (pathai.c) and the routines reaching a nav point read them
[Flags]
public enum PathExclusion
{
    /// <summary>Nothing shut out.</summary>
    None = 0,
    /// <summary>Normal nav points are shut out.</summary>
    NormalPoints = 1,
    /// <summary>The other kind of nav point is shut out.</summary>
    AltKindPoints = 2,
    /// <summary>It flies or swims: nav points keep their own height.</summary>
    Airborne = 4,
    /// <summary>A flier without a target: measured like a walker again.</summary>
    FreeFlier = 8,
}

/// <summary>
/// Where a creature walks next: the wander to a new goal, the choice of the point to walk to (<see cref="PathToTarget"/>), and the route along the nav points to it.
/// The named steps are virtual: the oracle test compares each at its own boundary.
/// </summary>
// new: holds MonsterAIPathToTarget_, MonsterAICheckLOC_, and the route half of pathai.c; navPnt, navPntCnt and gPathExclBits are fields here; tests: WorldMoveOracleTests
public partial class PathFinder(ObjectWorld world, IWalkSeams seams, GameRandom random, NavTables nav, PathAvoidance avoidance)
{
    private const float GiveUpDistance = 16384.0f;
    private const float WanderRadius = 1024.0f;
    private const float NearGoal = 12288.0f;
    private const float NavReach = 1536.0f;
    private const float NextReached = 32.0f;
    private const float WanderWidth = 512.0f;
    private const float WanderLimit = 18432.0f;
    private const float NearestRange = 131072.0f;
    private const int StuckWaitMs = 5000;
    private const int LevelTolerance = 768;
    private const int WalkerHeight = 1024;
    private const float WalkerWidth = 384.0f;
    private const int WanderSpread = 1024;
    private const int WanderShift = 512;
    private const float SlackForFlagged = -768.0f;
    private const byte PassUp = 0x20;
    private const byte PassSwim = 0x08;
    private const byte PassClimb = 0x10;
    private const float GroundLift = 128.0f;
    private const float LinkSearchLimit = 1000000.0f;
    private const int OpenRow = 16;

    /// <summary>The frame's facts, set before the walking runs.</summary>
    public WalkFrame Frame { get; set; }

    /// <summary>The nav point a creature's NPC record names (the conversation it is in), or -1; set by the caller for the mover.</summary>
    public Func<int, int> TalkingTo { get; set; } = _ => 0;

    private NavTable _table = new(new NavNode[1]);
    private PathExclusion _exclusion;

    /// <summary>Which ground the creature must avoid.</summary>
    // orig: GetMonsterPathExclBits_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public PathExclusion ExclusionOf(int slot)
    {
        var c = Creature(slot);
        var flying = (c.Flags & MoveFlags.Hover) != 0;
        var swimming = (c.Flags & MoveFlags.HeadUnder) != 0;
        var medium = flying ? swimming ? 3 : 1 : swimming ? 2 : 0;
        var exclusion = PathExclusion.None;
        if (medium != 0)
        {
            exclusion = PathExclusion.Airborne;
            if (medium == 1)
            {
                if (c.Target == -1 || (c.AiFlags & CreatureFlags.Fleeing) != 0)
                {
                    exclusion |= PathExclusion.FreeFlier;
                }
                if ((c.AiFlags & CreatureFlags.BigFlier) != 0)
                {
                    exclusion |= PathExclusion.FreeFlier;
                }
            }
        }
        if (slot >= Characters.Party.Size && c.Type is { } type)
        {
            if ((type.KindFlags & 8) != 0)
            {
                if ((type.KindFlags & 0x20) == 0)
                {
                    return exclusion | PathExclusion.NormalPoints;
                }
            }
            else if ((type.KindFlags & 0x20) == 0)
            {
                return exclusion | PathExclusion.AltKindPoints;
            }
        }
        return exclusion;
    }

    /// <summary>The wander: a creature with nothing to chase, nearly at its goal, picks a new random one.</summary>
    // orig: MonsterAICheckLOC_ (monster.c), FindRNDNavDest_ (pathai.c), FindRNDTerrNavDest_ (pathai.c)
    // as the original behaves and the original; tests: WorldMoveOracleTests
    // C: the goal is measured at the creature's height (or the cruise height of a flier, chopped from the x87 sum) and starts from the old goal; the path record is cleared only when near it
    public virtual void Wander(int slot)
    {
        if (!Frame.HereIsAuthority)
        {
            return;
        }
        var c = Creature(slot);
        if (c.Target != -1 && (c.AiFlags & CreatureFlags.Fleeing) == 0)
        {
            return;
        }
        if ((c.AiFlags & CreatureFlags.Npc) != 0)
        {
            return;
        }
        if (c.Type is { } type && ((type.KindFlags & 0x02) != 0 || (type.KindFlags & 0x40) != 0 || (type.KindFlags & 0x80) != 0 || (type.KindFlags2 & 1) != 0))
        {
            return;
        }
        var obj = Object(slot);
        var goal = c.WalkGoal;
        var flying = (c.Flags & MoveFlags.Hover) != 0;
        var swimming = (c.Flags & MoveFlags.HeadUnder) != 0;
        if (!flying && !swimming)
        {
            goal = goal with { Y = obj.CollisionBase.Y };
        }
        else if (flying && !swimming)
        {
            var altitude = c.Type is { } t && t.CruiseHeight > 0 ? t.CruiseHeight : CreatureWalker.DefaultCruise;
            goal = seams.Ground.AdjustBase(goal, X87.Chop((double)altitude + obj.ModelLift));
            if (goal.Y < c.WalkGoal.Y)
            {
                goal = goal with { Y = c.WalkGoal.Y };
            }
            if (goal.Y > obj.CollisionBase.Y)
            {
                goal = goal with { Y = obj.CollisionBase.Y };
            }
        }
        if (PartyOrders.Distance(obj.CollisionBase, goal) >= WanderRadius)
        {
            return;
        }
        _exclusion = ExclusionOf(slot);
        var found = false;
        var area = seams.AreaAt(obj.CollisionBase);
        if (area != -1)
        {
            found = RandomInteriorGoal(obj.CollisionBase, ref goal, area);
        }
        if (!found && nav.Terrain is { } terrain && terrain.Count > 0)
        {
            found = RandomTerrainGoal(obj.CollisionBase, ref goal, terrain);
        }
        if (found)
        {
            c.WalkGoal = goal;
        }
        c.PathCost = 0;
        Array.Clear(c.PathState);
        seams.PathDropped(slot);
    }

    private bool RandomInteriorGoal(Vec3 from, ref Vec3 goal, int area)
    {
        if (!nav.Areas.TryGetValue(area, out var table))
        {
            return false;
        }
        _table = table;
        var point = seams.NavPointAt(area, from);
        return point != 0 && TakeWander(point, ref goal);
    }

    private bool RandomTerrainGoal(Vec3 from, ref Vec3 goal, NavTable terrain)
    {
        _table = terrain;
        var point = ClosestTerrainPoint(from);
        return point != 0 && TakeWander(point, ref goal);
    }

    private bool TakeWander(int point, ref Vec3 goal)
    {
        var end = TraceWander(point, WanderWidth);
        if (end == 0)
        {
            return false;
        }
        goal = _table.Nodes[end].Position;
        return true;
    }

    // orig: TraceRNDNavDest_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the walk ends when no neighbour is left or when the distance from the previous point adds up past 18432
    private int TraceWander(int start, float width)
    {
        var nodes = _table.Nodes;
        ClearSearch();
        var startInWater = (nodes[start].Flags & NavFlags.Water) != 0;
        if ((nodes[start].Flags & NavFlags.Blocked) != 0)
        {
            return 0;
        }
        var total = 0f;
        nodes[start].Flags |= NavFlags.Closed;
        var cur = start;
        Span<int> candidates = stackalloc int[NavNode.LinkCount + 1];
        int count;
        do
        {
            var prev = cur;
            count = 0;
            for (var i = 0; i < NavNode.LinkCount; i++)
            {
                int nb = nodes[cur].Links[i];
                if (nb == 0)
                {
                    break;
                }
                var flags = nodes[nb].Flags;
                if ((flags & (NavFlags.Blocked | NavFlags.NoRoute | NavFlags.NoWander)) != 0 || !KindAllowed(flags) || ((flags & NavFlags.Water) != 0 && !startInWater) || !WideEnough(nb, width) || (flags & NavFlags.Closed) != 0)
                {
                    continue;
                }
                nodes[nb].Flags |= NavFlags.Closed;
                candidates[++count] = nb;
            }
            if (count > 0)
            {
                cur = candidates[random.Next(count) + 1];
                total = (float)(Dist(prev, cur) + total);
                if (total > WanderLimit)
                {
                    return cur;
                }
            }
        }
        while (count > 0);
        return cur;
    }

    private bool WideEnough(int point, float width)
    {
        var radius = _table.Nodes[point].Radius;
        return radius == 0f || !(radius < width);
    }

    private bool KindAllowed(NavFlags flags) =>
        (flags & NavFlags.AltKind) != 0 ? (_exclusion & PathExclusion.AltKindPoints) == 0 : (_exclusion & PathExclusion.NormalPoints) == 0;

    /// <summary>The point the creature walks to: the goal when it has no target, the spot by the target otherwise; the path finder picks the way.</summary>
    // orig: MonsterAIPathToTarget_ (monster.c), SetTargetRadiusDest_ (monster.c)
    // as the original behaves and the original; tests: WorldMoveOracleTests
    public virtual void PathToTarget(int slot, int other, int target)
    {
        var c = Creature(slot);
        var obj = Object(slot);
        if ((c.AiFlags & CreatureFlags.Npc) != 0 && TalkingTo(slot) == -1)
        {
            target = -1;
        }
        if ((c.AiFlags & CreatureFlags.Fleeing) != 0)
        {
            target = -1;
        }
        if (target == -1)
        {
            c.PathGoal = c.WalkGoal;
            c.GoalRadius = 0f;
        }
        else
        {
            if (!SetRadiusSpot(c, Creature(other), Object(target)))
            {
                c.SteerPoint = obj.CollisionBase;
                return;
            }
            c.PathGoal = c.RadiusDest;
            c.GoalRadius = Object(target).ModelRadius;
        }
        if (FindWay(obj, c, ExclusionOf(slot)) == 0)
        {
            var straight = c.Way with { Y = obj.CollisionBase.Y };
            c.PathCost = 500;
            if (PartyOrders.Distance(obj.CollisionBase, straight) > GiveUpDistance)
            {
                c.Target = -1;
                c.TargetFlag = 0;
                c.WalkGoal = obj.CollisionBase;
                Array.Clear(c.PathState);
                seams.PathDropped(slot);
            }
        }
        if (slot == Frame.SteeredMember && Frame.SteeredHasOrder && PartyOrders.Distance(c.Way, c.PathGoal) > 256.0f)
        {
            c.Way = c.PathGoal;
        }
        c.SteerPoint = c.Way;
    }

    private bool SetRadiusSpot(Creature c, Creature other, WorldObject target)
    {
        if ((other.AiFlags & CreatureFlags.LostSight) == 0)
        {
            return false;
        }
        c.RadiusDest = target.CollisionBase;
        if ((c.Flags & MoveFlags.Hover) != 0)
        {
            c.RadiusDest = c.RadiusDest with { Y = (float)((double)target.ModelLift + -GroundLift + c.RadiusDest.Y) };   // C: SetTargetRadiusDest_ adds the height last
        }
        return true;
    }

    /// <summary>Sets the frame for a direct call (a built state): the frame the boundary record gave.</summary>
    // new: the test's built PathAI_ states; the game always arrives through the walk
    public void BuiltEntry() => _exclusion = PathExclusion.None;

    /// <summary>The way to <c>path.PathGoal</c>: terrain to terrain, inside one interior, or across (a seam). 0: no way known.</summary>
    // orig: PathAI_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    public virtual int FindWay(WorldObject mover, Creature path, PathExclusion exclusion)
    {
        _exclusion = exclusion;
        path.PathState[4] = 0;
        var moverArea = seams.AreaAt(mover.CollisionBase);
        var goalArea = seams.AreaAt(path.PathGoal);
        if (moverArea == goalArea)
        {
            if (goalArea == -1)
            {
                var result = TerrainToTerrain(mover, path);
                if (result == 0)
                {
                    path.Way = path.PathGoal;
                }
                return result;
            }
            var inside = Inside(mover, path, goalArea);
            if (inside == 2)
            {
                inside = StepAround(mover, path, goalArea);
            }
            else if (inside == 0)
            {
                path.Way = path.PathGoal;
            }
            return inside;
        }
        return moverArea == -1 ? OpenToInterior(mover, path, goalArea) : InteriorToElsewhere(mover, path, moverArea, goalArea);
    }

    // the links of a place: the nav point here, the one on the far side, and the room the link leads to
    // orig: FindBspLinkNav_ (pathai.c), FindTerrLinkNav_ (pathai.c); the three words they return through out
    private readonly record struct NavLink(int Here, int There, int NextRoom);

    // orig: FindBspLinkNav_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the first link strictly nearer than 1000000.0 wins; towards the open it is the nearest to the goal, towards another room the nearest to the mover
    private NavLink FindRoomLink(int room, int goalArea, WorldObject mover, Creature path)
    {
        var links = nav.Links;
        var next = links.NextRoom(Frame.Spoke, room, goalArea == -1 ? OpenRow : goalArea);
        var best = LinkSearchLimit;
        int here = 0, there = 0;
        if (next == -1)
        {
            var open = nav.Terrain!.Nodes;
            foreach (var link in links.ToOpen)
            {
                if (link.Room == room && Nearer(PartyOrders.Distance(open[link.OpenPoint].Position, path.PathGoal), ref best))
                {
                    here = link.RoomPoint;
                    there = link.OpenPoint;
                }
            }
        }
        else if (nav.Areas.TryGetValue(room, out var table))
        {
            foreach (var link in links.BetweenRooms)
            {
                if (link.RoomA == room && link.RoomB == next && Nearer(PartyOrders.Distance(table.Nodes[link.PointA].Position, mover.CollisionBase), ref best))
                {
                    here = link.PointA;
                    there = link.PointB;
                }
            }
        }
        return new NavLink(here, there, next);
    }

    // orig: FindTerrLinkNav_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    private NavLink FindOpenLink(int goalArea, WorldObject mover)
    {
        var links = nav.Links;
        var room = links.NextRoom(Frame.Spoke, OpenRow, goalArea);
        var best = LinkSearchLimit;
        int here = 0, there = 0;
        var open = nav.Terrain!.Nodes;
        foreach (var link in links.ToOpen)
        {
            if (link.Room == room && Nearer(PartyOrders.Distance(open[link.OpenPoint].Position, mover.CollisionBase), ref best))
            {
                here = link.OpenPoint;
                there = link.RoomPoint;
            }
        }
        return new NavLink(here, there, room);
    }

    // C: fcomp and jae: a NaN distance counts as nearer, as X87.Below has it
    private static bool Nearer(float distance, ref float best)
    {
        if (X87.Below(distance, best))
        {
            best = distance;
            return true;
        }
        return false;
    }

    // the near shortcut both crossings start with: a goal within reach and a clear straight line
    // C: the distance is compared to 12288.0 as a 32-bit integer (cmp dword, jge)
    private bool WalksStraight(WorldObject mover, Creature path)
    {
        var from = mover.CollisionBase;
        return X87.BitsBelow(PartyOrders.Distance(from, path.PathGoal with { Y = from.Y }), NearGoal) && (seams.StraightLineFlags(from, path.PathGoal) & 0xC) == 0;
    }

    // whether the mover stands at a nav point: within its own radius, at its own height unless it flies freely
    private bool AtPoint(WorldObject mover, Vec3 point)
    {
        if (MeasuresLikeWalker())
        {
            point = point with { Y = mover.CollisionBase.Y };
        }
        return X87.BelowOrEqual(PartyOrders.Distance(mover.CollisionBase, point), mover.ModelRadius);
    }

    // orig: PathAIi2x_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: towards another room this routine ends with 0 once it stands at the doorway: the caller then heads straight for the goal. The real goal is put back on every way out but that one, which never changed it
    private int InteriorToElsewhere(WorldObject mover, Creature path, int room, int goalArea)
    {
        if (WalksStraight(mover, path))
        {
            return StepAround(mover, path, -1);
        }
        var link = FindRoomLink(room, goalArea, mover, path);
        if (link.Here == 0)
        {
            return 0;
        }
        var state = path.PathState;
        var roomNodes = nav.Areas[room].Nodes;
        var farNodes = link.NextRoom == -1 ? nav.Terrain!.Nodes : nav.Areas[link.NextRoom].Nodes;
        state[4] = (short)link.There;
        var goal = path.PathGoal;
        var doorway = roomNodes[link.Here].Position;
        var far = farNodes[link.There].Position;
        if (AtPoint(mover, doorway))
        {
            state[3] = (short)link.Here;
        }
        int result;
        if (state[1] == link.Here)
        {
            if (link.NextRoom != -1)
            {
                return 0;
            }
            path.PathGoal = far;
            result = StepAround(mover, path, room);
        }
        else if (state[0] == link.Here)
        {
            if (AtPoint(mover, doorway))
            {
                state[1] = (short)link.Here;
                path.PathGoal = far;
            }
            else
            {
                path.PathGoal = doorway;
            }
            result = StepAround(mover, path, room);
        }
        else
        {
            path.PathGoal = doorway;
            result = Inside(mover, path, room);
            if (result == 2)
            {
                if (state[1] == link.Here)
                {
                    path.PathGoal = far;
                }
                else
                {
                    state[0] = (short)link.Here;
                    path.PathGoal = doorway;
                }
                result = StepAround(mover, path, room);
            }
            else if (result == 0)
            {
                path.Way = path.PathGoal;
            }
        }
        path.PathGoal = goal;
        return result;
    }

    // orig: PathAIt2i_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    private int OpenToInterior(WorldObject mover, Creature path, int goalArea)
    {
        if (WalksStraight(mover, path))
        {
            return StepAround(mover, path, -1);
        }
        var link = FindOpenLink(goalArea, mover);
        if (link.Here == 0)
        {
            return 0;
        }
        if (link.NextRoom == -1)
        {
            throw new InvalidOperationException("DEEP6: FindTerrLinkNav NOT IN TERRAIN!");
        }
        if (!nav.Areas.TryGetValue(link.NextRoom, out var roomTable))
        {
            return 0;
        }
        var state = path.PathState;
        state[4] = (short)link.There;
        var goal = path.PathGoal;
        var openPoint = nav.Terrain!.Nodes[link.Here].Position;
        var inside = roomTable.Nodes[link.There].Position;
        if (AtPoint(mover, openPoint))
        {
            state[3] = (short)link.Here;
        }
        int result;
        if (state[3] == link.Here)
        {
            path.PathGoal = inside;
            result = StepAround(mover, path, -1);
        }
        else if (state[2] == link.Here)
        {
            if (AtPoint(mover, openPoint))
            {
                state[3] = (short)link.Here;
                path.PathGoal = inside;
            }
            else
            {
                path.PathGoal = openPoint;
            }
            result = StepAround(mover, path, -1);
        }
        else
        {
            path.PathGoal = openPoint;
            result = TerrainToTerrain(mover, path);
            if (result == 0)
            {
                path.Way = path.PathGoal;
            }
        }
        path.PathGoal = goal;
        return result;
    }

    // orig: PathAIt2t_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: unlike the two crossings this routine leaves the aimed point in path.PathGoal
    private int TerrainToTerrain(WorldObject mover, Creature path)
    {
        var from = mover.CollisionBase;
        var blocked = true;
        if (PartyOrders.Distance(from, path.PathGoal with { Y = from.Y }) < NearGoal)
        {
            blocked = (seams.StraightLineFlags(from, path.PathGoal) & 0xC) != 0;
        }
        if (blocked)
        {
            _table = nav.Terrain ?? throw new InvalidOperationException("DEEP6: PATHAI-t2t TERRNAVPNTS==NULL");
            var nearest = ClosestTerrainPoint(from);
            var goalPoint = ClosestTerrainPoint(path.PathGoal);
            if (path.PathState[2] == 0)
            {
                path.PathState[2] = (short)nearest;
            }
            if (nearest != path.PathState[3])
            {
                path.PathState[2] = (short)nearest;
            }
            int cur = path.PathState[2];
            if (cur != path.PathState[3])
            {
                var place = _table.Nodes[cur].Position;
                if (MeasuresLikeWalker())
                {
                    place = place with { Y = from.Y };
                }
                if (PartyOrders.Distance(from, place) > NavReach)
                {
                    return WalkToward(mover, path, cur);
                }
            }
            path.PathState[3] = (short)cur;
            if (cur != goalPoint)
            {
                var aim = AStar(cur, goalPoint, mover.ModelRadius) != 0 ? ReverseChain(goalPoint, cur) : cur;
                return WalkToward(mover, path, aim);
            }
            path.PathState[2] = 0;
        }
        return StepAround(mover, path, -1);
    }

    private bool MeasuresLikeWalker() => (_exclusion & PathExclusion.Airborne) == 0 || (_exclusion & PathExclusion.FreeFlier) != 0;

    private int WalkToward(WorldObject mover, Creature path, int aim)
    {
        path.PathState[2] = (short)aim;
        path.PathGoal = _table.Nodes[aim].Position;
        return StepAround(mover, path, -1);
    }

    // reverses the chain of parents from goal back to from, so that following Parent from "from" walks forward; returns the point right after "from"
    private int ReverseChain(int goal, int from)
    {
        var nodes = _table.Nodes;
        var i = goal;
        var prev = goal;
        while (true)
        {
            int parent = nodes[i].Parent;
            if (parent == 0)
            {
                break;
            }
            nodes[i].Parent = (ushort)prev;
            prev = i;
            if (parent == from)
            {
                break;
            }
            i = parent;
        }
        return i;
    }

    // orig: FindClosestTNavPt_ (pathai.c)
    private int ClosestTerrainPoint(Vec3 place)
    {
        var nodes = (nav.Terrain ?? throw new InvalidOperationException("no terrain nav points")).Nodes;
        var best = 0;
        var bestDistance = NearestRange;
        for (var i = 1; i < nodes.Length; i++)
        {
            if (!KindAllowed(nodes[i].Flags))
            {
                continue;
            }
            var d = PartyOrders.Distance(place, nodes[i].Position);
            if (d < bestDistance)
            {
                best = i;
                bestDistance = d;
            }
        }
        return best;
    }

    // orig: AStarDist_ (pathai.c)
    private double Dist(int a, int b)
    {
        var nodes = _table.Nodes;
        var d = new Vec3(nodes[a].Position.X - nodes[b].Position.X, nodes[a].Position.Y - nodes[b].Position.Y, nodes[a].Position.Z - nodes[b].Position.Z);
        return X87.Sqrt(Collision.VectorMath.Dot(d, d));
    }

    private void ClearSearch()
    {
        var nodes = _table.Nodes;
        for (var i = 1; i < nodes.Length; i++)
        {
            nodes[i].Flags &= ~(NavFlags.InOpen | NavFlags.Closed);
        }
    }

    // orig: AStarInsQ_ (pathai.c); as the original behaves: the queue is sorted by estimate, ties behind the ones already there
    private void Enqueue(int point)
    {
        var nodes = _table.Nodes;
        var i = 0;
        int n;
        while ((n = nodes[i].Next) != 0 && !(nodes[n].Estimate >= nodes[point].Estimate))
        {
            i = n;
        }
        nodes[point].Next = (ushort)n;
        nodes[i].Next = (ushort)point;
        nodes[point].Flags |= NavFlags.InOpen;
    }

    /// <summary>The shortest way between two points of the current nav array: true if found; the chain of <c>Parent</c> leads back from the goal.</summary>
    // orig: AStar_ (pathai.c), AStarRemQ_ (pathai.c); as the original behaves and the as the original behaves queue; tests: WorldMoveOracleTests
    // C: the search bits are cleared for 1 to count-1; doors are not skipped here (the walker waits at them)
    public int AStar(int start, int goal, float radius)
    {
        var nodes = _table.Nodes;
        ClearSearch();
        var startInWater = (nodes[start].Flags & NavFlags.Water) != 0;
        nodes[start].Cost = 0f;
        nodes[start].Estimate = (float)Dist(start, goal);
        nodes[start].Parent = 0;
        nodes[0].Next = 0;
        Enqueue(start);
        while (true)
        {
            int cur = nodes[0].Next;
            nodes[0].Next = nodes[cur].Next;
            nodes[cur].Flags &= ~NavFlags.InOpen;
            if (cur == 0)
            {
                return 0;
            }
            if (cur == goal)
            {
                return 1;
            }
            for (var i = 0; i < NavNode.LinkCount; i++)
            {
                int nb = nodes[cur].Links[i];
                if (nb == 0)
                {
                    break;
                }
                var flags = nodes[nb].Flags;
                if (!KindAllowed(flags) || ((flags & NavFlags.Water) != 0 && !startInWater))
                {
                    continue;
                }
                if (nodes[nb].Radius != 0f && nodes[nb].Radius < radius)
                {
                    continue;
                }
                var g = (float)(Dist(cur, nb) + nodes[cur].Cost);
                if ((flags & (NavFlags.InOpen | NavFlags.Closed)) == 0 || nodes[nb].Cost > g)
                {
                    nodes[nb].Parent = (ushort)cur;
                    nodes[nb].Cost = g;
                    nodes[nb].Estimate = (float)(Dist(nb, goal) + g);
                    nodes[nb].Flags &= ~NavFlags.Closed;
                    if ((nodes[nb].Flags & NavFlags.InOpen) == 0)
                    {
                        Enqueue(nb);
                    }
                }
            }
            nodes[cur].Flags |= NavFlags.Closed;
        }
    }

    /// <summary>Inside one interior along its nav points: 0 no way, 2 the goal can be reached straight, else what the step answers.</summary>
    // orig: PathAIi2i_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: a walking creature is measured at least 1024 tall and 384 wide; the route is dropped when the nav point it heads for is out of the array
    private int Inside(WorldObject mover, Creature path, int area)
    {
        var slot = new ObjectRef(mover.ObjectTag).Index;
        var c = Creature(slot);
        var flagged = (c.AiFlags & CreatureFlags.Untargetable) != 0;
        var pos = mover.CollisionBase;
        var radius = mover.ModelRadius;
        var height = mover.ModelLift;
        var moveBits = (byte)c.Flags;
        if ((moveBits & PassUp) == 0 && (moveBits & PassSwim) == 0 && (moveBits & PassClimb) == 0)
        {
            var dy = X87.Chop((double)pos.Y - c.Position.Y);
            if (dy < WalkerHeight)
            {
                dy = WalkerHeight;
            }
            if (height < dy)
            {
                height = dy;
            }
            if (radius < WalkerWidth)
            {
                radius = WalkerWidth;
            }
            pos = pos with { Y = (float)(dy + (double)c.Position.Y) };
        }
        _table = nav.Areas.GetValueOrDefault(area) ?? throw new InvalidOperationException("DEEP6: PATHAI-i2i BSP->NAVPNTS==NULL");
        var nodes = _table.Nodes;
        var state = path.PathState;
        if (state[0] < 1 || state[0] >= nodes.Length)
        {
            DropRoute(path);
        }
        if (state[0] != 0)
        {
            var f = nodes[state[0]].Flags;
            if ((f & NavFlags.Blocked) != 0)
            {
                if (!flagged)
                {
                    if (state[0] == state[5])
                    {
                        if (path.PathWait <= Frame.FrameMs)
                        {
                            DropRoute(path);
                        }
                        else
                        {
                            path.PathWait -= Frame.FrameMs;
                            path.PathGoal = mover.CollisionBase;
                        }
                        return 0;
                    }
                    path.PathWait = StuckWaitMs;
                    state[5] = state[0];
                    path.PathGoal = mover.CollisionBase;
                    return 0;
                }
                DropRoute(path);
            }
            else
            {
                if ((f & NavFlags.NoSight) == 0 && (f & NavFlags.NoWander) == 0 && seams.CanSeeThrough(area, pos, path.PathGoal) && Level(pos, height, path.PathGoal))
                {
                    DropRoute(path);
                    return 2;
                }
                if (!flagged && !seams.CanSeeOpen(area, pos, nodes[state[0]].Position))
                {
                    DropRoute(path);
                }
            }
        }
        if (state[0] == 0 && seams.CanSeeOpen(area, pos, path.PathGoal) && Level(pos, height, path.PathGoal))
        {
            DropRoute(path);
            return 2;
        }
        int cur = seams.NavPointAt(area, pos);
        if (cur == 0)
        {
            if (state[0] == 0)
            {
                return 0;
            }
            cur = state[0];
        }
        int goal = seams.NavPointAt(area, path.PathGoal);
        if (goal == 0)
        {
            goal = state[0] != 0 ? state[0] : cur;
        }
        if (state[0] == 0)
        {
            cur = ChooseFirstPoint(mover, pos, height, area, cur, goal, flagged);
            state[1] = 0;
            state[0] = (short)cur;
        }
        int next = state[0];
        int aim;
        if (next != state[1])
        {
            var navPlace = nodes[next].Position;
            if (MeasuresLikeWalker())
            {
                navPlace = navPlace with { Y = pos.Y };
            }
            var distance = PartyOrders.Distance(pos, navPlace);
            if (flagged)
            {
                distance = (float)((double)distance + SlackForFlagged);
                if (distance < 0f)
                {
                    distance = 0f;
                }
            }
            if (distance > radius)
            {
                aim = next;
                return Chosen(mover, path, area, aim, flagged);
            }
        }
        state[1] = (short)next;
        if (next == goal)
        {
            DropRoute(path);
            return 2;
        }
        if (AStar(next, goal, mover.ModelRadius) != 0)
        {
            aim = ReverseChain(goal, next);
            if (!flagged && !seams.CanSeeOpen(area, pos, nodes[aim].Position))
            {
                aim = state[0];
            }
        }
        else
        {
            aim = next;
        }
        return Chosen(mover, path, area, aim, flagged);
    }

    private int Chosen(WorldObject mover, Creature path, int area, int aim, bool flagged)
    {
        path.PathState[0] = (short)aim;
        path.PathGoal = _table.Nodes[aim].Position;
        if (flagged)
        {
            // a flagged creature wanders: a random spot within 512 of the point, if it lies in the room
            var spot = path.PathGoal;
            spot = spot with { X = (float)((double)(random.Next(WanderSpread) - WanderShift) + spot.X) };
            spot = spot with { Z = (float)((double)(random.Next(WanderSpread) - WanderShift) + spot.Z) };
            if (seams.IsOpen(area, spot))
            {
                path.PathGoal = spot;
            }
        }
        return StepAround(mover, path, area);
    }

    private int ChooseFirstPoint(WorldObject mover, Vec3 pos, float height, int area, int cur, int goal, bool flagged)
    {
        var nodes = _table.Nodes;
        if (flagged || cur == goal || (nodes[cur].Flags & (NavFlags.NoSight | NavFlags.NoWander)) != 0 || AStar(cur, goal, mover.ModelRadius) == 0)
        {
            return cur;
        }
        var i = ReverseChain(goal, cur);
        if ((nodes[i].Flags & NavFlags.Blocked) != 0 || !seams.CanSeeThrough(area, pos, nodes[i].Position))
        {
            return cur;
        }
        var fromHere = PartyOrders.Distance(pos, nodes[i].Position);
        var fromStart = PartyOrders.Distance(nodes[cur].Position, nodes[i].Position);
        return fromHere < fromStart && Level(pos, height, nodes[i].Position) ? i : cur;
    }

    private bool Level(Vec3 pos, float height, Vec3 goal) =>
        (_exclusion & PathExclusion.Airborne) != 0 || X87.Abs((double)pos.Y - height + WalkerHeight - goal.Y) <= LevelTolerance;

    private static void DropRoute(Creature path)
    {
        path.PathState[1] = 0;
        path.PathState[5] = 0;
        path.PathWait = 0;
        path.PathState[0] = 0;
    }

    // orig: PathAIo2o_ (pathai.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the goal has changed when its length is not zero (either sign counts as zero) or the radius word differs; radii are never -0 or NaN, so a float compare reads the same; a next point within 32 units means choose again
    private int StepAround(WorldObject mover, Creature path, int area)
    {
        var goalChanged = false;
        var last = Collision.VectorMath.Delta(path.LastGoal, path.PathGoal);
        if ((float)X87.Sqrt(Collision.VectorMath.Dot(last, last)) != 0f || path.GoalRadius != path.LastGoalRadius)
        {
            path.LastGoal = path.PathGoal;
            path.LastGoalRadius = path.GoalRadius;
            goalChanged = true;
        }
        avoidance.CollectObstacles(mover, path.PathGoal);
        avoidance.CollectWallBlocks(mover, Frame.Spoke);
        var wall = avoidance.FindNearest(mover, path.PathGoal, out var hit);
        avoidance.WallBlocker = wall;
        var from = mover.CollisionBase;
        if (hit is null && wall == -1)
        {
            path.Way = path.PathGoal;
            if (area < 0)
            {
                return 1;
            }
            if (seams.CanSeeOpen(area, from, seams.ClipToBounds(area, from, path.PathGoal)))
            {
                return 1;
            }
        }
        if (goalChanged)
        {
            return Recalculate(mover, path, hit, area);
        }
        if (PartyOrders.Distance(from, path.Way with { Y = from.Y }) < NextReached)
        {
            return Recalculate(mover, path, hit, area);
        }
        var wallToNext = avoidance.FindNearest(mover, path.Way, out var hitToNext);
        if (hitToNext is not null || wallToNext != -1)
        {
            return Recalculate(mover, path, hit, area);
        }
        if (area >= 0 && !seams.CanSeeOpen(area, from, seams.ClipToBounds(area, from, path.Way)))
        {
            return Recalculate(mover, path, hit, area);
        }
        return 1;
    }

    private int Recalculate(WorldObject mover, Creature path, WorldObject? hit, int area) => avoidance.Calculate(mover, path, hit, area) ? 1 : 0;

    private Creature Creature(int slot) => Object(slot).Creature!;

    private WorldObject Object(int slot) => world.CreatureObjects[slot];
}

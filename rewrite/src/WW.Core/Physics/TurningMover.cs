using WW.Core.Collision;
using WW.Core.RuleSets;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>What a turning object's own move reads of the level besides the world clip: which interior holds a point, and a map tile's water byte.</summary>
// new: names the two static lookups RotObj_MoveIsValid_ (rotobj.c) makes directly
public interface ITurningLevel
{
    /// <summary>The interior holding a point, or -1: <see cref="InteriorMap.AreaAt"/>.</summary>
    // orig: InBSPArea_ (collisio.c); C#: InteriorMap.AreaAt
    int AreaAt(Vec3 position);

    /// <summary>The water byte (+24) of the map tile at a column and row; 0 is dry.</summary>
    // orig: Terrain_XYToTile_ (terrain.c) and the byte it points to
    byte TileWater(int x, int z);
}

/// <summary>
/// A turning object moving itself: a ship (its motion profiles first) or the other kind, carrying what stands on its model and refusing a move that would hit
/// another turning object. A ship whose bow would leave the water does not move but turns away (<see cref="IWorldSeams.TurnCreature"/>).
/// </summary>
// new: holds move_RObj_, move_Warship_, move_NormalRot_ (wcoll.c) and Move_RotObj_ with its move list (rotobj.c); g_MoveList, g_NumMoveList and s_nCorners
// are fields here; tests: WorldMoveOracleTests
public sealed class TurningMover(ObjectWorld world, TurningObjects turning, ITurningLevel level, IWorldSeams seams)
{
    private const uint NormalKind = 1;
    private const uint ShipKind = 2;
    private const int HitMode = 1;
    private const int MostCarried = 64;
    private const float ModelScale = 0.0625f;
    private const float Backwards = -1f;
    // orig: move_Warship_ (wcoll.c); the immediate 96.0 a raft's height is set to
    private const float RaftHeight = 96f;
    // orig: Move_RotObj_ (rotobj.c); the double 0.0625 and the floats 96.0, -96.0
    private const double HeightToModel = 0.0625;
    private const float TurnRate = 96f;
    private const float TurnRateBack = -96f;
    // orig: Rotate_RotObj_ (rotobj.c); the double 0.5
    private const double Half = 0.5;

    private readonly List<Carried> _moveList = [];

    /// <summary>The rules the game plays with: switch 8.19b-ships (Classic, the original's, unless set).</summary>
    public GameRules GameRules { get; set; } = GameRules.Classic;

    /// <summary><c>s_nCorners</c>: which bow corner was over water at the last validity test (1) or not (0). State: a corner off the map keeps its old verdict.</summary>
    public int[] BowCorners { get; } = new int[2];

    /// <summary>One entry of the move list: what a carried object was before it was moved, so that a refused move can put it back.</summary>
    // orig: g_MoveList (rotobj.c)
    // its 36-byte entries hold whether it is a monster (+0), the slot (+4), the object (+8), its place (+12), the monster's (+24)
    private readonly record struct Carried(WorldObject Object, Vec3 Position, Vec3 CreaturePosition);

    /// <summary>Moves a turning object's body by its own rules; <paramref name="pushList"/> is <c>g_pushlist</c>, which it leaves holding what it carried.</summary>
    // orig: move_RObj_ (wcoll.c); as the original behaves; tests: WorldMoveOracleTests
    // C: bit 2 first, then bit 1; the original reads the object's ROTOBJ without testing it
    public void Move(MoveRequest request, PhysicsFrame frame, List<WorldObject> pushList)
    {
        var t = request.Object.Turning!;
        if ((t.Flags & ShipKind) != 0)
        {
            MoveShip(request, t, frame, pushList);
        }
        else if ((t.Flags & NormalKind) != 0)
        {
            MoveOther(request, t, frame, pushList);
        }
    }

    // orig: move_Warship_ (wcoll.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the heave is copied as an integer; the template's +0x131 bit 0x40 is the warship, +0x132 bit 1 the raft
    private void MoveShip(MoveRequest r, TurningObject t, PhysicsFrame frame, List<WorldObject> pushList)
    {
        var body = r.Object;
        var c = body.Creature!;
        world.Grid.Remove(body, r.OldPosition);
        if (c.Type is { } type)
        {
            t.SetPhysics(frame.FrameTime);
            if ((type.KindFlags & 0x40) != 0)
            {
                c.Position = c.Position with { Y = t.Heave };
            }
            else if ((type.KindFlags2 & 1) != 0)
            {
                c.Position = c.Position with { Y = RaftHeight };
            }
        }
        Carry(r, t, frame, pushList);
    }

    // orig: move_NormalRot_ (wcoll.c); as the original behaves; tests: WorldMoveOracleTests
    // C: without bit 1 the object has left the grid and is not put back
    private void MoveOther(MoveRequest r, TurningObject t, PhysicsFrame frame, List<WorldObject> pushList)
    {
        world.Grid.Remove(r.Object, r.OldPosition);
        if ((t.Flags & NormalKind) != 0)
        {
            Carry(r, t, frame, pushList);
        }
    }

    // orig: move_Warship_, move_NormalRot_ (wcoll.c); their common part from VectorCompare_ on, as the original behaves
    // C: the places are copied as integers; g_pushlist is cleared before Move_RotObj_
    private void Carry(MoveRequest r, TurningObject t, PhysicsFrame frame, List<WorldObject> pushList)
    {
        var body = r.Object;
        var c = body.Creature!;
        var move = VectorMath.Delta(r.OldPosition, c.Position);
        var place = r.OldPosition;
        if (!VectorMath.IsAboutZero(move))
        {
            pushList.Clear();
            if (!MoveTurning(t, move, frame, pushList, ref place))
            {
                place = r.OldPosition;
            }
        }
        c.Position = place;
        body.Position = place;
        body.SetCollisionBase(c.Position);
        world.Grid.Add(body, c.Position);
    }

    /// <summary>
    /// Moves a turning object by <paramref name="move"/> from <paramref name="place"/>, carrying what stands on or in its model; false when it may not (the
    /// carried objects are put back). <paramref name="place"/> becomes the new place.
    /// </summary>
    // orig: Move_RotObj_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: g_collNumSkipObj and g_collSkipObj are set at the start and cleared on every way out; nothing between reads them, so they are not kept here
    private bool MoveTurning(TurningObject t, Vec3 move, PhysicsFrame frame, List<WorldObject> pushList, ref Vec3 place)
    {
        _moveList.Clear();
        var body = t.Body;
        body.Position = place;
        t.Model.Origin = body.Position with { Z = X87.LoadStore(body.Position.Z) };
        pushList.Clear();
        turning.Skip = t;
        var back = TrigTables.Game.TurnY(X87.Chop(body.Heading)).Transposed();
        var step = VectorMath.Scale(move, ModelScale);
        var backwards = VectorMath.Scale(VectorMath.Rotate(step, back), Backwards);
        if ((t.Flags & ShipKind) != 0 && !t.MoveIsValid(step, BowCorners, level.AreaAt, level.TileWater))
        {
            turning.Skip = null;
            PutBack();
            TurnAway(t, frame);
            return false;
        }
        var (cx, cz) = ObjectGrid.CellOf(body.Position);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if (z is < 0 or >= ObjectGrid.Size || x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                var head = world.Grid.Head(x, z);
                for (var o = head; o is not null; o = o.GridNext)
                {
                    o.CarryMark = null;
                }
                // C: the next object is read after the carried one has been moved, so it follows that object's new links
                for (var k = head; k is not null; k = k.GridNext)
                {
                    if (!MayCarry(t, k))
                    {
                        continue;
                    }
                    if (k.Turning is { } other)
                    {
                        if (Holds(t, other, t.MoveCollides(step, other)))
                        {
                            turning.Skip = null;
                            PutBack();
                            return false;
                        }
                        continue;
                    }
                    CarryOne(t, k, move, backwards);
                }
            }
        }
        place = VectorMath.Sum(body.Position, move);
        turning.Skip = null;
        t.Model.Origin = place;
        pushList.Clear();
        pushList.AddRange(_moveList.Select(e => e.Object));
        return true;
    }

    // orig: Move_RotObj_ (rotobj.c); the tests before an object is looked at, as the original behaves
    // C: the model radius is compared as an integer (jl); a NaN weight counts as none (fcompp, je)
    private bool MayCarry(TurningObject t, WorldObject k) =>
        k != t.Body && k.CarryMark is null && (k.Flags108 & 1) == 0 && !X87.BitsBelow(k.ModelRadius, 1f) && (k.ObjectFlags & 0x20) == 0
        && !X87.Equal(0.0, world.WeightOf(k));

    // orig: Move_RotObj_ (rotobj.c); one object that is not a turning object, as the original behaves
    // C: the found model point is put back in the world, moved, and given room with the body moved too
    private void CarryOne(TurningObject t, WorldObject k, Vec3 move, Vec3 backwards)
    {
        if (Landing(t, k, _ => backwards) is not var (at, start))
        {
            return;
        }
        var wanted = VectorMath.Sum(t.ToWorld(at), move);
        var saved = t.Body.Position;
        t.Body.Position = VectorMath.Sum(saved, move);
        var free = t.FindFreeSpace(wanted);
        t.Body.Position = saved;
        if (free is { } to)
        {
            MoveCarried(k, VectorMath.Delta(start, to));
        }
    }

    // orig: Move_RotObj_, Rotate_RotObj_ (rotobj.c); the probe both make of an object that is not a turning object, as the original behaves
    // C: a ray straight down from its feet (and from its head, a sixteenth of its height up), else the second ray from the model point; a hit at the feet
    // keeps the unmoved model point, a hit by the second ray the point it moved to. Null when it is not carried. Its CarryMark is set first.
    private (Vec3 At, Vec3 Start)? Landing(TurningObject t, WorldObject k, Func<Vec3, Vec3> secondRay)
    {
        var kind = k.ObjectTag >> 24;
        k.CarryMark = k;
        float height;
        Vec3 start;
        if ((kind & 0x20) != 0)
        {
            var c = k.Creature!;
            if (c.InUse == 0 || c.DeathState >= 3 || c.Riding != -1)
            {
                return null;
            }
            height = (float)(c.Height * HeightToModel);
            start = c.Position;
        }
        else if ((kind & 0x40) != 0 || (kind & 0x08) != 0)
        {
            height = 0f;
            start = k.Position;
        }
        else
        {
            return null;
        }
        var at = t.ToModel(start);
        var below = at;
        t.Model.StopTurning();
        var hit = t.Model.Hit(ref below, new Vec3(0f, Backwards, 0f), height, HitMode);
        if (hit == -1)
        {
            return null;
        }
        if (hit <= 0)
        {
            t.Model.StopTurning();
            hit = t.Model.Hit(ref at, secondRay(at), height, HitMode);
            if (hit <= 0)
            {
                return null;
            }
        }
        return (at, start);
    }

    /// <summary>
    /// Turns a turning object by <paramref name="angle"/> rounded to whole steps, carrying what stands on or in its model round with it; false when the rounded
    /// turn is none or it would cut into another turning object (what it carried is put back). The body keeps its heading: <paramref name="heading"/> is the
    /// new one, for the caller to set. <paramref name="pushList"/> is <c>g_pushlist</c>, left holding what it carried.
    /// </summary>
    // orig: Rotate_RotObj_ (rotobj.c); as the original behaves
    // orig: SetPushList_ (rotobj.c); as the original behaves: the push list is the move list's objects in order (its duplicate quirks unreachable)
    // C: the ship's turn wish (+0x24) is set by the raw angle (fldz, fcomp, jae: -1 when 0 is at or above it, +1 otherwise or for a NaN); the two matrices the
    // original builds from the old heading are never read; g_collSkipObj is left set (nothing reads it after)
    public bool Rotate(TurningObject t, float angle, List<WorldObject> pushList, out float heading)
    {
        heading = 0f;
        _moveList.Clear();
        var body = t.Body;
        t.Model.Origin = body.Position with { Z = X87.LoadStore(body.Position.Z) };
        pushList.Clear();
        turning.Skip = t;
        var step = (float)X87.Floor((double)angle + Half);
        // C: test dword, 0x7FFFFFFF: either zero refuses, a NaN goes on
        if (step == 0f)
        {
            return Refuse();
        }
        if ((t.Flags & ShipKind) != 0)
        {
            t.TurnWish = X87.AboveOrEqual(0.0, angle) ? -1f : 1f;
        }
        var turn = TrigTables.Game.TurnY(X87.Chop(step));
        var back = turn.Transposed();
        var (cx, cz) = ObjectGrid.CellOf(body.Position);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if (z is < 0 or >= ObjectGrid.Size || x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                var head = world.Grid.Head(x, z);
                for (var o = head; o is not null; o = o.GridNext)
                {
                    o.CarryMark = null;
                }
                // C: the next object is read after the carried one has been moved, so it follows that object's new links
                for (var k = head; k is not null; k = k.GridNext)
                {
                    if (!MayCarry(t, k))
                    {
                        continue;
                    }
                    if (k.Turning is { } other)
                    {
                        if (Holds(t, other, t.TurnCollides(step, other)))
                        {
                            return Refuse();
                        }
                        continue;
                    }
                    TurnOne(t, k, step, turn, back);
                }
            }
        }
        turning.Skip = null;
        heading = (float)((double)body.Heading + step);
        pushList.AddRange(_moveList.Select(e => e.Object));
        return true;
    }

    // new: whether another turning object stops a step or turn the collision test refused; with 8.19b-ships on (both presets) it does not when the footprint
    // already cuts into it where it stands, so a ship caught on another (the Marooned Shipwreck) can sail and turn off it; switched off: it always does
    private bool Holds(TurningObject t, TurningObject other, bool collides) =>
        collides && !(GameRules.IsOn(RuleSwitches.CaughtShipsGoFree) && t.MoveCollides(default, other));

    // orig: Rotate_RotObj_ (rotobj.c); its way out at L_005694BF: the skip cleared, what was carried put back
    private bool Refuse()
    {
        turning.Skip = null;
        PutBack();
        return false;
    }

    // orig: Rotate_RotObj_ (rotobj.c); one object that is not a turning object, as the original behaves
    // C: the second ray undoes the turn (the point turned back, less the point); the place wanted is the model point turned on, given room under the new
    // heading (set for the search, its bits put back after); the object moves from the probed point's world place to it
    private void TurnOne(TurningObject t, WorldObject k, float step, Mat3 turn, Mat3 back)
    {
        if (Landing(t, k, at => VectorMath.Delta(at, VectorMath.Rotate(at, back))) is not var (at, _))
        {
            return;
        }
        var from = t.ToWorld(at);
        var wanted = t.ToWorld(VectorMath.Rotate(at, turn));
        var saved = t.Body.Heading;
        t.Body.Heading = (float)((double)saved + step);
        var free = t.FindFreeSpace(wanted);
        t.Body.Heading = saved;
        if (free is { } to)
        {
            MoveCarried(k, VectorMath.Delta(from, to));
        }
    }

    /// <summary>Moves one carried object by <paramref name="move"/> through the world, and its head too for a creature; false, and it stays, when either clip ends in solid.</summary>
    // orig: MoveGraphObj_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: a creature's own place moves, not its object's; past 64 entries the move list refuses it; the clips take no slide, no step-up and no ground fix
    private bool MoveCarried(WorldObject k, Vec3 move)
    {
        var c = new ObjectRef(k.ObjectTag).IsCreature ? k.Creature! : null;
        var start = c?.Position ?? k.Position;
        world.Grid.Remove(k, start);
        var options = new ClipOptions();
        var end = seams.Clip(start, VectorMath.Sum(start, move), false, 0f, options);
        var moved = !end.EndsInSolid && !X87.Equal(0.0, world.WeightOf(k));
        if (moved && c is not null)
        {
            moved = !seams.Clip(end.End, end.End with { Y = (float)((double)end.End.Y + c.Height) }, false, 0f, options).EndsInSolid;
        }
        if (moved && _moveList.Count < MostCarried)
        {
            Remember(k);
        }
        else
        {
            moved = false;
            move = default;
        }
        if (c is not null)
        {
            c.Position = VectorMath.Sum(c.Position, move);
            k.SetCollisionBase(c.Position);
            world.Grid.Add(k, c.Position);
            if (c.Mount != -1)
            {
                seams.Mount(k.Slot, c.Mount);
            }
            return moved;
        }
        k.Position = VectorMath.Sum(k.Position, move);
        seams.MoveOnTerrain(k, k.Position);
        k.SetCollisionBase(k.Position);
        world.Grid.Add(k, k.Position);
        return moved;
    }

    // orig: AddObjectToMoveList_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: an object already listed is not listed again; a monster's object place goes through fld and fstp, its own place is copied as integers
    private void Remember(WorldObject k)
    {
        if (_moveList.Any(e => e.Object == k))
        {
            return;
        }
        var p = k.Position;
        _moveList.Add(new ObjectRef(k.ObjectTag).IsCreature
            ? new Carried(k, new Vec3(X87.LoadStore(p.X), X87.LoadStore(p.Y), X87.LoadStore(p.Z)), k.Creature!.Position)
            : new Carried(k, p, default));
    }

    // orig: ResetMoveListObjects_ (rotobj.c); checked against the original; tests: WorldMoveOracleTests
    private void PutBack()
    {
        foreach (var e in _moveList)
        {
            var k = e.Object;
            if (new ObjectRef(k.ObjectTag).IsCreature)
            {
                var c = k.Creature!;
                world.Grid.Remove(k, c.Position);
                k.Position = e.Position;
                c.Position = e.CreaturePosition;
                k.SetCollisionBase(c.Position);
                world.Grid.Add(k, c.Position);
                if (c.Mount != -1)
                {
                    seams.Mount(k.Slot, c.Mount);
                }
                continue;
            }
            world.Grid.Remove(k, k.Position);
            k.Position = e.Position;
            seams.MoveOnTerrain(k, k.Position);
            k.SetCollisionBase(k.Position);
            world.Grid.Add(k, k.Position);
        }
    }

    // orig: Move_RotObj_ (rotobj.c); its way out when RotObj_MoveIsValid_ refuses, as the original behaves
    // C: exactly one blocked bow corner picks the way (corner 0: +1, corner 1: -1), none or both keep the last; the turn is at least one step a frame
    private void TurnAway(TurningObject t, PhysicsFrame frame)
    {
        var blocked = -1;
        for (var i = 0; i < BowCorners.Length; i++)
        {
            if (BowCorners[i] == 0)
            {
                blocked = blocked == -1 ? i : -2;
            }
        }
        var way = blocked == 0 ? 1 : blocked == 1 ? -1 : t.TurnDirection;
        t.TurnDirection = way;
        if (way == 0)
        {
            return;
        }
        var steps = way > 0 ? X87.Chop((double)frame.FrameTime * TurnRate) : X87.Chop((double)frame.FrameTime * TurnRateBack);
        if (way > 0 && steps < 1)
        {
            steps = 1;
        }
        else if (way < 0 && steps > -1)
        {
            steps = -1;
        }
        var c = t.Body.Creature!;
        seams.TurnCreature(t.Body.Slot, steps + X87.Chop(c.Angle));
    }
}

using WW.Core.Collision;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>
/// The push code: a moving object shoves what stands in its way, which shoves what stands in its way in turn, sharing the move by mass. A prop also carries
/// what stands on it. This is where one object's move writes other objects: their places, their grid links and their flags.
/// </summary>
// new: holds pushy.c (PushObjects_ and what it calls); its lists of one push (s_beenpushed through +0x90, s_olisthead through +0x88, s_stacklist, s_stackmem)
// are local here: each push rewrites their links before it reads them, so they carry nothing across calls (stateful-chain.md, second round); tests: WorldMoveOracleTests
public sealed class Pusher(ObjectWorld world, IWorldSeams seams)
{
    private const int MaxStack = 64;
    private const int MaxStackItems = 128;
    private const int MaxHits = 16;
    private const int MaxRounds = 16;
    private const float MassCap = 200f;
    private const double SmallestShare = 0.2;
    private const double SmallestPush = 0.65;
    private const double SmallestMove = 0.64;
    private const double SmallestLift = 0.3125;
    private const double StackReach = 2.0;
    private const byte StackMoveMode = 0x19;
    private const byte HoldsAStack = 0x40;
    private const byte FlagsKept = 0x7F;
    private const byte Lifted = 0x10;
    private const byte NotPushedFromAbove = 0x08;

    /// <summary>One push: what has been pushed so far (s_beenpushed's chain) and how many stack items it took.</summary>
    // new: replaces s_beenpushed and s_stackfree (pushy.c), which PushObjects_ resets for each push
    private sealed class Round
    {
        public readonly List<WorldObject> Pushed = [];
        public int StackItems;
    }

    /// <summary>Pushes what stands in <paramref name="moving"/>'s way by <paramref name="by"/>. Returns 1 when the whole move could be made.</summary>
    // orig: PushObjects_ (pushy.c); tests: WorldMoveOracleTests
    public int Push(WorldObject moving, Vec3 by, WorldMover mover) => PushOne(moving, by, mover, new Round());

    // orig: objpush_r_ (pushy.c); checked against the original; tests: WorldMoveOracleTests
    // C: the object's place and its collision base keep their offset; every difference is rounded to a float where the original stores it
    private int PushOne(WorldObject o, Vec3 move, WorldMover mover, Round round)
    {
        var grid = world.Grid;
        var creature = new ObjectRef(o.ObjectTag).IsCreature ? o.Creature! : null;
        var slot = new ObjectRef(o.ObjectTag).Index;
        List<WorldObject>? stack = null;
        var isProp = false;
        Vec3 start;
        if (creature is not null)
        {
            grid.Remove(o, creature.Position);
            start = creature.Position;
        }
        else if (new ObjectRef(o.ObjectTag).IsProp)
        {
            stack = Stack(o, round);
            isProp = true;
            foreach (var item in stack ?? [])
            {
                grid.Remove(item, item.Position);
            }
            if (stack is not null)
            {
                o.ObjectFlags |= HoldsAStack;
            }
            grid.Remove(o, o.Position);
            start = o.Position;
        }
        else
        {
            return 0;
        }
        var offset = VectorMath.Delta(start, o.CollisionBase);
        var result = 0;
        var stopped = false;
        var tried = default(Vec3);
        var placed = o.CollisionBase;
        if (Joins(round, o))
        {
            var target = VectorMath.Sum(start, move);
            target = seams.Clip(start, target, true, 0f, mover.ClipOptionsNow).End;
            var left = VectorMath.Delta(start, target);
            var blocked = false;
            if (creature is not null)
            {
                // a creature also needs room for its body over the new place
                var head = target with { Y = (float)((double)target.Y + creature.Height) };
                blocked = (seams.Clip(target, head, false, 0f, mover.ClipOptionsNow).Returned & 4) != 0;
            }
            if (!blocked)
            {
                placed = VectorMath.Sum(target, offset);
                o.CollisionBase = placed;
                if (isProp)
                {
                    AddToPushList(mover, o);
                }
                (result, stopped, tried) = PushThrough(o, creature, slot, isProp, offset, placed, left, mover, round);
            }
        }
        return Settle(o, creature, slot, stack, isProp, offset, stopped, tried, result, mover);
    }

    /// <summary>s_beenpushed: joins the chain unless already in it; then the chain is cut after it, because its own link was cleared first.</summary>
    // orig: objpush_r_ (pushy.c); its chain through +0x90, as the original behaves
    private static bool Joins(Round round, WorldObject o)
    {
        var at = round.Pushed.IndexOf(o);
        if (at < 0)
        {
            round.Pushed.Add(o);
            return true;
        }
        round.Pushed.RemoveRange(at + 1, round.Pushed.Count - at - 1);
        return false;
    }

    // orig: objpush_r_ (pushy.c); its loop: stop at the next object, push it with a share of the move, go on with what is left
    private (int Result, bool Stopped, Vec3 Tried) PushThrough(WorldObject o, Creature? creature, int slot, bool isProp, Vec3 offset, Vec3 placed, Vec3 left, WorldMover mover, Round round)
    {
        var grid = world.Grid;
        var hits = new int[MaxHits];
        for (var rounds = 0; ;)
        {
            o.CollisionBase = placed;
            var tried = VectorMath.Delta(left, placed);
            var hit = seams.Stop(o, tried, o.TileX >= 0);
            // C: fcomp qword, jae: a NaN length stops
            if (!X87.AboveOrEqual(VectorMath.Magnitude(left), SmallestMove))
            {
                return (0, true, tried);
            }
            if (hit.Result <= 0)
            {
                return (1, false, tried);
            }
            if (!NoteHit(hits, hit.Result))
            {
                return (0, true, tried);
            }
            var made = VectorMath.Delta(tried, o.CollisionBase);
            left = VectorMath.Delta(made, left);
            var other = world.HitObject(hit.Result);
            if (!ObjectRef.Of(hit.Result).IsCreature && ObjectRef.Of(hit.Result).IsProp && isProp && (other!.State & PhysicsState.InLiquid) != 0)
            {
                return (0, false, tried);
            }
            if (Share(o, other!, left, hit) is not { } by)
            {
                return (0, false, tried);
            }
            Vec3 back;
            if (creature is not null)
            {
                creature.Position = VectorMath.Delta(offset, o.CollisionBase);
                o.SetCollisionBase(creature.Position);
                grid.Add(o, creature.Position);
                back = creature.Position;
                if (creature.Mount != -1)
                {
                    seams.Mount(slot, creature.Mount);
                }
            }
            else
            {
                o.Position = VectorMath.Delta(offset, o.CollisionBase);
                o.ObjectFlags &= FlagsKept;
                seams.MoveOnTerrain(o, o.Position);
                o.SetCollisionBase(o.Position);
                grid.Add(o, o.Position);
                back = o.Position;
            }
            var pushed = PushOne(other!, by, mover, round);
            grid.Remove(o, back);
            if (pushed == 0)
            {
                return (0, false, tried);
            }
            if (++rounds >= MaxRounds)
            {
                return (0, false, tried);
            }
        }
    }

    // orig: objpush_r_ (pushy.c); its list of the 16 objects hit in this push, as the original behaves
    // C: an object met again stops the push; so does a 17th, though the 16th slot is filled first
    private static bool NoteHit(int[] hits, int hit)
    {
        if (hits[0] == hit)
        {
            return false;
        }
        var skipped = 0;
        for (var i = 0; ;)
        {
            if (hits[i] == 0)
            {
                hits[i] = hit;
                break;
            }
            i++;
            skipped++;
            if (i >= MaxHits)
            {
                break;
            }
            if (hits[i] == hit)
            {
                return false;
            }
            if (hits[i] == 0)
            {
                hits[i] = hit;
                break;
            }
        }
        return skipped != MaxHits;
    }

    /// <summary>The push the other object gets: the mover's share of the mass times what is left of the move, along the line between them, or straight up or down after a hit on a top or bottom face. Null: no push.</summary>
    // orig: objpush_r_ (pushy.c); its masses and direction, as the original behaves
    // C: both masses and the share are stored as floats in s_massA, s_massB, s_scale, s_mag; each test sees the unrounded register
    private Vec3? Share(WorldObject o, WorldObject other, Vec3 left, ObjectHit hit)
    {
        var mass = world.WeightOf(o);
        if (X87.BitsAbove(mass, MassCap))
        {
            mass = MassCap;
        }
        var otherMass = world.WeightOf(other);
        // C: the test is on the bits without the sign
        if (otherMass == 0f)
        {
            return null;
        }
        var vertical = hit.LandedOnTop || hit.HitFromBelow;
        if (vertical && (other.ObjectFlags & NotPushedFromAbove) != 0)
        {
            return null;
        }
        var share = (double)mass / ((double)mass + otherMass);
        if (!X87.AboveOrEqual(share, SmallestShare))
        {
            return null;
        }
        var length = (double)(float)share * (float)VectorMath.Magnitude(left);
        if (!X87.Above(length, SmallestPush))
        {
            return null;
        }
        var direction = VectorMath.Delta(o.CollisionBase, other.CollisionBase);
        direction = vertical
            ? new Vec3(0f, X87.Above(0.0, direction.Y) ? -1f : 1f, 0f)
            : VectorMath.Normalized(direction with { Y = 0f });
        var by = VectorMath.Scale(direction, (float)length);
        return X87.AboveOrEqual(VectorMath.Magnitude(by), SmallestMove) ? by : null;
    }


    // orig: objpush_r_ (pushy.c); its end: the object goes back into the grid where it got to, and a prop's stack follows it
    private int Settle(WorldObject o, Creature? creature, int slot, List<WorldObject>? stack, bool isProp, Vec3 offset, bool stopped, Vec3 tried, int result, WorldMover mover)
    {
        var grid = world.Grid;
        var end = VectorMath.Delta(offset, stopped ? tried : o.CollisionBase);
        if (creature is not null)
        {
            creature.Position = end;
            o.SetCollisionBase(end);
            grid.Add(o, end);
            if (creature.Mount != -1)
            {
                seams.Mount(slot, creature.Mount);
            }
            return result;
        }
        o.Position = end;
        var carry = default(Vec3);
        var lift = false;
        if (stack is not null && isProp && !stopped)
        {
            carry = VectorMath.Delta(tried, o.CollisionBase);
            // C: fabs, fcomp, jbe: a NaN rise is no rise
            if (X87.Above(X87.Abs(carry.Y), SmallestLift))
            {
                lift = X87.Below(0.0, carry.Y);
                if (stack.All(item => StackUpDown(item, carry.Y, mover)))
                {
                    foreach (var item in stack)
                    {
                        item.Position = item.Position with { Y = (float)((double)item.Position.Y + carry.Y) };
                        item.CollisionBase = item.CollisionBase with { Y = (float)((double)item.CollisionBase.Y + carry.Y) };
                    }
                    carry = carry with { Y = 0f };
                }
                else
                {
                    o.Position = VectorMath.Delta(offset, tried);
                    stopped = true;
                }
            }
            else
            {
                carry = carry with { Y = 0f };
            }
        }
        foreach (var item in stack ?? [])
        {
            Place(item);
        }
        Place(o);
        if (stack is not null && isProp && !stopped)
        {
            foreach (var item in stack)
            {
                if (lift)
                {
                    item.ObjectFlags |= Lifted;
                }
                carry = MoveStackItem(item, carry, mover);
            }
        }
        return result;
    }

    private void Place(WorldObject o)
    {
        o.ObjectFlags &= FlagsKept;
        seams.MoveOnTerrain(o, o.Position);
        o.SetCollisionBase(o.Position);
        world.Grid.Add(o, o.Position);
    }

    /// <summary>Whether an object of a prop's stack can go up or down with it: the world and the other objects must let it.</summary>
    // orig: push_StackUpDown_ (pushy.c); tests: WorldMoveOracleTests
    private bool StackUpDown(WorldObject o, float amount, WorldMover mover)
    {
        var to = o.Position with { Y = (float)((double)o.Position.Y + amount) };
        if ((seams.Clip(o.Position, to, true, 0f, mover.ClipOptionsNow).Returned & 4) != 0)
        {
            return false;
        }
        var before = o.CollisionBase;
        o.CollisionBase = before with { Y = (float)((double)before.Y + amount) };
        var hit = seams.Stop(o, before, o.TileX >= 0);
        o.CollisionBase = before;
        return hit.Result <= 0;
    }

    /// <summary>Moves an object of a stack by <paramref name="move"/> through the world; returns how far it really went.</summary>
    // orig: push_MoveStackItem_ (pushy.c); tests: WorldMoveOracleTests
    private Vec3 MoveStackItem(WorldObject o, Vec3 move, WorldMover mover)
    {
        var old = o.Position;
        o.Position = VectorMath.Sum(move, old);
        seams.MoveFromPush(new MoveRequest { Object = o, OldPosition = old, Mode = StackMoveMode }, mover);
        AddToPushList(mover, o);
        return VectorMath.Delta(old, o.Position);
    }

    /// <summary>Adds an object to the push list once.</summary>
    // orig: push_addpushlist_ (pushy.c)
    private static void AddToPushList(WorldMover mover, WorldObject o)
    {
        if (!mover.PushList.Contains(o))
        {
            mover.PushList.Add(o);
        }
    }

    /// <summary>The prop and what rests on it, at most 64 objects, the prop first: the lists a latched prop's drag makes.</summary>
    // orig: MakeObjList_, MakeStackList_r_ (monster.c); the same code as the two below, whose lists the drag does not keep
    public List<WorldObject> StackOf(WorldObject root)
    {
        var found = new List<WorldObject>();
        StackOn(root, NearProps(root), found);
        return found;
    }

    /// <summary>What stands on a prop: the props of the grid cells around it whose place lies in a thin box over it, and what stands on those. Null when nothing does.</summary>
    // orig: push_GetStack_ (pushy.c); tests: WorldMoveOracleTests
    // orig: NewStackItem_ (pushy.c); the stack items' count and its limit of 128, as the original behaves (the original reports and goes on)
    private List<WorldObject>? Stack(WorldObject o, Round round)
    {
        var near = NearProps(o);
        var found = new List<WorldObject>();
        StackOn(o, near, found);
        if (found.Count <= 1)
        {
            return null;
        }
        round.StackItems += found.Count - 1;
        if (round.StackItems >= MaxStackItems)
        {
            throw new InvalidOperationException("NewStackItem: Items > MAX_STACK_ITEM");
        }
        return found.GetRange(1, found.Count - 1);
    }

    // orig: push_MakeObjList_ (pushy.c); checked against the original; MakeObjList_ (monster.c) is the same code (other globals)
    // C: each find goes to the front; fldz, fcomp, jae: a NaN mass is kept; the radius is compared as an integer against 1.0's bits
    private List<WorldObject> NearProps(WorldObject o)
    {
        var near = new List<WorldObject>();
        var (cx, cz) = ObjectGrid.CellOf(o.CollisionBase);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if ((uint)z >= ObjectGrid.Size || (uint)x >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var k = world.Grid.Head(x, z); k is not null; k = k.GridNext)
                {
                    if (k != o && new ObjectRef(k.ObjectTag).IsProp && X87.Below(0.0, k.PropMass) && !X87.BitsBelow(k.ModelRadius, 1f))
                    {
                        near.Insert(0, k);
                    }
                }
            }
        }
        return near;
    }

    // orig: push_MakeStackList_r_ (pushy.c); checked against the original; MakeStackList_r_ (monster.c) is the same code (other globals)
    // C: the box's height is the top of the object's collision box, unrounded, two units either way; jb, then jae: a NaN place is outside
    private static void StackOn(WorldObject o, List<WorldObject> near, List<WorldObject> found)
    {
        found.Add(o);
        var b = o.CollisionBase;
        var r = o.ModelRadius;
        var top = (double)b.Y + o.ModelLift;
        var min = new Vec3((float)((double)b.X - r), (float)(top - StackReach), (float)((double)b.Z - r));
        var max = new Vec3((float)((double)b.X + r), (float)(top + StackReach), (float)((double)b.Z + r));
        for (var i = 0; i < near.Count;)
        {
            var p = near[i].Position;
            var inside = X87.AboveOrEqual(p.X, min.X) && X87.Below(p.X, max.X) && X87.AboveOrEqual(p.Y, min.Y) && X87.Below(p.Y, max.Y)
                && X87.AboveOrEqual(p.Z, min.Z) && X87.Below(p.Z, max.Z);
            if (!inside)
            {
                i++;
                continue;
            }
            var on = near[i];
            near.RemoveAt(i);
            if (found.Count < MaxStack)
            {
                StackOn(on, near, found);
                i = 0;
            }
        }
    }
}

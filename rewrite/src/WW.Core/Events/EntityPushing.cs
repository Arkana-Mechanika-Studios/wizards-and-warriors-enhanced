using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>What a door's push asks of the world: the clip, the object test, the push list, and where an object is filed.</summary>
// new: names the callees of liftpush_r_, rotpush_r_ and Ent_RestoreObjPositions_ (pushy.c, entity.c) that are not EntityPushing's own
public interface IDoorPushSeams
{
    /// <summary>Clips a segment against the world, not sliding, no step up, skipping the door's own model (-1 none).</summary>
    // orig: collide_seg2world_ (collide.c); g_collSkipModel is the skip
    // C: ecx and both stack words are 0
    ClipResult Clip(Vec3 from, Vec3 to, int skipModel);

    /// <summary>Tests an object against the others and stops its collision base at the first it meets; the hit word is the answer.</summary>
    // orig: ObjectCollision_nof_ (obj_phys.c); C#: ObjectCollider.Stop
    // C: ebx is 0: not on a tile
    int Stop(WorldObject moving, Vec3 baseBefore);

    /// <summary>Adds an object to the push list once.</summary>
    // orig: push_addpushlist_ (pushy.c)
    void AddToPushList(WorldObject o);

    /// <summary>Takes the object out of the grid cell of <paramref name="at"/>.</summary>
    // orig: RemOList_ (olist.c); C#: ObjectGrid.Remove
    void Unfile(WorldObject o, Vec3 at);

    /// <summary>Puts the object's collision base over <paramref name="at"/>.</summary>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); C#: WorldObject.SetCollisionBase
    void SetBase(WorldObject o, Vec3 at);

    /// <summary>Puts the object first in the grid cell of <paramref name="at"/>.</summary>
    // orig: AddOList_ (olist.c); C#: ObjectGrid.Add
    void File(WorldObject o, Vec3 at);

    /// <summary>Registers an object that is not a creature on the terrain tile or BSP leaf under <paramref name="at"/>.</summary>
    // orig: Terrain_MoveObject_ (terrain.c); C#: TerrainRegistry.Move
    void MoveOnTerrain(WorldObject o, Vec3 at);

    /// <summary>A moved creature's mount follows it.</summary>
    // orig: SetMonsterMount_ (monster.c)
    void Mount(int slot);
}

/// <summary>
/// The objects in a moving door's way: a sliding door or lift pushes them along its axis (or carries what stands on it), a turning one turns them with it.
/// A creature or prop that cannot be pushed far enough stops the door; an item is put aside instead.
/// </summary>
/// <param name="world">The objects, the grid and the hit words' objects.</param>
/// <param name="seams">The world outside the push.</param>
/// <param name="movers">The collision of a BSP whose entity moves.</param>
/// <param name="hulls">The hull sizes the model test grows the model by.</param>
// orig: MoveEntity_ (entity.c): the loop over the grid; as the original behaves (no C exists)
public sealed class EntityPushing(ObjectWorld world, IDoorPushSeams seams, Func<BspEntities, BspMover> movers, ClipHullSizes hulls) : IEntityPushSeams
{
    private const byte CreatureKind = 0x20, ItemKind = 0x40, PropKind = 0x08;
    private const byte NotPushed = 0x20;             // object_flags bit: the door passes it by
    private const byte FlagsKept = 0x7F;
    private const int Turns = 2;
    private const int Dying = 3;
    private const float BspScale = 0.0625f, WorldScale = 16f;
    // orig: MoveEntity_ (entity.c); the doubles 0.0625 and 16.0
    private const double HeightToBsp = 0.0625, StepToWorld = 16.0;
    // orig: liftpush_r_ (pushy.c); the floats 0.03125 and 2,048
    private const double SmallestAside = 0.03125, AsideReach = 2048.0;
    private const int PlaneHit = 1, HeadHit = 2, Caught = 3;
    private const int NoModel = -1;

    private readonly List<(WorldObject Object, Vec3 Place)> _recorded = [];
    private int _skipModel = NoModel;
    private Vec3 _center;

    /// <inheritdoc/>
    // orig: MoveEntity_ (entity.c); as the original behaves; g_EntityStopFlag is the outcome's stop
    // C: the cells are walked z outside, x inside, as OListHeadXZ_ files them; the next object is read after a push, so it follows the pushed one's new links
    public PushOutcome Push(EntityPush push)
    {
        _center = push.Center;
        _recorded.Clear();
        Record(push.Center);
        var stop = false;
        var (cx, cz) = ObjectGrid.CellOf(push.Center);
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
                for (var k = head; k is not null; k = k.GridNext)
                {
                    if (k.CarryMark is not null || X87.BitsBelow(k.ModelRadius, 1f) || (k.ObjectFlags & NotPushed) != 0)
                    {
                        continue;
                    }
                    k.CarryMark = k;
                    var met = push.Entity.Type == Turns ? TurnOne(push, k, ref stop) : SlideOne(push, k);
                    if (met is { } blocker)
                    {
                        return Blocked(blocker, stop);
                    }
                }
            }
        }
        return stop ? PushOutcome.MovesAndStops : PushOutcome.Clear;
    }

    // orig: MoveEntity_ (entity.c); the ways out after a failed push: the creature is marked crushed; an untargetable one does not stop the door
    private static PushOutcome Blocked(WorldObject blocker, bool stop)
    {
        if (Body(blocker) is { } c)
        {
            c.AiFlags |= CreatureFlags.Crushed;
            if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
            {
                return stop ? PushOutcome.Stopped : PushOutcome.Held;
            }
        }
        return PushOutcome.Stopped;
    }

    // orig: MoveEntity_ (entity.c); the turning entity: the object turned about the pivot, pushed by what the turn moves it
    // C: the found point is turned back by the transposed step, then forward again; the step goes through Bsp2WorldTrans_, which adds the BSP's origin to it
    private WorldObject? TurnOne(EntityPush push, WorldObject k, ref bool stop)
    {
        if (Standing(push.Entities, k) is not var (place, height))
        {
            return null;
        }
        var e = push.Entity;
        var back = push.Turn.Transposed();
        var turned = VectorMath.Sum(VectorMath.Rotate(VectorMath.Delta(e.Pivot, place), back), e.Pivot);
        var hit = HitModel(push.Entities, e.Model, ref place, VectorMath.Delta(place, turned), height, push.Hull, e.Type);
        if (hit <= 0)
        {
            return null;
        }
        if (hit == Caught)
        {
            if (Body(k) is { } c)
            {
                c.AiFlags |= CreatureFlags.Crushed;
                stop |= (c.AiFlags & CreatureFlags.Untargetable) == 0;
            }
            else
            {
                stop = true;
            }
        }
        var v = VectorMath.Rotate(VectorMath.Delta(e.Pivot, place), push.Turn);
        var step = new Vec3((float)((double)e.Pivot.X + v.X - place.X), (float)((double)e.Pivot.Y + v.Y - place.Y), (float)((double)e.Pivot.Z + v.Z - place.Z));
        _skipModel = e.Model;
        var pushed = Turn(k, ToWorld(push.Entities, step));
        _skipModel = NoModel;
        return pushed ? null : k;
    }

    // orig: MoveEntity_ (entity.c); the sliding entity: what stands on it rides with it, what is in its way is pushed by
    // the rest of the step after they meet; a failed push puts back every object recorded before the loop
    private WorldObject? SlideOne(EntityPush push, WorldObject k)
    {
        if (Standing(push.Entities, k) is not var (place, height) || !InBounds(place, height, push.Min, push.Max))
        {
            return null;
        }
        var e = push.Entity;
        var saved = place;
        var hit = HitModel(push.Entities, e.Model, ref place, new Vec3(0f, -1f, 0f), 0f, push.Hull, e.Type);
        place = saved;
        float amount;
        if (hit > 0)
        {
            amount = (float)((double)push.Delta * StepToWorld);
        }
        else
        {
            var delta = With(default, e.Axis, push.Delta);
            hit = HitModel(push.Entities, e.Model, ref place, new Vec3(-delta.X, -delta.Y, -delta.Z), height, push.Hull, e.Type);
            if (hit <= 0)
            {
                return null;
            }
            amount = (float)(((double)push.Delta - ((double)Get(saved, e.Axis) - Get(place, e.Axis))) * StepToWorld);
        }
        _skipModel = e.Model;
        var pushed = Lift(k, e.Axis, amount);
        if (!pushed)
        {
            Restore();
        }
        _skipModel = NoModel;
        return pushed ? null : k;
    }

    // orig: MoveEntity_ (entity.c); which objects a door meets: a creature that is in use, not dying and riding nothing, by its feet and its
    // height in BSP units; an item or a prop by its place, with no height; anything else is passed by
    private static (Vec3 Place, float Height)? Standing(BspEntities bsp, WorldObject k)
    {
        var kind = (byte)(k.ObjectTag >> 24);
        if ((kind & CreatureKind) != 0)
        {
            var c = k.Creature!;
            if (c.InUse == 0 || c.DeathState >= Dying || c.Riding != -1)
            {
                return null;
            }
            return (ToBsp(bsp, c.Position), (float)(c.Height * HeightToBsp));
        }
        return (kind & ItemKind) != 0 || (kind & PropKind) != 0 ? (ToBsp(bsp, k.Position), 0f) : null;
    }

    /// <summary>Pushes an object by <paramref name="amount"/> along <paramref name="axis"/>, and what it meets in turn; false when it could not go all the way.</summary>
    // orig: liftpush_r_ (pushy.c); as the original behaves (no C exists); tests: function tests (EntityPushing adapters)
    // C: an item that would end in solid is put aside instead, away from the door's middle across the axis; an item pushes nothing on
    public bool Lift(WorldObject o, int axis, float amount)
    {
        var (creature, start, offset) = Take(o);
        var clip = seams.Clip(start, With(start, axis, (float)((double)Get(start, axis) + amount)), _skipModel);
        bool moved;
        if (clip.EndsInSolid)
        {
            moved = IsItem(o) && Aside(o, start, offset, axis);
        }
        else if (!Fits(creature, clip.End))
        {
            moved = false;
        }
        else
        {
            var target = VectorMath.Sum(clip.End, offset);
            o.CollisionBase = target;
            seams.AddToPushList(o);
            moved = IsItem(o) || LiftOn(o, axis, amount, target);
        }
        Settle(o, creature, offset);
        return moved;
    }

    // orig: liftpush_r_ (pushy.c); its loop: stop at the next object, push it by what is left, then try the whole move again
    // C: what is left is the amount less what the stop let through, unrounded until it is stored
    private bool LiftOn(WorldObject o, int axis, float amount, Vec3 target)
    {
        while (true)
        {
            o.CollisionBase = target;
            var before = With(target, axis, (float)((double)Get(target, axis) - amount));
            var hit = seams.Stop(o, before);
            if (hit <= 0)
            {
                return true;
            }
            amount = (float)((double)amount - ((double)Get(o.CollisionBase, axis) - Get(before, axis)));
            if (!Lift(world.HitObject(hit)!, axis, amount))
            {
                return false;
            }
        }
    }

    // orig: liftpush_r_ (pushy.c);: an item put aside, 2,048 units past its distance from the door's middle
    // C: VectorMagnitude_'s length is compared unrounded (jbe: a NaN is not far enough) and stored as a float for the scale; the second clip's answer is not read
    private bool Aside(WorldObject o, Vec3 start, Vec3 offset, int axis)
    {
        var away = With(VectorMath.Delta(_center, start), axis, 0f);
        var length = VectorMath.Magnitude(away);
        if (!X87.Above(length, SmallestAside))
        {
            return false;
        }
        var reach = (float)((double)(float)length + AsideReach);
        var clip = seams.Clip(start, VectorMath.Sum(VectorMath.Scale(VectorMath.Normalized(away), reach), start), _skipModel);
        o.CollisionBase = VectorMath.Sum(clip.End, offset);
        return true;
    }

    /// <summary>Pushes an object by <paramref name="move"/>, and what it meets in turn; false when it could not go all the way.</summary>
    // orig: rotpush_r_ (pushy.c); as the original behaves (no C exists); tests: function tests (EntityPushing adapters)
    // C: an item that would end in solid stays; an item pushes nothing on
    public bool Turn(WorldObject o, Vec3 move)
    {
        var (creature, start, offset) = Take(o);
        var clip = seams.Clip(start, VectorMath.Sum(start, move), _skipModel);
        var moved = false;
        if (!clip.EndsInSolid && Fits(creature, clip.End))
        {
            var target = VectorMath.Sum(clip.End, offset);
            o.CollisionBase = target;
            seams.AddToPushList(o);
            moved = IsItem(o) || TurnOn(o, move, target);
        }
        Settle(o, creature, offset);
        return moved;
    }

    // orig: rotpush_r_ (pushy.c); its loop: stop at the next object, push it by what is left, then try the whole move again
    // C: what the stop let through is stored as a float before it comes off the move
    private bool TurnOn(WorldObject o, Vec3 move, Vec3 target)
    {
        while (true)
        {
            o.CollisionBase = target;
            var before = VectorMath.Delta(move, target);
            var hit = seams.Stop(o, before);
            if (hit <= 0)
            {
                return true;
            }
            move = VectorMath.Delta(VectorMath.Delta(before, o.CollisionBase), move);
            if (!Turn(world.HitObject(hit)!, move))
            {
                return false;
            }
        }
    }

    // orig: liftpush_r_, rotpush_r_ (pushy.c); their start: out of the grid, from a creature's place or the object's, the base's offset kept
    private (Creature? Creature, Vec3 Start, Vec3 Offset) Take(WorldObject o)
    {
        var creature = Body(o);
        var start = creature?.Position ?? o.Position;
        seams.Unfile(o, start);
        return (creature, start, VectorMath.Delta(start, o.CollisionBase));
    }

    // orig: liftpush_r_, rotpush_r_ (pushy.c); a creature needs room for its body over the new place
    private bool Fits(Creature? creature, Vec3 at) =>
        creature is null || !seams.Clip(at, at with { Y = (float)((double)at.Y + creature.Height) }, _skipModel).EndsInSolid;

    // orig: liftpush_r_, rotpush_r_ (pushy.c); their end: back into the grid where the base got to
    private void Settle(WorldObject o, Creature? creature, Vec3 offset)
    {
        var end = VectorMath.Delta(offset, o.CollisionBase);
        if (creature is not null)
        {
            creature.Position = end;
            Refile(o, creature, end);
            return;
        }
        o.Position = end;
        Refile(o, null, end);
    }

    // orig: liftpush_r_ (pushy.c), Ent_RestoreObjPositions_ (entity.c); the object filed again at its new place
    private void Refile(WorldObject o, Creature? creature, Vec3 at)
    {
        if (creature is null)
        {
            o.ObjectFlags &= FlagsKept;
            seams.MoveOnTerrain(o, at);
        }
        seams.SetBase(o, at);
        seams.File(o, at);
        if (creature is not null && creature.Mount != -1)
        {
            seams.Mount((int)(o.ObjectTag & ObjectRef.IndexMask));
        }
    }

    // orig: Ent_RecordObjPositions_ (entity.c); as the original behaves: every object of the nine cells round the door's middle, z outside, x inside
    private void Record(Vec3 center)
    {
        var (cx, cz) = ObjectGrid.CellOf(center);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if (z is < 0 or >= ObjectGrid.Size || x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = world.Grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    _recorded.Add((o, Body(o)?.Position ?? o.Position));
                }
            }
        }
    }

    // orig: Ent_RestoreObjPositions_ (entity.c); as the original behaves: each recorded object put back where it was, a rider's mount seated (Refile);
    // tests: WW.FunctionTests Faith1Adapters
    private void Restore()
    {
        foreach (var (o, place) in _recorded)
        {
            var creature = Body(o);
            seams.Unfile(o, creature?.Position ?? o.Position);
            if (creature is not null)
            {
                creature.Position = place;
            }
            else
            {
                o.Position = place;
            }
            Refile(o, creature, place);
        }
        _recorded.Clear();
    }

    // orig: entobj_inbounds_ (entity.c); as the original behaves
    // C: the head (the place raised by the height) must not lie below the box, the feet not above it; jae then jbe: a NaN fails the first, passes the second
    private static bool InBounds(Vec3 place, float height, Vec3 min, Vec3 max)
    {
        var head = place with { Y = (float)((double)place.Y + height) };
        for (var axis = 0; axis < 3; axis++)
        {
            if (!X87.AboveOrEqual(Get(head, axis), Get(min, axis)) || !X87.BelowOrEqual(Get(place, axis), Get(max, axis)))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// A segment from <paramref name="point"/> by <paramref name="move"/> against one model: 1 when it meets a plane (the point is moved there), else 2 when the
    /// segment from <paramref name="height"/> higher does (the point is moved there, less the height), else for a turning entity 3 when the column from the
    /// first segment's end up to the height starts or ends in the model; -1 when a segment starts inside solid, 0 when nothing is met.
    /// </summary>
    // orig: entobj_hitmodel_ (bsp_phys.c); as the original behaves; ep_SetMoveBounds_, ep_BSPModelInBounds_, ep_HitBSPModel_ and
    // ep_GetPlaneHitPt_ are BspMover's; a turning entity skips the bounds tests
    private int HitModel(BspEntities bsp, int model, ref Vec3 point, Vec3 move, float height, int hull, int type)
    {
        var mover = movers(bsp);
        var from = point;
        var to = VectorMath.Sum(from, move);
        var firstEnd = to;
        if (type == Turns || BspMover.ModelInBox(mover.Models[model], BspMover.MoveBox(from, to, hulls.MovePadding), hulls[hull]))
        {
            var plane = mover.HitModel(model, hull, from, to, out _);
            if (plane == BspMover.StartPlane)
            {
                return BspMover.StartPlane;
            }
            if (plane >= 0)
            {
                point = mover.PlaneHit(model, mover.Hull.Planes[plane], from, to, out _);
                return PlaneHit;
            }
        }
        from = point with { Y = (float)((double)point.Y + height) };
        to = VectorMath.Sum(from, move);
        if (type != Turns && !BspMover.ModelInBox(mover.Models[model], BspMover.MoveBox(from, to, hulls.MovePadding), hulls[hull]))
        {
            return 0;
        }
        var second = mover.HitModel(model, hull, from, to, out _);
        if (second == BspMover.StartPlane)
        {
            return BspMover.StartPlane;
        }
        if (second >= 0)
        {
            var hit = mover.PlaneHit(model, mover.Hull.Planes[second], from, to, out _);
            point = hit with { Y = (float)((double)hit.Y - height) };
            return HeadHit;
        }
        if (type != Turns)
        {
            return 0;
        }
        var column = firstEnd with { Y = (float)((double)firstEnd.Y + height) };
        return mover.HitModel(model, hull, firstEnd, column, out _) >= 0 ? Caught : 0;
    }

    private static Creature? Body(WorldObject o) => ((o.ObjectTag >> 24) & CreatureKind) != 0 ? o.Creature! : null;

    private static bool IsItem(WorldObject o) => ((o.ObjectTag >> 24) & ItemKind) != 0;

    // orig: World2BspTrans_ (bspfile.c); the difference rounded, then VectorScale_ by 1/16
    private static Vec3 ToBsp(BspEntities bsp, Vec3 p) => VectorMath.Scale(VectorMath.Delta(bsp.Origin, p), BspScale);

    // orig: Bsp2WorldTrans_ (bspfile.c); VectorScale_ by 16, then the origin added
    private static Vec3 ToWorld(BspEntities bsp, Vec3 v) => VectorMath.Sum(bsp.Origin, VectorMath.Scale(v, WorldScale));

    private static float Get(Vec3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    private static Vec3 With(Vec3 v, int axis, float value) => axis switch { 0 => v with { X = value }, 1 => v with { Y = value }, _ => v with { Z = value } };
}

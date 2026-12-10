using WW.Core.Collision;

namespace WW.Core.Events;

/// <summary>An entity of a BSP: a door, a lift, a turning part, bound to one of the BSP's models.</summary>
// orig: SetRuntimeEntities_ (bspfile.c): the 92-byte BSPENTITY records (bspfile.h)
public sealed class BspEntity
{
    /// <summary>+0, d6type: 0 none, 1 slides, 2 turns, 3 a light.</summary>
    public int Type;

    /// <summary>+4, d6axis: the axis it slides along or turns about (0 x, 1 y, 2 z).</summary>
    public int Axis;

    /// <summary>+8, d6maxmove: the far end of its track; for a turning one +-1,024 is a whole turn that never ends.</summary>
    public float MaxMove;

    /// <summary>+0xC, d6entid: the id the event code names it by.</summary>
    public int EntityId;

    /// <summary>+0x10: its model.</summary>
    public int Model;

    /// <summary>+0x14, d6flags.</summary>
    public int Flags;

    /// <summary>+0x18, d6rotx/y/z: the point a turning one turns about.</summary>
    public Vec3 Pivot;

    /// <summary>+0x24: the angle a turning one stands at.</summary>
    public float Angle;

    /// <summary>+0x28: its rotation, rebuilt from <see cref="Angle"/>.</summary>
    public Mat3 Matrix = Mat3.Identity;

    /// <summary>What a turning one's rounded steps fell short of on short frames (<see cref="DoorMover.KeepsFraction"/>); not saved.</summary>
    // new: the turn's kept fraction (D-Q14, G13: fixed in both modes)
    public float Fraction;
}

/// <summary>The entities of one BSP and the models they move: what the BSP's collision sees (<see cref="BspMover.Models"/>), kept up to date by each move.</summary>
/// <param name="entities">The entity table, with the closing entry of model 0.</param>
/// <param name="lookup">Each entity id's entry, -1 none (4,096 ids).</param>
/// <param name="models">The BSP's models as its collision holds them; a move replaces an entry.</param>
/// <param name="origin">The BSP's place in the world.</param>
// orig: SetRuntimeEntities_ (bspfile.c); what it leaves in the BSPFILE's entities, entlookup and models (bspfile.h)
public sealed class BspEntities(BspEntity[] entities, short[] lookup, PlacedModel[] models, Vec3 origin)
{
    /// <summary>The entity table.</summary>
    public BspEntity[] Entities { get; } = entities;

    /// <summary>Each id's entry.</summary>
    public short[] Lookup { get; } = lookup;

    /// <summary>The models.</summary>
    public PlacedModel[] Models { get; } = models;

    /// <summary>The BSP's place in the world.</summary>
    public Vec3 Origin { get; } = origin;
}

/// <summary>What a door's move asks of the objects in its way: the box it sweeps, in the BSP's units, and its middle in the world.</summary>
/// <param name="Entities">The BSP.</param>
/// <param name="Entity">The entry moved.</param>
/// <param name="Min">The swept box's smallest corner.</param>
/// <param name="Max">Its largest.</param>
/// <param name="Center">The model's middle in the world (<c>g_entCenter</c>).</param>
/// <param name="Delta">The step on the entity's axis.</param>
/// <param name="Turn">The step as a rotation.</param>
/// <param name="Hull">The hull the objects' tests use (MoveEntity_'s fourth argument).</param>
// new: the inputs of MoveEntity_'s loop over the objects of the grid (OListXZ_, entobj_hitmodel_, liftpush_r_, rotpush_r_): C# EntityPushing
// orig: _g_entCenter (entity.c); the middle
public readonly record struct EntityPush(BspEntities Entities, BspEntity Entity, Vec3 Min, Vec3 Max, Vec3 Center, float Delta, Mat3 Turn, int Hull);

/// <summary>What the objects in a door's way did.</summary>
// orig: MoveEntity_ (entity.c): the loop's three ways out
public enum PushOutcome
{
    /// <summary>Nothing stopped it: the door moves.</summary>
    Clear,

    /// <summary>A creature it could not push stopped it: it does not move this step and turns back (<c>g_EntityStopFlag</c>).</summary>
    Stopped,

    /// <summary>A creature that may not stop doors was in the way: it does not move this step, and does not turn back.</summary>
    Held,

    /// <summary>Everything in the way was pushed, but one was caught inside the turning model: it moves, and turns back (<c>g_EntityStopFlag</c>).</summary>
    MovesAndStops,
}

/// <summary>The objects in a moving door's way: the walk's world says who is there and pushes them.</summary>
// orig: MoveEntity_ (entity.c), OListXZ_ (olist.c), OListHeadXZ_ (olist.c), entobj_hitmodel_ (bsp_phys.c)
// orig: liftpush_r_, rotpush_r_ (pushy.c); C# EntityPushing
public interface IEntityPushSeams
{
    /// <summary>Pushes or meets what is in the swept box.</summary>
    PushOutcome Push(EntityPush push);
}

/// <summary>Moves a BSP entity along its track: a door slides along its axis between 0 and its far end, or turns about its pivot.</summary>
// orig: MoveEntity_ (entity.c); as the original behaves (no C exists); tests: EventAdapters (function tests)
public sealed class DoorMover(TrigTables trig, ClipHullSizes hulls, IEntityPushSeams objects)
{
    /// <summary>Bit 31 of the answer: the move reached the far end (<c>MaxMove</c>).</summary>
    public const int ReachedFar = unchecked((int)0x80000000);

    /// <summary>Bit 30: the move reached the near end (0).</summary>
    public const int ReachedNear = 0x40000000;

    /// <summary>Mode 2 reads where the track stands; 3 puts it there; 1 moves toward the far end, 0 back.</summary>
    public const int Read = 2, Place = 3, Open = 1, Close = 0;

    private const int Slides = 1, Turns = 2;
    private const float WholeTurn = 1024f;
    private const int AngleMask = 0x3FF;
    private const float BspToWorld = 16f;

    /// <summary>
    /// The frame is shorter than the design frame (<see cref="EventWorld.ShortFrame"/>): a turning entity keeps the part of its step the rounding drops and
    /// adds it to the next. Off (the original): the step is rounded alone, so a slow turn (speed 2) never moves on frames under 12.5 ms.
    /// </summary>
    // new: D-Q14, G13 (the Colosseum's turning room), fixed in both modes; off on frames of 45 ms or more, so the original's recordings are untouched
    public bool KeepsFraction { get; set; }

    /// <summary>Moves entity id <paramref name="id"/> of <paramref name="bsp"/> by <paramref name="step"/> in <paramref name="mode"/>; hull <paramref name="hull"/> sizes the objects' box.</summary>
    // orig: MoveEntity_ (entity.c)
    public EntityMove Move(BspEntities bsp, int id, float step, int hull, int mode)
    {
        var index = bsp.Lookup[id];
        if (index < 0)
        {
            return new EntityMove(-1, 0f, false);           // the original's "unknown entity" debug message; its answer has the sign bit
        }
        var e = bsp.Entities[index];
        var model = bsp.Models[e.Model];
        if (mode == Read)
        {
            return new EntityMove(0, e.Type == Turns ? e.Angle : Get(model.Origin, e.Axis), false);
        }
        if (mode == Place)
        {
            if (e.Type == Turns)
            {
                e.Angle = step;
                e.Matrix = Rotate(Mat3.Identity, e.Axis, X87.Chop(e.Angle));
                Store(bsp, e, model);
                return new EntityMove(0, e.Angle, false);
            }
            Store(bsp, e, model with { Origin = With(model.Origin, e.Axis, step) });
            return new EntityMove(0, step, false);
        }

        var flags = 0;
        float delta;
        var full = false;
        float at;
        if (e.Type != Turns)
        {
            at = Get(model.Origin, e.Axis);
            delta = Track(e.MaxMove, at, step, mode, ref flags);
        }
        else
        {
            at = e.Angle;
            if (e.MaxMove == WholeTurn)
            {
                full = true;
                delta = step;
            }
            else if (e.MaxMove == -WholeTurn)
            {
                full = true;
                delta = -step;
            }
            else
            {
                delta = Track(e.MaxMove, e.Angle, step, mode, ref flags);
            }
            delta = Rounded(e, delta, flags);
            if (delta == 0f)
            {
                return new EntityMove(flags, 0f, false);     // C: the out parameter keeps the 0 stored at entry
            }
        }

        var outcome = objects.Push(Sweep(bsp, e, model, delta, hull));
        if (outcome is PushOutcome.Stopped or PushOutcome.Held)
        {
            return new EntityMove(flags, at, outcome == PushOutcome.Stopped);
        }
        var stopped = outcome == PushOutcome.MovesAndStops;
        if (e.Type == Turns)
        {
            e.Angle = (float)((double)delta + e.Angle);
            if (full)
            {
                e.Angle = X87.Chop(e.Angle) & AngleMask;
            }
            e.Matrix = Rotate(Mat3.Identity, e.Axis, X87.Chop(e.Angle));
            Store(bsp, e, model with { Origin = default });
            return new EntityMove(flags, e.Angle, stopped);
        }
        var moved = (float)((double)delta + at);
        Store(bsp, e, model with { Origin = With(model.Origin, e.Axis, moved) });
        return new EntityMove(flags, moved, stopped);
    }

    // the step on the axis, cut at either end of the track [0, maxmove]; a negative far end runs the other way
    // C: the sum at + step stays in the register (53 bits) for the compare; fcomp against maxmove or 0 with the original's jb / ja; an end reached sets its bit
    private static float Track(float maxMove, float at, float step, int mode, ref int flags)
    {
        var towardMinus = maxMove < 0f;
        if (mode == Open)
        {
            var d = towardMinus ? -step : step;
            var sum = (double)at + d;
            var reached = towardMinus ? !(sum > maxMove) : !(sum < maxMove);
            if (reached)
            {
                flags = ReachedFar;
                return (float)((double)maxMove - at);
            }
            return d;
        }
        if (mode == Close)
        {
            var d = towardMinus ? step : -step;
            var sum = (double)at + d;
            var reached = towardMinus ? !(0.0 > sum) : !(0.0 < sum);
            if (reached)
            {
                flags = ReachedNear;
                return -at;
            }
            return d;
        }
        return 0f;
    }

    // a turning entity's step rounded to whole units
    // orig: MoveEntity_ (entity.c); the turn's floor(step + 0.5)
    // BUG D-Q14/G13 (fixed in both modes, RuleSwitches.Notes): on short frames the rounding drops the whole step; the fraction is kept until an end
    private float Rounded(BspEntity e, float delta, int flags)
    {
        var raw = KeepsFraction && flags == 0 ? delta + e.Fraction : delta;
        var rounded = (float)X87.Floor(raw + 0.5);
        e.Fraction = KeepsFraction && flags == 0 ? raw - rounded : 0f;
        return rounded;
    }

    // the box the move sweeps (the model's box grown by the hull and the move's padding, stretched by the step) and the model's middle in the world
    private EntityPush Sweep(BspEntities bsp, BspEntity e, PlacedModel model, float delta, int hull)
    {
        var size = hulls[hull];
        var pad = hulls.MovePadding;
        var lo = Add(size.Mins, model.Mins);
        var hi = Add(size.Maxs, model.Maxs);
        var origin = Get(model.Origin, e.Axis);
        lo = With(lo, e.Axis, (float)((double)origin + Get(lo, e.Axis)));
        hi = With(hi, e.Axis, (float)((double)origin + Get(hi, e.Axis)));
        if (0f < delta)
        {
            hi = With(hi, e.Axis, (float)((double)delta + Get(hi, e.Axis)));
        }
        else
        {
            lo = With(lo, e.Axis, (float)((double)delta + Get(lo, e.Axis)));
        }
        lo = Add(lo, pad.Mins);
        hi = Add(hi, pad.Maxs);
        var half = new Vec3((float)((double)(float)((double)model.Maxs.X - model.Mins.X) * 0.5), (float)((double)(float)((double)model.Maxs.Y - model.Mins.Y) * 0.5),
            (float)((double)(float)((double)model.Maxs.Z - model.Mins.Z) * 0.5));
        var middle = Add(model.Mins, half);
        var center = new Vec3((float)((double)bsp.Origin.X + (float)((double)middle.X * BspToWorld)), (float)((double)bsp.Origin.Y + (float)((double)middle.Y * BspToWorld)),
            (float)((double)bsp.Origin.Z + (float)((double)middle.Z * BspToWorld)));
        return new EntityPush(bsp, e, lo, hi, center, delta, Rotate(Mat3.Identity, e.Axis, X87.Chop(delta)), hull);
    }

    // the collision's copy of the model: where it stands, and for a turning one its pivot and matrix
    private static void Store(BspEntities bsp, BspEntity e, PlacedModel model) =>
        bsp.Models[e.Model] = model with { Turns = e.Type == Turns, Pivot = e.Pivot, Turn = e.Matrix, Moves = e.Type > 0 };

    // C: Mat3_RotateX_ / _Y_ / _Z_ by the axis; another axis leaves the matrix
    private Mat3 Rotate(Mat3 m, int axis, int angle) => axis switch
    {
        0 => trig.TurnX(m, angle),
        1 => trig.TurnY(m, angle),
        2 => trig.TurnZ(m, angle),
        _ => m,
    };

    private static float Get(Vec3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    private static Vec3 With(Vec3 v, int axis, float value) => axis switch { 0 => v with { X = value }, 1 => v with { Y = value }, _ => v with { Z = value } };

    private static Vec3 Add(Vec3 a, Vec3 b) => new((float)((double)a.X + b.X), (float)((double)a.Y + b.Y), (float)((double)a.Z + b.Z));
}

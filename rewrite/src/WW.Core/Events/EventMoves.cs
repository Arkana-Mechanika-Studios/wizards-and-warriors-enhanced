using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>
/// The moves an event makes a creature do: a step towards a nav point (MOVETONAV), a turn towards one (ROTATETONAV), and a teleport to a place of the BSP it
/// stands in (TELEPORT). A creature that rides is never moved.
/// </summary>
// orig: MoveToNavPoint_, RotateToNavPoint_, Teleport_, TeleportMonsterToBase_
// orig: FindValidOBJSpace_ (events.c)
// as the original behaves; tests: WW.FunctionTests Scripts2AdaptersE
public sealed class EventMoves(EventWorld w, IEventDeedSeams seams, IBspTranslationSeams creatureMoves)
{
    private const short NotRiding = -1;
    private const short FloatingSpecies = 0x34;
    private const float StepUpReach = 768f;                  // 0x44400000
    private const byte WalkingMove = 1;
    private const byte CartType = 0x02;
    private const int CartSound = 0x2BA;
    private const float FirstRadius = 128f;                  // 0x43000000
    // orig: Teleport_ (events.c); the double (128.0)
    private const double RadiusStep = 128.0;
    private const float LastRadius = 4096f;                  // 0x45800000

    // orig: FindValidOBJSpace_ (events.c); the three steps of each axis it tries, in this order: _dadd
    private static ReadOnlySpan<float> Steps => [0f, 1f, -1f];

    /// <summary>
    /// A creature takes one frame's step towards <paramref name="at"/>: its path is dropped, it moves by its speed times the frame over the update rate (at
    /// most the distance left, measured from its object's collision base), turns that way when asked, and the world's move settles it.
    /// </summary>
    // orig: MoveToNavPoint_ (events.c); as the original behaves. The nav point's index (the second stack word) is never read
    // C: +0xA8 is not cleared here (TeleportMonsterToBase_ clears it); species 0x34 is made to float; a cart type that rolls (death state 2) starts its sound
    public void MoveToNavPoint(int who, Vec3 at, float speed, bool turn)
    {
        if (!Movable(who, out var c))
        {
            return;
        }
        c.PathWait = 0;
        Array.Clear(c.PathState);
        var body = w.Objects.CreatureObjects[who];
        var direction = VectorMath.Normalized(VectorMath.Delta(body.CollisionBase, at));
        var step = (float)((double)w.FrameMs * speed / w.UpdateRate);
        var left = PartyOrders.Distance(body.CollisionBase, at);
        if (step > left)
        {
            step = left;
        }
        var from = c.Position;
        c.Position = VectorMath.Sum(c.Position, VectorMath.Scale(direction, step));
        if ((c.AiFlags & CreatureFlags.RideableAnimal) != 0)
        {
            c.Position = seams.Ground.AdjustBase(c.Position, 0f);
        }
        if (c.Species == FloatingSpecies)
        {
            c.Flags |= Physics.MoveFlags.Levitate;
        }
        if (turn)
        {
            seams.Rotate(who, CreatureMotion.Heading(X87.Chop(from.X), X87.Chop(from.Z), X87.Chop(c.Position.X), X87.Chop(c.Position.Z)));
        }
        seams.WorldMove(who, from, StepUpReach, WalkingMove);
        seams.AfterPush(w.MultiPlayer && w.Controller);
        if (c.Mount != NotRiding)
        {
            seams.MarkMount(c.Mount);
            creatureMoves.Mount(who);
        }
        creatureMoves.SyncCreatureObject(who);
        if (c.Type is { } type && (type.KindFlags & CartType) != 0 && c.DeathState == DeathStates.Mount)
        {
            seams.CartSound(who, CartSound);
        }
        creatureMoves.TellTranslate(who);
    }

    /// <summary>A creature turns to face <paramref name="at"/>, unless it already does.</summary>
    // orig: RotateToNavPoint_ (events.c); as the original behaves
    // C: a ground-hugging creature's goal is put on the floor first (in the caller's vector); the heading is compared with the creature's angle as floats (an
    // unordered compare counts as equal: nothing happens)
    public void RotateToNavPoint(int who, Vec3 at)
    {
        if (!Movable(who, out var c))
        {
            return;
        }
        if ((c.AiFlags & CreatureFlags.RideableAnimal) != 0)
        {
            at = seams.Ground.AdjustBase(at, 0f);
        }
        var heading = CreatureMotion.Heading(X87.Chop(c.Position.X), X87.Chop(c.Position.Z), X87.Chop(at.X), X87.Chop(at.Z));
        if (X87.Equal(heading, c.Angle))
        {
            return;
        }
        seams.Rotate(who, heading);
        if (c.Mount != NotRiding)
        {
            creatureMoves.Mount(who);
        }
        creatureMoves.SyncCreatureObject(who);
        creatureMoves.TellTranslate(who);
    }

    /// <summary>
    /// A creature standing in BSP slot <paramref name="bsp"/> (-1: outdoors) is put at <paramref name="at"/>, raised by its model's half height, nudged to the
    /// nearest room for it (radii 256, 384, ... 4,096), settled on the floor but not below the place asked.
    /// </summary>
    // orig: Teleport_ (events.c); as the original behaves
    // C: a creature elsewhere than in that BSP is not moved; the radius is compared as the float's bits (a signed compare: all radii here are positive)
    public void Teleport(int who, int bsp, Vec3 at)
    {
        if (!Movable(who, out var c) || seams.Areas.AreaAt(c.Position) != bsp)
        {
            return;
        }
        var body = w.Objects.CreatureObjects[who];
        var p = at with { Y = (float)((double)at.Y + body.ModelLift) };
        var radius = FirstRadius;
        bool found;
        Vec3 offset;
        do
        {
            radius = (float)(radius + RadiusStep);
            found = FindValidObjectSpace(bsp, p, X87.Chop(radius), body.ModelRadius, out offset);
        }
        while (!found && radius < LastRadius);
        if (found)
        {
            p = VectorMath.Sum(p, offset);
        }
        p = seams.Ground.AdjustBase(p, 0f);
        if (X87.Below(p.Y, at.Y))
        {
            p = p with { Y = at.Y };
        }
        TeleportToBase(who, p);
    }

    /// <summary>Puts a creature at a place: its path is dropped, its object follows through the object grid, its walk goal is where it now stands.</summary>
    // orig: TeleportMonsterToBase_ (events.c); as the original behaves
    public void TeleportToBase(int who, Vec3 at)
    {
        var c = w.Creatures[who];
        c.PathCost = 0;
        c.PathWait = 0;
        Array.Clear(c.PathState);
        creatureMoves.LeaveGrid(who);
        c.Position = at;
        creatureMoves.EnterGrid(who);
        creatureMoves.PlaceCollisionBase(who);
        creatureMoves.SyncCreatureObject(who);
        if (c.Mount != NotRiding)
        {
            creatureMoves.Mount(who);
        }
        c.WalkGoal = c.Position;
        c.PathCost = 0;
        if (who == w.CameraMan)
        {
            creatureMoves.ResetSky();
        }
        creatureMoves.TellTranslate(who);
    }

    /// <summary>
    /// Looks for room for an object of a radius around <paramref name="at"/>: every offset of 0, +<paramref name="radius"/> and -<paramref name="radius"/> on z
    /// (outer) and x (inner), the height kept; the first with room is <paramref name="offset"/>.
    /// </summary>
    // orig: FindValidOBJSpace_ (events.c); as the original behaves; ObjectSpaceOK_ (genenc.c) is a seam
    // C: the caller clears the offset, so its y stays 0; when nothing is found the last offset tried is left in it (the caller then does not use it)
    public bool FindValidObjectSpace(int bsp, Vec3 at, int radius, float modelRadius, out Vec3 offset)
    {
        offset = default;
        foreach (var z in Steps)
        {
            foreach (var x in Steps)
            {
                offset = new Vec3(radius * x, 0f, radius * z);
                if (seams.ObjectSpaceOk(VectorMath.Sum(at, offset), modelRadius, bsp))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // a creature slot of the table that is in use and does not ride: the test the three moves begin with
    private bool Movable(int who, out Creature c)
    {
        c = null!;
        if (who < 0)
        {
            return false;
        }
        c = w.Creatures[who];
        return c.InUse != 0 && c.Riding == NotRiding;
    }
}

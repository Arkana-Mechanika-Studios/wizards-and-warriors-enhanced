using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>What the loose objects' physics calls out to.</summary>
// orig: HandlePropPhysics_, HandleItemPhysics_ (wcoll.c); their callees
public interface ILooseObjectSeams
{
    /// <summary>The world's clip of a segment, sliding, with no step-up: where it ends.</summary>
    // orig: collide_seg2world_ (collide.c) seam (slides 1, then 0 and 0)
    Vec3 Clip(Vec3 from, Vec3 to);

    /// <summary>The movement step for one object.</summary>
    // orig: world_move_ (wcoll.c) seam
    void Move(MoveRequest request);

    /// <summary>The pushed props' outside effects, along the push list.</summary>
    // orig: CheckPushyExtObjects_ (objext.c) seam
    void PushedExtensions(List<WorldObject> pushList);
}

/// <summary>
/// The frame's physics of the props and items that lie loose in the world: an object that is falling, or that stands clear of the ground under it, gets a
/// movement step; a prop moved more than half a unit goes on the push list (and off it otherwise). Each pass clears the object's "moved" bit.
/// </summary>
// orig: HandlePropPhysics_, HandleItemPhysics_ (wcoll.c); as the original behaves
public sealed class LooseObjects(ObjectWorld world, Func<(int First, int End)> slots, List<WorldObject> pushList, ILooseObjectSeams seams)
{
    private const byte Held = 0x01, Fixed = 0x08, SkipOnce = 0x10, Moved = 0x40;  // object_flags (+0x74)
    private const byte WalkingAndPhysics = 3, PhysicsOnly = 2;                     // the request's mode
    // orig: HandleItemPhysics_ (wcoll.c); the float and the double
    private const float ItemProbe = -128f;
    private const double ItemClear = 2.0;
    // orig: HandlePropPhysics_ (wcoll.c); the doubles
    private const double PropProbe = -16.0;
    private const double PropPushed = 0.5;

    /// <summary>One frame of the props' physics, in slot order from the level's first object.</summary>
    // orig: HandlePropPhysics_ (wcoll.c); as the original behaves: gTerrObjN read again each turn of the loop
    // C: the network's push message (gMultiPlayer and gController) is not single play's
    public void Props()
    {
        for (var slot = slots().First; slot < slots().End; slot++)
        {
            if (world.TerrainObjects.GetValueOrDefault(slot) is not { } o || !new ObjectRef(o.ObjectTag).IsProp)
            {
                continue;
            }
            if ((o.ObjectFlags & SkipOnce) != 0)
            {
                o.ObjectFlags &= unchecked((byte)~SkipOnce);
                continue;
            }
            if ((o.ObjectFlags & Fixed) != 0)
            {
                continue;
            }
            if (!IsZero(o.PropMass) && NeedsMove(o, (o.State & PhysicsState.InLiquid) != 0, PropProbe, d => !X87.Above(1.0, d)))
            {
                var old = o.Position;
                seams.Move(Request(o));
                if (X87.Above(PartyOrders.Distance(o.Position, old), PropPushed))
                {
                    if (!pushList.Contains(o))
                    {
                        pushList.Add(o);
                    }
                }
                else
                {
                    pushList.Remove(o);
                }
                seams.PushedExtensions(pushList);
            }
            o.ObjectFlags &= unchecked((byte)~Moved);
        }
    }

    /// <summary>One frame of the items' physics, in slot order from the level's first object; an item held (bit 0) is left.</summary>
    // orig: HandleItemPhysics_ (wcoll.c); as the original behaves
    public void Items()
    {
        for (var slot = slots().First; slot < slots().End; slot++)
        {
            if (world.TerrainObjects.GetValueOrDefault(slot) is not { } o || !new ObjectRef(o.ObjectTag).IsItem || (o.ObjectFlags & Held) != 0)
            {
                continue;
            }
            if (NeedsMove(o, false, ItemProbe, d => X87.AboveOrEqual(d, ItemClear)))
            {
                seams.Move(Request(o));
            }
            o.ObjectFlags &= unchecked((byte)~Moved);
        }
    }

    // falling (any bit of the fall time but the sign), or kept from the probe (a prop in liquid), or the ground under the probe's line far enough
    // C: the probe's end is the place lowered by a constant (the item's a float, the prop's a double: both rounded to the float stored)
    private bool NeedsMove(WorldObject o, bool always, double probe, Func<double, bool> clear)
    {
        if (!IsZero(o.FallTime) || always)
        {
            return true;
        }
        var end = seams.Clip(o.Position, o.Position with { Y = (float)(o.Position.Y + probe) });
        return clear(X87.Abs((double)o.Position.Y - end.Y));
    }

    // C: the request on the stack: the old place, the object, a radius of 0, the mode 2, or 3 when the moved bit is clear; the rest unwritten (not read for these modes)
    private static MoveRequest Request(WorldObject o) =>
        new() { OldPosition = o.Position, Object = o, Radius = 0f, Mode = (o.ObjectFlags & Moved) != 0 ? PhysicsOnly : WalkingAndPhysics };

    // test dword, 0x7FFFFFFF: zero of either sign (a NaN is not)
    private static bool IsZero(float value) => value == 0f;
}

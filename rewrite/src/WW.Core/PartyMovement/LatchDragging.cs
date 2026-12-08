using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What dragging a latched body or prop calls outside the rule.</summary>
// new: the boundary of LatchDragging
public interface ILatchSeams
{
    /// <summary>The frame's milliseconds (<c>g_frameMS</c>).</summary>
    int FrameMs { get; }

    /// <summary>The updates a second (<c>gUPDFreq</c>).</summary>
    int UpdateFrequency { get; }

    /// <summary>The member lets go: the network is told.</summary>
    // orig: NetMsg_PCLATCH_ (network.c) seam
    void Lost(int member);

    /// <summary>A body is pulled towards a place.</summary>
    // orig: DragMBody_ (wcoll.c) seam: not ported
    void DragBody(int monster, Vec3 to);

    /// <summary>A prop is pulled towards a place; <paramref name="alone"/>: it carries nothing.</summary>
    // orig: DragProp_ (wcoll.c) seam: not ported
    void DragProp(WorldObject prop, Vec3 to, bool alone);

    /// <summary>A prop of a stack is moved through the world from <paramref name="old"/> to where it now is, in a mode (1 up, 2 settling).</summary>
    // orig: world_move_ (wcoll.c) seam
    void Move(WorldObject prop, Vec3 old, byte mode);

    /// <summary>What a move pushed is listed, told to the network and its outside effects run.</summary>
    // orig: push_addpushlist_ (pushy.c), NetMsg_PUSHPACK_ (network.c), CheckPushyExtObjects_ (objext.c) seams
    void Pushed(WorldObject prop);
}

/// <summary>A party member's hold on a dead body or a prop pulls it along as the member moves, a prop with what rests on it.</summary>
// new: holds DragLatchedBody_ and DragLatchedProp_ of monster.c
public sealed class LatchDragging(CreatureTable table, ObjectWorld world, Pusher pusher, ILatchSeams seams)
{
    private const uint BodyLatch = 0x20000000, PropLatch = 0x08000000;
    private const int Slot = 0xFFFF;
    private const double Margin = 32.0, LetGo = 1024.0, BodyLift = 32.0, SmallestPull = 0.3125;
    private const byte PulledByHand = 0x08, NotPulled = 0x80, Settling = 0x10, MoveUp = 1, MoveSettle = 2;
    private const int CreatureLatched = 0x10000000;

    /// <summary>Pulls what member <paramref name="member"/> holds along: a body or a prop by the latch word.</summary>
    // orig: DragLatchedProp_ (monster.c)
    public void Drag(int member, int latch)
    {
        if ((latch & BodyLatch) != 0)
        {
            DragBody(member, latch);
        }
        else if ((latch & PropLatch) != 0)
        {
            DragProp(member, latch & Slot);
        }
    }

    // orig: DragLatchedBody_ (monster.c)
    // C: the body is held at the member's side, at the sum of the two radii and 32; far (the radii and 1024) or a vanished body lets go; a body below the member rises a frame's worth
    private void DragBody(int member, int latch)
    {
        var mon = latch & Slot;
        var body = table[mon];
        if (body.InUse == 0 || body.DeathState < 1)
        {
            seams.Lost(member);
            return;
        }
        body.AiFlags |= CreatureLatched;
        var me = table[member];
        var reach = Reach(world.CreatureObjects[member], world.CreatureObjects[mon]);
        var held = Held(me, world.CreatureObjects[member], reach);
        var w = PartyOrders.Distance(held, body.Position);
        if (X87.AboveOrEqual(0.0, w))
        {
            return;
        }
        if (!X87.AboveOrEqual((double)reach + LetGo, w))
        {
            seams.Lost(member);
            return;
        }
        var v = VectorMath.Delta(body.Position, held);
        if (X87.Below(body.Position.Y, me.Position.Y))
        {
            var lift = (double)seams.FrameMs * BodyLift / seams.UpdateFrequency;
            v = v with { Y = (float)(lift + v.Y) };
            world.CreatureObjects[mon].FallTime = 0f;
        }
        seams.DragBody(mon, VectorMath.Sum(v, body.Position));
    }

    // orig: DragLatchedProp_ (monster.c)
    // C: the prop is flagged held by hand; what rests on it is lifted first (top down), the stack is dragged from the bottom, each item passing on what it did not move, then
    // C: settled again (the lifted riders lowered); the stack's list is the push code's (MakeObjList_, MakeStackList_r_ are push_MakeObjList_, push_MakeStackList_r_ of the same code)
    private void DragProp(int member, int index)
    {
        if (!world.TerrainObjects.TryGetValue(index, out var prop))
        {
            seams.Lost(member);
            return;
        }
        prop.ObjectFlags = (byte)((prop.ObjectFlags | PulledByHand) & ~NotPulled);
        var reach = Reach(world.CreatureObjects[member], prop);
        var held = Held(table[member], world.CreatureObjects[member], reach);
        var w = PartyOrders.Distance(held, prop.Position);
        if (X87.AboveOrEqual(0.0, w))
        {
            return;
        }
        if (!X87.AboveOrEqual((double)reach + LetGo, w))
        {
            seams.Lost(member);
            return;
        }
        var stack = pusher.StackOf(prop);
        var v = VectorMath.Delta(prop.Position, held);
        var up = v.Y;
        if (stack.Count > 1 && X87.Below(0.0, v.Y))   // fldz, fcomp, jae: a NaN rise lifts
        {
            for (var i = stack.Count - 1; i > 0; i--)
            {
                var p = stack[i];
                var old = p.Position;
                p.Position = p.Position with { Y = (float)((double)p.Position.Y + up) };
                seams.Move(p, old, MoveUp);
                seams.Pushed(p);
            }
        }
        for (var n = 0; n < stack.Count && X87.Above((float)VectorMath.Magnitude(v), (float)SmallestPull); n++)
        {
            var p = stack[n];
            var old = p.Position;
            v = VectorMath.Sum(v, old);
            seams.DragProp(p, v, stack.Count == 1);
            old = old with { Y = p.Position.Y };
            v = VectorMath.Delta(old, p.Position);
        }
        if (stack.Count > 1)
        {
            for (var i = 0; i < stack.Count; i++)
            {
                var p = stack[i];
                p.ObjectFlags |= Settling;
                var old = p.Position;
                if (i > 0 && X87.Below(0.0, up))
                {
                    p.Position = p.Position with { Y = (float)((double)p.Position.Y - up) };
                }
                seams.Move(p, old, MoveSettle);
                seams.Pushed(p);
                p.ObjectFlags |= PulledByHand;
            }
        }
        for (var i = 1; i < stack.Count; i++)
        {
            stack[i].ObjectFlags = (byte)(stack[i].ObjectFlags & ~PulledByHand);
        }
    }

    // the sum of the two radii and 32, stored as a float
    private static float Reach(WorldObject member, WorldObject held) => (float)((double)member.ModelRadius + held.ModelRadius + Margin);

    // where the held thing is pulled to: the member's place and its facing scaled by the reach
    private static Vec3 Held(Creature me, WorldObject body, float reach) => VectorMath.Sum(me.Position, VectorMath.Scale(new Vec3(body.Orientation.M20, body.Orientation.M21, body.Orientation.M22), reach));
}

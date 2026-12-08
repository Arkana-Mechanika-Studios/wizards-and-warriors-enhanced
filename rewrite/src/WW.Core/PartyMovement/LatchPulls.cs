using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What a held body's or prop's pull calls out to.</summary>
// orig: DragMBody_, DragProp_ (wcoll.c); their callees
public interface ILatchPullSeams
{
    /// <summary>The movement step for the pulled object.</summary>
    // orig: world_move_ (wcoll.c) seam
    void Move(MoveRequest request);

    /// <summary>The pushed props' outside effects, along the push list.</summary>
    // orig: CheckPushyExtObjects_ (objext.c) seam
    void PushedExtensions(List<WorldObject> pushList);
}

/// <summary>
/// A held object pulled to a place by the movement step, as the one held (<c>g_latchptr</c>, so that it weighs 1 when pushed): a dead body in one step; a prop
/// lifted 512, carried across and set down, or, alone and run into another prop that may be climbed, lifted over it to the steered member's head first. A
/// pulled prop goes on the push list.
/// </summary>
// orig: DragMBody_, DragProp_ (wcoll.c); as the original behaves
public sealed class LatchPulls(CreatureTable table, ObjectWorld world, List<WorldObject> pushList, Func<int> steered, ILatchPullSeams seams)
{
    private const float Reach = 768f;                // 0x44400000
    // orig: DragProp_ (wcoll.c); the floats
    private const double Lift = 512.0;
    private const double OverHead = -64.0;
    private const byte Up = 0, Across = 1;           // the request's modes
    private const byte Climbable = 0x02;             // the prop type's byte +0x22

    /// <summary>A prop's type byte +0x22, by its terrain slot (through <c>gTerrObjData</c> and <c>Prop</c>).</summary>
    public Func<int, byte> PropKind3 { get; set; } = _ => 0;

    /// <summary>A creature's object, by its slot.</summary>
    public WorldObject BodyOf(int monster) => world.CreatureObjects[monster];

    /// <summary>A dead body is pulled to <paramref name="to"/>, if its creature is in use.</summary>
    // orig: DragMBody_ (wcoll.c); as the original behaves
    // C: the X is moved through the FPU (fld, fstp: a signalling NaN is quieted), Y and Z as dwords; the network's push message is not single play's
    public void Body(WorldObject body, Vec3 to)
    {
        var c = table[body.Slot];
        if (c.InUse == 0)
        {
            return;
        }
        var old = c.Position;
        c.Position = to with { X = X87.LoadStore(to.X) };
        MoveHeld(body, old, Reach, Across);
        seams.PushedExtensions(pushList);
    }

    /// <summary>
    /// A held prop is pulled to <paramref name="to"/>. <paramref name="alone"/> (nothing rests on it): lifted 512, then carried across; if that ran into a
    /// climbable prop and it is climbable itself, it is lifted over the steered member's head, carried again and let down by the member's height; otherwise
    /// it is set down at <paramref name="to"/>'s height. Not alone: carried there in one step.
    /// </summary>
    // orig: DragProp_ (wcoll.c); as the original behaves
    public void Prop(WorldObject prop, Vec3 to, bool alone)
    {
        if (!world.TerrainObjects.ContainsKey(prop.Slot))
        {
            return;
        }
        if (!alone)
        {
            var old = prop.Position;
            prop.Position = to with { X = X87.LoadStore(to.X) };
            MoveHeld(prop, old, 0f, Across);
        }
        else
        {
            var old = prop.Position;
            prop.Position = prop.Position with { Y = (float)(prop.Position.Y + Lift) };
            MoveHeld(prop, old, 0f, Up);
            var hit = Carry(prop, to, 0f);
            if (IsClimbable(prop.Slot) && hit > 0 && ObjectRef.Of(hit).IsProp && IsClimbable(hit & 0xFFFF))
            {
                var member = table[steered()];
                old = prop.Position;
                prop.Position = prop.Position with { Y = (float)((double)member.Height + member.Position.Y + OverHead) };
                MoveHeld(prop, old, Reach, Up);
                Carry(prop, to, Reach);
                old = prop.Position;
                prop.Position = prop.Position with { Y = (float)((double)prop.Position.Y - member.Height) };
                MoveHeld(prop, old, 0f, Up);
            }
            else
            {
                old = prop.Position;
                prop.Position = prop.Position with { Y = to.Y };
                MoveHeld(prop, old, 0f, Up);
            }
        }
        if (!pushList.Contains(prop))
        {
            pushList.Add(prop);
        }
        seams.PushedExtensions(pushList);
    }

    private bool IsClimbable(int slot) => (PropKind3(slot) & Climbable) != 0;

    // carried across to the place's X and Z at its own height; what the move's object test hit
    private int Carry(WorldObject prop, Vec3 to, float radius)
    {
        var old = prop.Position;
        prop.Position = prop.Position with { X = X87.LoadStore(to.X), Z = to.Z };
        return MoveHeld(prop, old, radius, Across);
    }

    // C: g_latchptr names the object for the move and is cleared after it (a lift that another move follows leaves it set: the next sets it again)
    private int MoveHeld(WorldObject o, Vec3 old, float radius, byte mode)
    {
        var request = new MoveRequest { OldPosition = old, Object = o, Radius = radius, Mode = mode };
        world.Latched = o;
        seams.Move(request);
        world.Latched = null;
        return request.HitObject;
    }
}

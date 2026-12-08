using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>The walk's answers to a member dragging what it holds (<see cref="LatchDragging"/>): the frame's time is the walk's, the pulls <see cref="LatchPulls"/>; a stack's moves are the world's, the let-go is <see cref="PropLatch.LetGo"/>.</summary>
// new: the composition of ILatchSeams over the walk
public sealed class WalkLatchSeams(Func<int> frameMs, Func<int> updateFrequency, LatchPulls pulls, WalkObjectMoveSeams? moves = null, List<WorldObject>? pushList = null) : ILatchSeams
{
    /// <inheritdoc/>
    public int FrameMs => frameMs();

    /// <inheritdoc/>
    public int UpdateFrequency => updateFrequency();

    /// <inheritdoc/>
    // orig: NetMsg_PCLATCH_ (network.c); C# (PropLatch.LetGo, through LatchLetGo)
    public void Lost(int member) => LatchLetGo?.Invoke(member);

    /// <summary>A member lets go of what it drags (PropLatch.LetGo); null: nothing is let go.</summary>
    public Action<int>? LatchLetGo { get; init; }

    /// <inheritdoc/>
    // orig: DragMBody_ (wcoll.c); C# (LatchPulls.Body) on the creature's object
    public void DragBody(int monster, Vec3 to) => pulls.Body(pulls.BodyOf(monster), to);

    /// <inheritdoc/>
    // orig: DragProp_ (wcoll.c); C# (LatchPulls.Prop)
    public void DragProp(WorldObject prop, Vec3 to, bool alone) => pulls.Prop(prop, to, alone);

    /// <inheritdoc/>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move); DragLatchedProp_ (monster.c) builds the request: old place, object, radius 0, mode
    public void Move(WorldObject prop, Vec3 old, byte mode) => moves?.Move(new MoveRequest { OldPosition = old, Object = prop, Radius = 0f, Mode = mode });

    /// <inheritdoc/>
    /// <remarks>Single play sends no push pack.</remarks>
    // orig: push_addpushlist_ (pushy.c), CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed)
    public void Pushed(WorldObject prop)
    {
        if (pushList is null)
        {
            return;
        }
        if (!pushList.Contains(prop))
        {
            pushList.Add(prop);
        }
        moves?.PushedExtensions(pushList);
    }
}

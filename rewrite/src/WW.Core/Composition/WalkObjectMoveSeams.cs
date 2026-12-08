using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>The loose objects' physics and the held objects' pulls answered by the walk: the world clip and the movement step of the frame.</summary>
// new: ILooseObjectSeams and ILatchPullSeams for the walk
public sealed class WalkObjectMoveSeams(WorldClip clip, WorldMover mover, Func<PhysicsFrame> frame) : ILooseObjectSeams, PartyMovement.ILatchPullSeams
{
    /// <inheritdoc />
    // orig: collide_seg2world_ (collide.c); C# (WorldClip.Clip) with g_SlopeCorrect as the last move left it
    public Vec3 Clip(Vec3 from, Vec3 to) => clip.Clip(from, to, true, 0f, mover.ClipOptionsNow).End;

    /// <inheritdoc />
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move)
    public void Move(MoveRequest request) => mover.Move(request, frame());

    /// <summary>The objects bound to boxes (set by the world); null: a pushed prop carries nothing.</summary>
    public WalkObjectExtensions? Extensions { get; set; }

    /// <inheritdoc />
    // orig: CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed)
    public void PushedExtensions(List<WorldObject> pushList) => Extensions?.Pushed(pushList);
}

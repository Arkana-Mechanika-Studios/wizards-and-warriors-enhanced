using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>What turning a ship's body calls: the turning object's turn (<see cref="TurningMover.Rotate"/>) over the walk's push list; the network and the
/// pushed props' outside effects are stand-ins.</summary>
// new: IShipSeams for the walk
public sealed class WalkShipSeams(ObjectWorld world, TurningMover mover, List<WorldObject> pushList, Func<WalkObjectExtensions?> extensions) : IShipSeams
{
    /// <inheritdoc/>
    // orig: Rotate_RotObj_ (rotobj.c); C# (TurningMover.Rotate) on the body's turning object; none (+0xA0 null) refuses
    public bool RotateBody(int slot, float step, out float angle)
    {
        angle = 0f;
        return world.CreatureObjects.GetValueOrDefault(slot)?.Turning is { } t && mover.Rotate(t, step, pushList, out angle);
    }

    /// <inheritdoc/>
    /// <remarks>NetMsg_PUSHPACK_ (network.c) is not single play's.</remarks>
    // orig: CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed) over the push list
    public void BodyTurned() => extensions()?.Pushed(pushList);


}

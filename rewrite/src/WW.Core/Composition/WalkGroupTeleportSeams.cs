using WW.Core.Events;
using WW.Core.Fight;

namespace WW.Core.Composition;

/// <summary>A group's teleport answered by the events' creature moves.</summary>
// new: IGroupTeleportSeams for the walk
public sealed class WalkGroupTeleportSeams(EventMoves moves) : IGroupTeleportSeams
{
    /// <inheritdoc/>
    // orig: TeleportMonsterToBase_ (events.c); C# (EventMoves.TeleportToBase)
    public void ToBase(int who, Vec3 at) => moves.TeleportToBase(who, at);
}

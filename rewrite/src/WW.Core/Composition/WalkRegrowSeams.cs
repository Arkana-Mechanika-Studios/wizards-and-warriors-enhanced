using WW.Core.Creatures;

namespace WW.Core.Composition;

/// <summary>The regrown item's hand and the network over the walk's item objects.</summary>
// new: the walk's answer to IRegrowSeams
public sealed class WalkRegrowSeams(CreatureAttachments attachments) : IRegrowSeams
{
    /// <inheritdoc/>
    public bool PlaceEmpty(int mon, int place) => attachments.Empty(mon, place);

    /// <inheritdoc/>
    public void Hang(int mon, int place, int item) => attachments.Hang(mon, place, item);

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_NEWATTACH_): the walk is a single-player game: no other machine is told.</remarks>
    // new: STAND-IN(NetMsg_NEWATTACH_): see the behaviour above (network.c).
    public void TellAttached(int mon, int item, int place)
    {
    }
}

using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>What an item changed in place asks of the walk: the party's ready modes and which member the player commands.</summary>
// new: the seams of ItemChanges over the walk's party controls; the action cursor is the host's pointer shape, which the walk does not own
// orig: ProcMsgI2ITEM_ (network.c) reads gLocalPlayer, gPCReadyMode, gPCReadyData and calls SetPCReadyMode_ and SetActionCursor_
public sealed class WalkItemChangeSeams(PartyControls controls, Func<int> steered) : IItemChangeSeams
{
    /// <inheritdoc/>
    public int LocalPlayer => WalkWorld.LocalPlayer;

    /// <inheritdoc/>
    public int ReadyMode(int member) => controls.Modes[member];

    /// <inheritdoc/>
    public int ReadyData(int member) => controls.Data[member];

    /// <inheritdoc/>
    public void SetReadyMode(int member, int mode, int slot, int needsTarget) => controls.SetReadyMode(member, mode, slot, needsTarget);

    /// <inheritdoc/>
    public int ActiveMember => steered();

    /// <inheritdoc/>
    /// <remarks>The pointer's shape is the host's: nothing to choose here.</remarks>
    public void ActionCursor(int member)
    {
    }
}

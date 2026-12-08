using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>What handing a mount from one rider to another asks of the riding rules and the models.</summary>
// orig: SwapRider_ (combat.c); its callees
public interface IRiderSwapSeams
{
    /// <summary>The rider is taken off its mount's seats.</summary>
    // orig: RemovePCFromMount_ (pcmounts.c) seam
    void RemoveFromMount(int rider, int mount);

    /// <summary>The height of a creature's model (its second argument is 0).</summary>
    // orig: CalcModelHeight_ (model.c) seam
    float ModelHeight(int creature);

    /// <summary>The rider takes a seat on the mount: the seat, -1 when there is none.</summary>
    // orig: AddPCToMount_ (pcmounts.c) seam
    int AddToMount(int rider, int mount);

    /// <summary>The rider is set on its mount.</summary>
    // orig: MountRiderAdjust_ (combat.c) seam
    void AdjustRider(int rider, int mount);

    /// <summary>The creature stops walking: its ready animation.</summary>
    // orig: EndWalk_ (monster.c) seam
    void EndWalk(int creature);
}

/// <summary>
/// A rider hands its mount to another creature: it is taken off the mount (when the mount has a seat taken), it no longer rides and stands at its model's
/// height again; the other takes a seat, is set on the mount and stops walking, unless the mount has no seat for it.
/// </summary>
// orig: SwapRider_ (combat.c); as the original behaves; tests: WW.FunctionTests Replay11bAdapters
// C: the two debug lines (D6Debug_: the mount's seat word is -1; no seat for the other) and the network's messages (NetMsg_DOMOUNT_) are not kept
public sealed class RiderSwap(CreatureTable table, IRiderSwapSeams seams)
{
    private const int NoSeat = -1;

    /// <summary>Hands the mount of <paramref name="from"/> to <paramref name="to"/>.</summary>
    public void Swap(int from, int to)
    {
        var rider = table[from];
        int mount = rider.Riding;
        if (table[mount].Mount != NoSeat)
        {
            seams.RemoveFromMount(from, mount);
        }
        rider.AiFlags &= ~CreatureFlags.Rider;
        rider.Riding = -1;
        rider.Height = seams.ModelHeight(from);
        if (seams.AddToMount(to, mount) == NoSeat)
        {
            return;
        }
        seams.AdjustRider(to, mount);
        seams.EndWalk(to);
    }
}

using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>The walk's answers to a member gathering loose items (<see cref="AmmoGathering"/>): the ramp, the item kinds, the pack and the request are the C#'s.</summary>
// new: the composition of IAmmoSeams over the walk
public sealed class WalkAmmoSeams(Func<bool> ramping, WalkItemObjects objects, IReadOnlyList<ItemKind> kinds, WalkInventory inventory, ItemRequests requests) : IAmmoSeams
{
    /// <inheritdoc/>
    public bool Ramping => ramping();

    /// <inheritdoc/>
    // orig: _gTerrObjData (scenload.c); C# (WalkItemObjects.KindOf)
    public int KindOf(WorldObject body) => objects.KindOf(body);

    /// <inheritdoc/>
    public ItemKind Kind(int kind) => kinds[kind];

    /// <inheritdoc/>
    // orig: PCHaveItem_ (townsmit.c); C# (WalkInventory.Find)
    public bool Carries(int member, int kind) => inventory.Find(member, kind) != -1;

    /// <inheritdoc/>
    // orig: NetMsg_REQITEM_ (network.c); C# (ItemRequests.RequestItem)
    public void Take(int member, uint tag) => requests.RequestItem(member, (int)tag, 0);
}

using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// What the item rules call that is not theirs: the network (in a single-player game it only tells, the rules apply locally), the world's item objects,
/// the member's look, and the weapon choice's helpers.
/// </summary>
// new: the inventory's seams, by the original callee each method stands for
public interface IInventorySeams
{
    /// <summary>The other players are told a member's item in a slot changed (a single-player game: nothing happens).</summary>
    // orig: NetMsg_PCITEM_ (network.c) seam: the network
    void TellItem(int member, int slot);

    /// <summary>An item that does not fit is dropped where the member stands: <paramref name="lifted"/> places it at the model's height.</summary>
    // orig: NetMsg_DROPITEM_ (network.c) seam: the world's item objects (ProcMsgDROPITEM_, DropItemInTheWorld_)
    void DropInWorld(int kind, int member, bool lifted, InventoryItem item);

    /// <summary>Whether this machine's player is in the game world (the original's player index and location): the rules that follow change the look.</summary>
    // orig: PlayerIndex_ (deep6.c) seam: the network's players (and gPlayerLoc)
    bool LocalPlayerInWorld();

    /// <summary>Whether this machine keeps the member's sheet (not another player's member in a game without this machine as controller).</summary>
    // orig: ProcMsgZEROINVITEM_ (network.c) seam: its test of gMultiPlayer, gController and the record's player id
    bool KeepsSheet(int member);

    /// <summary>The member's creature takes the member's armour class and shield rating (the creature's words +0x206 and +0x208).</summary>
    // orig: ProcMsgZEROINVITEM_ (network.c) seam: the creature's fields are the Creatures' (for the merge, two fields on Creature)
    void CopyArmorToCreature(int member, short armorClass, short shieldRating);

    /// <summary>The object in a hand shows the item of a kind again.</summary>
    // orig: ResetWeaponAttach_ (combat.c) seam: the item's object
    void ResetWeaponObject(int member, int kind);

    /// <summary>The object attached to the member's model at a place is taken off and freed.</summary>
    // orig: GraphObj_UnAttachObject_, GraphObj_Free_ (graphobj.c) seam: the item objects
    void DetachItemObject(int member, int place);

    /// <summary>The member's costume is chosen again, if its model is loaded.</summary>
    // orig: SetPCCostume_ (monster.c) seam: the member's look
    void Redress(int member);
}

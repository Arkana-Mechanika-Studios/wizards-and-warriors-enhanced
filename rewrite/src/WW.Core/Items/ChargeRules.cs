using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What the charge rules call that is not theirs.</summary>
// new: the seams of ChargeRules, by the original callee each stands for
public interface IChargeSeams
{
    /// <summary>Whether the member's readying is applied on this machine: its player is this machine's and in the world (otherwise the network sends the message on).</summary>
    // orig: NetMsg_REQUIVER_ (network.c), PlayerInSpoke_ (network.c) seam; the test of the record's player against gLocalPlayer and the spoke
    bool ReadiesHere(int member);
}

/// <summary>
/// Using up what a blow throws or shoots: a member's stack loses one (the last one goes, and the member readies again); a creature's thrown weapon or
/// ammunition may run out, the more likely the lower its level.
/// </summary>
// orig: DepletePCCharges_ (atqlist.c), DepleteMONCharges_ (atqlist.c), NetMsg_INVCHARGES_
// orig: ProcMsgINVCHARGES_ (network.c)
// as the original behaves; tests: WW.FunctionTests ItemAdapters
public sealed class ChargeRules(IReadOnlyList<ItemKind> kinds, CreatureTable table, IReadOnlyList<PartyMember?> party, Inventory inventory, WeaponChoice weapons, GameRandom random,
    IChargeSeams seams)
{
    private const int CreatureHand = 2, CreatureAmmunition = 4, ChanceBase = 4, AmmunitionChance = 3;
    private const byte ComesBack = 0x20;

    /// <summary>
    /// A member's thrown or shot item in a slot is spent: a worn stack of more than one loses one (and the weight is counted again); otherwise the item
    /// is removed, the creature's thrown word cleared and the member readies again. Nothing for a creature, no slot, or a slot that holds another kind or
    /// is not worn.
    /// </summary>
    // orig: DepletePCCharges_ (atqlist.c)
    // as the original behaves; NetMsg_INVCHARGES_ applies ProcMsgINVCHARGES_ here (a single-player game: the record is this machine's)
    public void SpendMember(int member, int slot, int kind)
    {
        if (member >= CreatureTable.PartySlots || slot == Inventory.None)
        {
            return;
        }
        var record = party[member]!;
        var it = record.Items[slot];
        if (it.Id != kind || (it.Flags & InventoryItem.Equipped) == 0)
        {
            return;
        }
        if ((kinds[kind].Flags & ItemKind.Stacks) != 0 && it.Charges > 1)
        {
            it.Charges--;
            record.Carried = (short)inventory.Load(record);
            return;
        }
        table[member].ThrownWord = 0;
        inventory.Remove(member, slot);
        ReQuiver(member);
    }

    /// <summary>
    /// A creature's thrown weapon (a stack, or a kind that comes back) or ammunition may be used up: one chance in its level plus 4 (three times that for
    /// ammunition), while its second hand holds a kind. Then its hands change places and the spent kind is gone.
    /// </summary>
    // orig: DepleteMONCharges_ (atqlist.c)
    // as the original behaves; C: only creatures (6 and up) with a type; the draw is made only when the second hand holds a kind
    public void SpendCreature(int mon, int kind)
    {
        if (mon < CreatureTable.PartySlots)
        {
            return;
        }
        var c = table[mon];
        if (c.Type is null)
        {
            return;
        }
        var k = kinds[kind];
        var chance = c.Type.Level + ChanceBase;
        if (k.Category == ItemKind.Ammunition)
        {
            chance *= AmmunitionChance;
        }
        var spends = ((k.Flags & ItemKind.Stacks) != 0 || (k.StyleB & ComesBack) != 0) && c.Equipment[CreatureHand] > 0 && random.Next(chance) == 0;
        if (!spends)
        {
            return;
        }
        weapons.SwapCreature(mon);
        c.Equipment[k.Category == ItemKind.Ammunition ? CreatureAmmunition : CreatureHand] = -1;
        c.ThrownWord = 0;
    }

    // orig: NetMsg_REQUIVER_ (network.c); as the original behaves
    // applied here when the seam says so and the member's creature is in use (gMonster +8), then PCReQuiver_ is the
    // weapon choice's (items part 2: the seam it was is merged into WeaponChoice.ReQuiver)
    private void ReQuiver(int member)
    {
        if (seams.ReadiesHere(member) && table[member].InUse != 0)
        {
            weapons.ReQuiver(member);
        }
    }
}

using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// What the armory, the magic shop and the temple do to a member's own items: the lists of what may be repaired, identified, enchanted or
/// uncursed (worn slots first, then the pack; each entry one item, its slot kept), and the repair, the identification and the uncursing themselves.
/// </summary>
// orig: ConvertPCREPAIRInventoryToSmit_, ConvertPCIDInventoryToSmit_, RepairItem_, IdentifyItem_ (townsmit.c)
// orig: ConvertPCENCHANTInventoryToSmit_ (townmage.c), ConvertPCUNCURSEInventoryToSmit_, Deep6TEMPLEUNCURSEItem_ (towntmpl.c)
// as the original behaves
// tests: ShopServicesTests; WW.FunctionTests Screens7Adapters
public static class ShopServices
{
    // the slots scanned: the worn ones (60 to 77), then the pack (0 to 55); 56 to 59 are passed over
    private const int FirstWorn = 60, PackSlots = 56;
    // the guildmaster's buttons: no gold, nothing to repair, already identified, repaired, identified, uncursed
    private const int NoGold = 900, NothingToRepair = 904, Known = 905, Repaired = 702, Identified = 703, Uncursed = 5;

    // the scan's order: slots 60 to 77, then 0 to 55
    private static IEnumerable<int> Scan() => Enumerable.Range(FirstWorn, PartyMember.ItemCount - FirstWorn).Concat(Enumerable.Range(0, PackSlots));

    // a dice's most
    private static int Most(Dice dice) => (dice.Count * dice.Sides) + dice.Bonus;

    // the list made of the slots that pass, in order: each its kind, a count of 1, the slot as its identification word and in the slot list
    private static int List(PartyMember member, ShopList list, int[] slots, IEnumerable<int> scan, Func<InventoryItem, bool> takes)
    {
        list.Clear();
        Array.Clear(slots);
        var n = 0;
        foreach (var slot in scan)
        {
            var item = member.Items[slot];
            if (item.Id != 0 && n < ShopList.Entries && takes(item))
            {
                (list.Ids[n], list.Counts[n], list.Identified[n], slots[n]) = (item.Id, 1, (short)slot, slot);
                n++;
            }
        }
        return n;
    }

    /// <summary>What the armory may repair: no resource, no gold, no item counted by units, below its kind's full condition.</summary>
    // orig: ConvertPCREPAIRInventoryToSmit_ (townsmit.c)
    public static int RepairList(PartyMember member, ShopList list, int[] slots, IReadOnlyList<ItemKind> kinds) =>
        List(member, list, slots, Scan(), item => kinds[item.Id] is var k && k.Category != ItemKind.Resource && k.Category != ItemKind.Gold
            && (k.Flags & ItemKind.Stacks) == 0 && item.Condition < Most(k.Durability));

    /// <summary>What a shop may identify: no resource, no gold, not yet identified.</summary>
    // orig: ConvertPCIDInventoryToSmit_ (townsmit.c)
    public static int IdentifyList(PartyMember member, ShopList list, int[] slots, IReadOnlyList<ItemKind> kinds) =>
        List(member, list, slots, Scan(), item => kinds[item.Id] is var k && k.Category != ItemKind.Resource && k.Category != ItemKind.Gold
            && (item.Flags & InventoryItem.Identified) == 0);

    /// <summary>What the magic shop may enchant (mode 4) or the temple bless (mode 5): identified, no resource, a kind the mode takes.</summary>
    // orig: ConvertPCENCHANTInventoryToSmit_ (townmage.c); BasicEnchantOK_ with gSellFlag
    public static int EnchantList(PartyMember member, ShopList list, int[] slots, IReadOnlyList<ItemKind> kinds, Enchanting enchanting, int mode) =>
        List(member, list, slots, Scan(), item => (item.Flags & InventoryItem.Identified) != 0 && kinds[item.Id].Category != ItemKind.Resource
            && enchanting.KindTaken(item.Id, mode));

    /// <summary>What the temple may uncurse: worn items (slots 60 to 77) found cursed.</summary>
    // orig: ConvertPCUNCURSEInventoryToSmit_ (towntmpl.c)
    public static int UncurseList(PartyMember member, ShopList list, int[] slots) =>
        List(member, list, slots, Enumerable.Range(FirstWorn, PartyMember.ItemCount - FirstWorn), item => (item.Flags & InventoryItem.CursedWorn) != 0);

    /// <summary>
    /// The armory repairs entry <paramref name="entry"/>: refused (900) for want of gold, refused (904) when the kind has no condition or the item is whole,
    /// else its price taken, the item whole and the guildmaster's item button 702. True when repaired.
    /// </summary>
    // orig: RepairItem_ (townsmit.c); the price GetSaleItemPrice_'s mode 2
    public static bool Repair(ShopList list, int[] slots, int entry, PartyMember member, ShopPrices prices, IReadOnlyList<ItemKind> kinds, Inventory inventory,
        Action<int> button, Action<int, int> itemButton)
    {
        var (slot, kind) = (slots[entry], list.Ids[entry]);
        var price = prices.Price(member, kind, slot, PriceFor.Repair);
        if (price > member.Gold)
        {
            button(NoGold);
            return false;
        }
        var most = Most(kinds[kind].Durability);
        var item = member.Items[slot];
        if (most == 0 || most <= item.Condition)
        {
            button(NothingToRepair);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, price);
        item.Condition = (short)most;
        itemButton(Repaired, kind);
        return true;
    }

    /// <summary>
    /// A shop identifies entry <paramref name="entry"/>: refused (900) for want of gold, refused (905) when it is known, else its price taken, the item and
    /// every one of its kind the member carries known, and the guildmaster's item button 703. True when identified.
    /// </summary>
    // orig: IdentifyItem_ (townsmit.c); the price GetSaleItemPrice_'s mode 3; IDAllOfAKind_ (pcinvent.c)
    public static bool Identify(ShopList list, int[] slots, int entry, PartyMember member, ShopPrices prices, Inventory inventory, Action<int> button,
        Action<int, int> itemButton)
    {
        var (slot, kind) = (slots[entry], list.Ids[entry]);
        var price = prices.Price(member, kind, slot, PriceFor.Identify);
        if (price > member.Gold)
        {
            button(NoGold);
            return false;
        }
        var item = member.Items[slot];
        if ((item.Flags & InventoryItem.Identified) != 0)
        {
            button(Known);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, price);
        item.Flags |= InventoryItem.Identified;
        ItemSkills.IdentifyAll(member, kind);
        itemButton(Identified, kind);
        return true;
    }

    /// <summary>
    /// The temple uncurses the worn item in <paramref name="slot"/> for its kind's price: refused (900) for want of gold, else the price taken, the curse's
    /// mark cleared, the item given again (a copy: it leaves the worn slot when the copy found room), the load and the worn items summed again, and the
    /// guildmaster's button 5.
    /// </summary>
    // orig: Deep6TEMPLEUNCURSEItem_ (towntmpl.c); as the original behaves: the price GetSaleItemPrice_'s mode 6 (the base price)
    // orig: GiveItemToPC_ (townsmit.c) with 2 (an instance handed on); CarryLoad_ (pccreate.c) to +0xFC; ReEquip_ (pccreate.c)
    public static bool Uncurse(PartyMember member, int slot, ShopPrices prices, Inventory inventory, Equipment equipment, Action<int> button)
    {
        var item = member.Items[slot];
        var kind = item.Id;
        if (kind == 0)
        {
            return false;
        }
        var price = prices.Price(member, kind, slot, (PriceFor)UncursePrice);
        if (price > member.Gold)
        {
            button(NoGold);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, price);
        item.Flags &= unchecked((byte)~InventoryItem.CursedWorn);
        var copy = new InventoryItem();
        copy.CopyFrom(item);
        if (inventory.Give(member, Inventory.None, kind, ItemSource.Handed, copy, out _) != -1)
        {
            item.Id = 0;
        }
        member.Carried = (short)inventory.Load(member);
        equipment.Wear(member);
        button(Uncursed);
        return true;
    }

    // GetSaleItemPrice_'s mode 6: the kind's base price
    private const int UncursePrice = 6;
}

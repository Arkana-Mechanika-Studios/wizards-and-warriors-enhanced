using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// A shop's buying: an entry of a list bought by a member: refused (the guildmaster's 900) for want of gold, refused (903) when the member may
/// not use it, a gold entry struck off, else the item given, its price taken, the entry one less (a count of 0 or less: no end) and the guildmaster's item
/// button 700; refused (909) without room.
/// </summary>
/// <param name="prices">The shops' prices.</param>
/// <param name="equipment">The use rules.</param>
/// <param name="kinds">The item kinds.</param>
// orig: BuyItem_ (townsmit.c); from the original, checked against the original
// tests: BuildingTests; WW.FunctionTests Screens6Adapters
public sealed class ShopBuying(ShopPrices prices, Equipment equipment, IReadOnlyList<ItemKind> kinds)
{
    // the guildmaster's buttons: no gold, may not use, no room, an item bought
    private const int NoGold = 900, NotUsable = 903, NoRoom = 909, Bought = 700;

    /// <summary>Entry <paramref name="entry"/> of <paramref name="list"/> for the member steered in <paramref name="building"/>; true when it was bought.</summary>
    public bool Buy(ShopList list, int entry, TownBuilding building)
    {
        var member = building.Party.Steered;
        return Buy(list, entry, building.Steered, building.Inventory, n => building.Talk.Button(member, n), (n, kind) => building.Talk.ItemButton(member, n, kind));
    }

    /// <summary><c>BuyItem_</c> over its inputs: the list, the entry, the member, the pack's rules and the guildmaster's buttons.</summary>
    // orig: BuyItem_ (townsmit.c)
    public bool Buy(ShopList list, int entry, PartyMember member, Inventory inventory, Action<int> button, Action<int, int> itemButton)
    {
        var kind = list.Ids[entry];
        var cost = prices.Price(member, kind, -1, PriceFor.Buy);
        if (cost > member.Gold)
        {
            button(NoGold);
            return false;
        }
        if (!equipment.MayUse(member, kind) && !QuestItemBoughtBack(kind))
        {
            button(NotUsable);
            return false;
        }
        if (kinds[kind].Category == ItemKind.Gold)
        {
            list.Ids[entry] = 0;
            list.Counts[entry] = 0;
            return false;
        }
        if (inventory.Give(member, Inventory.None, kind, ItemSource.Whole, null, out _) is var slot and > -1)
        {
            inventory.TakeGold(member, Inventory.None, cost);
            var keepsMarks = prices.GameRules.IsOn(RuleSets.RuleSwitches.ShopsKeepTheUsedMark);
            if (keepsMarks && slot < member.Items.Length)
            {
                member.Items[slot].Flags |= (byte)ShopSelling.MarkOf(list, entry);
            }
            var left = list.Counts[entry];
            if (left > 0)
            {
                list.Counts[entry] = left - 1;
                if (left == 1)
                {
                    list.Ids[entry] = 0;
                    list.Pads[entry] = keepsMarks ? (short)0 : list.Pads[entry];
                }
            }
            itemButton(Bought, kind);
            return true;
        }
        button(NoRoom);
        return false;
    }

    /// <summary>The quest items (the kinds the scripts take or wait for, and the kinds' quest mark); none: no kind is one (the original's refusal stands).</summary>
    public Scripts.QuestKinds? QuestItems { get; init; }

    // BUG: switch S3 (data-protecting, on in both presets): a quest item sold by mistake is bought back by any member, whatever its class, race, sex or
    // alignment (the Ring of Saints sold to a dealer could never come back, and its quest could not be finished); other kinds keep the original's refusal 903
    private bool QuestItemBoughtBack(int kind) => QuestItems?.Is(kind) == true && prices.GameRules.IsOn(RuleSets.RuleSwitches.BoundItemsSoldToAll);
}

/// <summary>
/// A shop's selling: the member's pack as a sell list (what a shop takes: no resource, no gold, no kind or item marked unsellable, nothing worn),
/// an entry sold (the item gone from the pack and from the hands it was ready in, its price paid, the town's stock one more of the kind unless the item
/// was the member's own make, the guildmaster's item button 701), and the town's stock grown by a kind.
/// </summary>
// orig: SellItem_, ConvertPCInventoryToSmit_, AddItemToSmitInventory_ (townsmit.c); A.4 (as the original behaves)
// tests: GuildShopTests; WW.FunctionTests Screens6Adapters
public static class ShopSelling
{
    // the guildmaster's button for a sale; the item flags read: the kind's unsellable (+0x98 bit 0) and its other mark (+0x99 bit 3), the pack item's
    // worn bit and its own-make bit (meanings by effect, UNCERTAIN)
    private const int Sold = 701, PackSlots = 56, KindUnsellable = 0x1, KindMarked = 0x800;
    private const byte Worn = InventoryItem.Equipped, OwnMake = InventoryItem.Unique;
    private const int WeaponHand = 0, OffHand = 1, Quiver = 4, BareHand = 56, NoSlot = -1;

    /// <summary>The member's pack as a sell list: each sellable item one entry of count 1, its slot kept (also as the entry's identification word).</summary>
    // orig: ConvertPCInventoryToSmit_ (townsmit.c)
    public static void PackToList(PartyMember member, ShopList list, int[] slots, IReadOnlyList<ItemKind> kinds)
    {
        list.Clear();
        Array.Clear(slots);
        var n = 0;
        for (var slot = 0; slot < PackSlots; slot++)
        {
            var item = member.Items[slot];
            if (item.Id == 0)
            {
                continue;
            }
            var k = kinds[item.Id];
            if (k.Category != ItemKind.Resource && n < ShopList.Entries && k.Category != ItemKind.Gold && (k.Flags & KindUnsellable) == 0
                && (k.Flags & KindMarked) == 0 && (item.Flags & Worn) == 0)
            {
                (list.Ids[n], list.Counts[n], list.Identified[n], slots[n]) = (item.Id, 1, (short)slot, slot);
                n++;
            }
        }
    }

    /// <summary>Sells entry <paramref name="entry"/> of the sell list for <paramref name="member"/>; true when sold.</summary>
    // orig: SellItem_ (townsmit.c)
    public static bool Sell(ShopList list, int[] slots, int entry, ShopList town, PartyMember member, ShopPrices prices, IReadOnlyList<ItemKind> kinds,
        Inventory inventory, Action<int, int> itemButton)
    {
        var slot = slots[entry];
        var kind = list.Ids[entry];
        if (kinds[kind].Category == ItemKind.Gold)
        {
            list.Ids[entry] = 0;
            list.Counts[entry] = 0;
            return false;
        }
        var price = prices.Price(member, kind, slot, PriceFor.Sale);
        var item = member.Items[slot];
        var ownMake = (item.Flags & OwnMake) != 0;
        var mark = (short)(item.Flags & ItemUse.Invoked);
        item.Id = 0;
        item.Flags &= unchecked((byte)~Worn);
        if (member.Ready[WeaponHand] == slot)
        {
            member.Ready[WeaponHand] = BareHand;
        }
        if (member.Ready[OffHand] == slot)
        {
            member.Ready[OffHand] = NoSlot;
        }
        if (member.Ready[Quiver] == slot)
        {
            member.Ready[Quiver] = NoSlot;
        }
        inventory.GiveGold(member, Inventory.None, price);
        if (!ownMake)
        {
            Stock(town, kind, mark, prices.GameRules);
        }
        itemButton(Sold, kind);
        return true;
    }

    /// <summary>A shop's list has one more of a kind: its entry counted up, else the first empty entry takes it (a full list: nothing).</summary>
    // orig: AddItemToSmitInventory_ (townsmit.c); the kind is looked for only before the first empty entry
    // BUG: with switch G26c on (Fixed) an item that was invoked keeps its mark in the entry's pad word (which the original keeps in the file and never reads),
    // apart from the kind's unmarked entry, so it is bought back invoked: the original keeps only the kind, and the Amulet of Holding came back fresh to teach
    // its Strength again
    public static void Stock(ShopList list, short kind, short mark = 0, RuleSets.GameRules? rules = null)
    {
        var keepsMarks = (rules ?? RuleSets.GameRules.Classic).IsOn(RuleSets.RuleSwitches.ShopsKeepTheUsedMark);
        for (var e = 0; e < ShopList.Entries; e++)
        {
            if (list.Ids[e] == kind && (!keepsMarks || list.Pads[e] == mark))
            {
                list.Counts[e]++;
                return;
            }
            if (list.Ids[e] == 0)
            {
                (list.Ids[e], list.Counts[e], list.Identified[e]) = (kind, 1, -1);
                list.Pads[e] = keepsMarks ? mark : list.Pads[e];
                return;
            }
        }
    }

    /// <summary>The used mark a stock entry keeps for its items (switch G26c): the invoked flag, or 0.</summary>
    // new: the pad word of an entry as the mark of its items (see Stock)
    public static int MarkOf(ShopList list, int entry) => list.Pads[entry] & ItemUse.Invoked;
}

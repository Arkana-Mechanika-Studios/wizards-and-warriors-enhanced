using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Items;

/// <summary>
/// An NPC's trade: its stock rolled from two treasure records when it is loaded, what it asks for an item and what it pays for one, and a member buying from
/// it, selling to it or giving it something. A trade warms the member's attitude to the NPC by the money that changed hands.
/// </summary>
// orig: GetNPCItemPrice_, GetNPCSellItemPrice_, LoadNPCInventory_, NPCBuyItem_, NPCSellItem_ (npc.c)
// orig: NPCGiveItem_ (npc.c); as the original behaves; tests: WW.FunctionTests Scripts2AdaptersT
// C: the stock is the NPC record's 8 words at +0x6C and its prices the 8 dwords at +0x7C; a stock entry below 0 is an item the NPC keeps (it cannot be bought)
public sealed class NpcTrade(NpcTalk npc, IReadOnlyList<ItemKind> kinds, TreasureRules treasure, GameRandom random, INpcTradeSeams seams)
{
    /// <summary>How many stock entries an NPC has; the first record fills at most six of them.</summary>
    public const int StockSize = 8, FirstRecordLimit = 6;

    /// <summary>The eligible stock or pack slots, in the order the trade controls offer them.</summary>
    // orig: MakeShopItemList_ (d6spoke.c)
    public static List<int> ShopSlots(Creature? trader, PartyMember member, IReadOnlyList<ItemKind> kinds, int mode)
    {
        var slots = new List<int>();
        if (trader?.Npc is null || mode is < 0 or > 1)
        {
            return slots;
        }
        var count = mode == 0 ? StockSize : Equipment.PackSlots;
        for (var slot = 0; slot < count; slot++)
        {
            var kind = mode == 0 ? trader.NpcStock[slot] : member.Items[slot].Id;
            if (kind <= 0 || kinds[kind].Category == ItemKind.Gold || (kinds[kind].Flags & 0x800) != 0)
            {
                continue;
            }
            if (mode == 0 || (member.Items[slot].Flags & 8) == 0)
            {
                slots.Add(slot);
            }
        }
        return slots;
    }

    private const int ActHoldMs = 60000;                       // 0xEA60: gNpcStopTime
    private const int Percent = 100;
    private const int HagglerBase = 0x5F, HaggleAbility = 6;
    private const int ResalePercent = 125;                     // 0x7D
    private const int ActSold = 4, ActGold = 7;
    private const int PurseEntry = -1;
    private const int Coldest = -100, Warmest = 100;
    private const int LastEntry = StockSize - 1;

    /// <summary>
    /// What the NPC asks for an item of a kind: the kind's price (a stack's times its most charges), times the NPC's selling percent when it has one, at least
    /// 1 for a kind that has a price.
    /// </summary>
    // orig: GetNPCItemPrice_ (npc.c); as the original behaves; the record's word +0xAC
    public int ItemPrice(NpcMind mind, int kind)
    {
        var k = kinds[kind];
        var price = k.Price;
        if ((k.Flags & ItemKind.Stacks) != 0)
        {
            price *= k.Charges.Count * k.Charges.Sides + k.Charges.Bonus;
        }
        if (mind.SellPercent > 0)
        {
            price = price * mind.SellPercent / Percent;
            if (price < 1 && k.Price != 0)
            {
                price = 1;
            }
        }
        return price;
    }

    /// <summary>
    /// What the NPC pays a member for the item in a pack slot (0 for an empty slot): twice the town's price, times the NPC's buying percent when it has one;
    /// of what is beyond its purse it pays a tenth.
    /// </summary>
    // orig: GetNPCSellItemPrice_ (npc.c); as the original behaves; the record's word +0xAE and its purse +0x20
    // BUG: with switch X1b on (Fixed) an NPC short of money pays its purse and no more: the original adds a tenth of the rest, and Sell then floors the purse
    // at 0 (NPCSellItem_, after the sale), so that tenth was money from nothing and a sale and a buy-back made money
    public int SellPrice(NpcMind mind, int member, int slot)
    {
        int kind = npc.Record(member).Items[slot].Id;
        if (kind == 0)
        {
            return 0;
        }
        var price = seams.SalePrice(member, kind, slot) * 2;
        if (mind.BuyPercent > 0)
        {
            price = mind.BuyPercent * price / Percent;
        }
        if (price > mind.Purse && GameRules.IsOn(RuleSets.RuleSwitches.PoorNpcPaysItsPurse))
        {
            return mind.Purse < 0 ? 0 : mind.Purse;
        }
        return price > mind.Purse ? (price - mind.Purse) / 10 + mind.Purse : price;
    }

    /// <summary>
    /// Rolls an NPC's stock: its entries are emptied, then the first record gives up to six kinds and the second fills on to eight, kept negative. A record
    /// is ten entries; null where the NPC has none (its record's number is 0 or less).
    /// </summary>
    // orig: LoadNPCInventory_ (npc.c); as the original behaves, its jump tables (entry kinds 2 and 3 give; 1, 4, 5 nothing)
    // C: an entry that fails its chance has a second, even chance; an entry of kind 0 draws that one and gives nothing either way. The records are read
    // from D6TREAS.DAT each time (record n at n * 200), so what the list rule writes into an entry does not last: it gets a copy here
    public void LoadStock(Creature creature, IReadOnlyList<TreasureEntry>? first, IReadOnlyList<TreasureEntry>? second)
    {
        Array.Clear(creature.NpcStock);
        Array.Clear(creature.NpcPrices);
        var mind = creature.Mind ?? throw new ScriptFault("stock for a creature with no NPC record");
        var count = 0;
        if (first is not null)
        {
            count = Fill(creature, mind, first, count, FirstRecordLimit, 1);
        }
        if (second is not null)
        {
            Fill(creature, mind, second, count, StockSize, -1);
        }
    }

    private int Fill(Creature creature, NpcMind mind, IReadOnlyList<TreasureEntry> record, int count, int limit, int sign)
    {
        foreach (var entry in record)
        {
            if (!(entry.Kind != 0 && random.Next(Percent) < entry.Chance) && random.Next(2) == 0)
            {
                continue;
            }
            switch (entry.Kind)
            {
                case TreasureEntry.Dice2:
                    var span = entry.Values[0] * entry.Values[1];
                    var kind = entry.Values[2];
                    if (span == 0 && kind != 0)
                    {
                        count = Place(creature, mind, kind, count, limit, sign);
                        break;
                    }
                    // C: the kinds after the base one, each with the entry's chance again, as many as a draw below the span plus 1, while there is room
                    for (var tries = random.Next(span) + 1; tries != 0 && count < limit; tries--)
                    {
                        kind++;
                        if (random.Next(Percent) < entry.Chance)
                        {
                            creature.NpcStock[count] = unchecked((short)(sign * kind));
                            creature.NpcPrices[count] = ItemPrice(mind, kind);
                            count++;
                        }
                    }
                    break;
                case TreasureEntry.FromLists:
                    var listed = treasure.FromLists((int[])entry.Values.Clone(), entry.ChanceFirst, entry.ChanceSecond);
                    if (listed != 0)
                    {
                        count = Place(creature, mind, listed, count, limit, sign);
                    }
                    break;
            }
        }
        return count;
    }

    // one kind takes the next entry; with none left, a bound kind (its flag bit 1) takes the last entry's place
    private int Place(Creature creature, NpcMind mind, int kind, int count, int limit, int sign)
    {
        if (count < limit)
        {
            creature.NpcStock[count] = unchecked((short)(sign * kind));
            creature.NpcPrices[count] = ItemPrice(mind, kind);
            return count + 1;
        }
        if ((kinds[kind].Flags & ItemKind.Bound) != 0)
        {
            creature.NpcStock[LastEntry] = unchecked((short)(sign * kind));
            creature.NpcPrices[LastEntry] = ItemPrice(mind, kind);
        }
        return count;
    }

    /// <summary>What a member pays for a stock entry: the entry's price, a haggler's (95 - its ability 6) percent of it, at least 1.</summary>
    // orig: NPCBuyItem_ (npc.c); DrawReadyData_ (d6spoke.c) shows the same price on the parchment
    public int BuyPrice(Creature creature, int member, int entry)
    {
        var price = creature.NpcPrices[entry];
        if (seams.Traits.TraitUsable(member, (int)Trait.Merchant))
        {
            price = (HagglerBase - npc.Record(member).Abilities[HaggleAbility]) * price / Percent;
            if (price < 1 && creature.NpcPrices[entry] > 0)
            {
                price = 1;
            }
            if (GameRules.IsOn(RuleSets.RuleSwitches.NoResaleBelowPrice) && creature.Mind is { } mind && Paid(creature, mind, entry) is var paid && price < paid)
            {
                price = paid;
            }
        }
        return price;
    }

    // BUG: with switch X1 on (Fixed) a haggler never buys an item back below what the NPC paid for it: the original's (95 - ability 6) percent of the 125
    // percent resale goes below the price paid from ability 20 on, so a sale and a buy-back made money. What was paid is read back from the entry's price: an
    // entry the NPC bought (or was given) has its resale price, not the NPC's own price of the kind, and the resale is a whole part of the price paid
    // new: a deviation from NPCBuyItem_ (npc.c), which applies the haggle alone; 0 for an entry the NPC did not buy
    private int Paid(Creature creature, NpcMind mind, int entry)
    {
        var price = creature.NpcPrices[entry];
        int kind = creature.NpcStock[entry];
        if (kind <= 0 || price == ItemPrice(mind, kind))
        {
            return 0;
        }
        var rate = mind.SellPercent < ResalePercent ? ResalePercent : mind.SellPercent;
        return (int)(((long)price * Percent + rate - 1) / rate);
    }

    /// <summary>
    /// A member buys the item in a stock entry: a haggler pays (95 - its ability 6) percent, at least 1; a member short of gold says so. The gold and the
    /// item go through the network's sends, the purse grows, the entry empties, and the attitude warms by a draw below a 25th of the price, plus 1.
    /// </summary>
    // orig: NPCBuyItem_ (npc.c); as the original behaves
    public bool Buy(int npcSlot, int member, int entry)
    {
        npc.StopTime = ActHoldMs;
        var creature = npc.Creatures[npcSlot];
        if (creature.Mind is not { } mind)
        {
            return false;
        }
        int kind = creature.NpcStock[entry];
        if (kind <= 0)
        {
            return false;
        }
        var m = npc.Record(member);
        var price = BuyPrice(creature, member, entry);
        if (price > m.Gold)
        {
            seams.CannotPay(member);
            return false;
        }
        seams.Line(TradeLine.Bought, member, kind, price);
        seams.Gold(member, -price);
        seams.GiveItem(member, kind);
        mind.Purse += price;
        creature.NpcStock[entry] = 0;
        creature.NpcPrices[entry] = 0;
        seams.TellStock(npcSlot, entry, 0, 0);
        Warm(creature, member, random.Next(price / 25) + 1);
        return true;
    }

    /// <summary>
    /// A member sells the item in a pack slot: the NPC refuses a bound kind it does not buy, a unique item, and anything when its stock is full (a bound
    /// kind it buys then takes the place of its cheapest unbound entry, a kept one first). It pays from its purse (which does not go below 0), the item
    /// goes, the NPC's script is told (act 4), and the item is in stock at 125 percent of what was paid, or at the NPC's selling percent when that is higher.
    /// </summary>
    // orig: NPCSellItem_ (npc.c); as the original behaves
    // new: with switch 2.2.4 on (Fixed) a pouch that holds something is refused with a line to empty it first (the game's data never offers a pouch for
    // sale: its flag 0x800 keeps it off the list; a mod's pouch may be offered)
    public bool Sell(int npcSlot, int member, int slot)
    {
        npc.StopTime = ActHoldMs;
        var creature = npc.Creatures[npcSlot];
        if (creature.Mind is not { } mind)
        {
            return false;
        }
        var item = npc.Record(member).Items[slot];
        int kind = item.Id;
        if (kind == 0)
        {
            return false;
        }
        if (Pack?.Contents(item).Count > 0)
        {
            seams.Line(TradeLine.PouchNotEmpty, member, kind, 0);
            return false;
        }
        var entry = EntryFor(creature, mind, item);
        if (entry < 0)
        {
            seams.Line(TradeLine.NotWanted, member, kind, 0);
            return false;
        }
        var price = SellPrice(mind, member, slot);
        mind.Purse -= price;
        if (mind.Purse < 0)
        {
            mind.Purse = 0;
        }
        seams.Gold(member, price);
        seams.RemoveItem(member, slot);
        seams.NpcReacts(npcSlot, member, ActSold, kind);
        creature.NpcStock[entry] = unchecked((short)kind);
        creature.NpcPrices[entry] = Resale(mind, price);
        seams.TellStock(npcSlot, entry, creature.NpcStock[entry], creature.NpcPrices[entry]);
        seams.Line(TradeLine.Sold, member, kind, price);
        return true;
    }

    /// <summary>
    /// A member gives a living NPC the item in a pack slot. Gold goes into its purse and its script is told the amount (act 7); anything else is taken as
    /// a sale is, for nothing, and its script is told the kind (act 4). The attitude warms by a draw below a tenth of the gift's worth, plus 2.
    /// </summary>
    // orig: NPCGiveItem_ (npc.c); as the original behaves
    // BUG: with switch X3 on (Fixed) a quest item the NPC is given (QuestItems: one a script takes or waits for) is a kept entry (not for sale): the original
    // puts it in stock for sale, so Torin's Dragon Arrow could be bought back and handed in again (GIVENPCITEM still finds a kept entry); other gifts are resold
    // C: the gold's worth is read from the pack slot again after the slot was told to go: in the game the slot is then empty and the worth 0
    public bool Give(int npcSlot, int member, int slot)
    {
        var creature = npc.Creatures[npcSlot];
        if (creature.Mind is not { } mind || creature.DeathState != 0)
        {
            return false;
        }
        var pack = npc.Record(member).Items;
        int kind = pack[slot].Id;
        if (kind == 0)
        {
            return false;
        }
        int worth;
        if (kinds[kind].Category == ItemKind.Gold)
        {
            seams.NpcReacts(npcSlot, member, ActGold, pack[slot].Charges);
            mind.Purse += pack[slot].Charges;
            seams.RemoveItem(member, slot);
            seams.TellStock(npcSlot, PurseEntry, 0, 0);
            worth = pack[slot].Charges;
        }
        else
        {
            var entry = EntryFor(creature, mind, pack[slot]);
            if (entry < 0 && TakesTheDragonArrow(mind, kind))
            {
                entry = LastEntry;
            }
            if (entry < 0)
            {
                return false;
            }
            worth = Resale(mind, SellPrice(mind, member, slot));
            seams.NpcReacts(npcSlot, member, ActSold, kind);
            seams.RemoveItem(member, slot);
            creature.NpcStock[entry] = unchecked((short)(KeptGift(kind) ? -kind : kind));
            creature.NpcPrices[entry] = worth;
            seams.TellStock(npcSlot, entry, creature.NpcStock[entry], worth);
        }
        Warm(creature, member, random.Next(worth / 10) + 2);
        return true;
    }

    /// <summary>The rules the game plays with (Classic when none is given): <see cref="Give"/> asks Torin's switch (8.2, on in both presets) and X3, the prices
    /// X1 and X1b.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>The members' pack rules, whose pouches' contents a sale asks (switch 2.2.4); none: a pouch holds nothing.</summary>
    public Inventory? Pack { get; init; }

    /// <summary>The quest items (the scripts' takes and hand-ins), which switch X3 keeps out of the sale list; none when not given.</summary>
    public Scripts.QuestKinds? QuestItems { get; set; }

    // a gift kept out of the stock for sale: a quest item, with switch X3 on
    private bool KeptGift(int kind) => QuestItems?.Is(kind) == true && GameRules.IsOn(RuleSets.RuleSwitches.QuestItemsNotResold);

    // Torin (NPC 89) takes a Dragon Arrow (256) even with his stock full, in its last entry: his script credits the quest on the hand-in (ONACT 4, L0369)
    // and gives a refused arrow back from his stock (GIVENPCITEM 256), but the original refuses the gift once his eight entries are full, so later
    // members can never hand theirs in (original-register.md 8.2; switch 8.2, data-protecting)
    // orig: NPCGiveItem_ (npc.c); its entry search refuses an unbound kind with the stock full
    // new: a deviation from it for Torin's arrow
    private bool TakesTheDragonArrow(NpcMind mind, int kind) =>
        mind.Number == TorinNpc && kind == DragonArrowKind && GameRules.IsOn(RuleSets.RuleSwitches.TorinKeepsNoDragonArrow);

    private const int TorinNpc = 89, DragonArrowKind = 256;

    // what the NPC asks for an item it paid a price for: 125 percent, or its own selling percent when that is 125 or more
    // orig: NPCSellItem_ (npc.c), NPCGiveItem_ (npc.c)
    private static int Resale(NpcMind mind, int price) => (mind.SellPercent < ResalePercent ? price * ResalePercent : mind.SellPercent * price) / Percent;

    // The stock entry an item offered to the NPC takes, -1 when it is refused. A bound kind (flag bit 1) must be on the NPC's list of what it buys; a
    // unique item is refused; the first empty entry is taken; with the stock full only a bound kind gets in, in place of the cheapest unbound kept entry,
    // else of the cheapest unbound one for sale.
    // orig: NPCSellItem_ (npc.c), NPCGiveItem_ (npc.c): the same search
    private int EntryFor(Creature creature, NpcMind mind, InventoryItem item)
    {
        var bought = (kinds[item.Id].Flags & ItemKind.Bound) != 0;
        if (bought && Array.IndexOf(mind.SellList, item.Id) < 0)
        {
            return -1;
        }
        if ((item.Flags & InventoryItem.Unique) != 0)
        {
            return -1;
        }
        int cheapest = -1, cheapestKind = -1, cheapestKept = -1, cheapestKeptKind = -1;
        for (var entry = 0; entry < StockSize; entry++)
        {
            int stocked = creature.NpcStock[entry];
            if (stocked == 0)
            {
                return entry;
            }
            var kind = stocked < 0 ? -stocked : stocked;
            if ((kinds[kind].Flags & ItemKind.Bound) != 0)
            {
                continue;
            }
            if (stocked > 0)
            {
                if (cheapestKind == -1 || kinds[kind].Price < kinds[cheapestKind].Price)
                {
                    (cheapest, cheapestKind) = (entry, kind);
                }
            }
            else if (cheapestKeptKind == -1 || kinds[kind].Price < kinds[cheapestKeptKind].Price)
            {
                (cheapestKept, cheapestKeptKind) = (entry, kind);
            }
        }
        return !bought ? -1 : cheapestKept >= 0 ? cheapestKept : cheapest;
    }

    // the member's attitude to the NPC (by the NPC's number, the creature's +0x114) grows by an amount, kept within -100 and 100, and is told
    // orig: NPCBuyItem_ (npc.c), NPCGiveItem_ (npc.c)
    private void Warm(Creature creature, int member, int by)
    {
        int number = creature.Species;
        var m = npc.Record(member);
        var attitude = m.Attitudes[number] + by;
        m.Attitudes[number] = (sbyte)(attitude < Coldest ? Coldest : attitude > Warmest ? Warmest : attitude);
        seams.TellRegisters(number, member);
    }
}

using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What a shop's price is for: a buy (what the shop asks), a sale (what it pays), a repair, an identification.</summary>
// orig: GetSaleItemPrice_ (townsmit.c); its ecx, a jump table of 7 (4 to 6 fall out with the base price)
public enum PriceFor
{
    /// <summary>What the shop asks (BuyItem_, the guilds' specials).</summary>
    Buy = 0,
    /// <summary>What the shop pays (SellItem_).</summary>
    Sale = 1,
    /// <summary>A repair (RepairItem_).</summary>
    Repair = 2,
    /// <summary>An identification (IdentifyItem_).</summary>
    Identify = 3,
}

/// <summary>
/// The town's shops' prices: a kind's base price, by the value of a priced-per-unit kind or a bag of gold's gold; a sale pays half (a quarter for an
/// item not identified) of its worth by its condition; a repair costs a quarter more than what wear took; an identification a quarter of the price; a member
/// of the bargaining trait pays less and is paid more by its ability word 6.
/// </summary>
/// <param name="kinds">The item kinds.</param>
/// <param name="bodyPartShares">An armour's share by body part (<c>_ACBodyPart</c>), for its resistances' worth; none: 0 each.</param>
// orig: GetSaleItemPrice_ (townsmit.c); from the original, checked against the original
// tests: WW.FunctionTests Screens6Adapters (GetSaleItemPrice_), Screens7Adapters (with enchantments)
public sealed partial class ShopPrices(IReadOnlyList<ItemKind> kinds, IReadOnlyList<short>? bodyPartShares = null)
{
    private readonly IReadOnlyList<short> _shares = bodyPartShares ?? new short[ItemEnchants.BodyParts];

    private const int PricedByValue = 0x10, BargainAbility = 6, NoSlot = -1;

    /// <summary>A shop's price of kind <paramref name="kind"/> for <paramref name="member"/>; <paramref name="slot"/> is the member's own item's pack slot, or -1.</summary>
    public int Price(PartyMember member, int kind, int slot, PriceFor mode)
    {
        var k = kinds[kind];
        var p = k.Price;
        var bargains = member.HasTrait(Trait.Merchant);
        var ability = member.Abilities[BargainAbility];
        switch (mode)
        {
            case PriceFor.Buy:
            {
                var v = Sum(k.Charges);
                if (k.Category == ItemKind.Gold)
                {
                    p = v;
                }
                else if ((k.Flags & PricedByValue) != 0)
                {
                    p *= v;
                }
                if (bargains)
                {
                    p = (95 - ability) * p / 100;
                }
                return p < 1 ? 1 : p;
            }
            case PriceFor.Sale:
                if (slot != NoSlot)
                {
                    var item = member.Items[slot];
                    if (k.Category == ItemKind.Gold)
                    {
                        p = item.Charges;
                    }
                    else
                    {
                        if ((k.Flags & PricedByValue) != 0)
                        {
                            p *= item.Charges;
                        }
                        p += EnchantValue(member, kind, slot);
                        var most = Sum(k.Durability);
                        if (most > 0)
                        {
                            p = item.Condition * p / most;
                        }
                        if ((item.Flags & InventoryItem.Identified) == 0)
                        {
                            p /= 2;
                        }
                    }
                }
                p /= 2;
                return bargains ? (ability + 105) * p / 100 : p;
            case PriceFor.Repair:
            {
                if (slot == NoSlot)
                {
                    return p;
                }
                p += EnchantValue(member, kind, slot);
                var most = Sum(k.Durability);
                if (most > 0)
                {
                    p -= member.Items[slot].Condition * p / most;
                }
                p = X87.Chop(p * 1.25);            // fistp: out of range gives the integer indefinite, as the original
                if (bargains)
                {
                    p = (95 - ability) * p / 100;
                }
                return most <= 0 ? 0 : p;
            }
            case PriceFor.Identify:
                p /= 4;
                return bargains ? (95 - ability) * p / 100 : p;
            default:
                return p;
        }
    }

    // a dice's most: count times sides plus the bonus (the kind's full charges or condition)
    private static int Sum(Dice dice) => (dice.Count * dice.Sides) + dice.Bonus;

    // the worth of an item's enchantments (the mage's tally by kind)
    // orig: CalcEnchantItemValue_ (townmage.c); C#: ItemEnchants.Value
    private int EnchantValue(PartyMember member, int kind, int slot) => ItemEnchants.Value(member, kinds[kind], slot, _shares, GameRules);
}

using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Text;

namespace WW.Core.Items;

/// <summary>
/// A member's worn items it may no longer use, after a guild gave it a new role: each goes back into the pack (no longer worn), or, with no room there, is
/// sold for its worth and the gold given; the member wears what is left again and its load is counted again. Each item gives a line for the dialog.
/// </summary>
/// <param name="inventory">The items' rules (the pack's room, the gold, the load).</param>
/// <param name="equipment">The wearing rules (who may use a kind, wearing again).</param>
/// <param name="bodyPartShares">An armour's share by body part (<c>_ACBodyPart</c>), for its enchantments' worth.</param>
/// <param name="lines">The lines' formats: <c>tguildstr[4]</c> (D6STRING 7004: the member, the gold, the item) and <c>tguildstr[5]</c> (7005: the member, the item).</param>
// orig: RemoveAllRestrictedItems_, RemoveRestrictedItem_ (townsmit.c); as the original behaves
// tests: RestrictedItemsTests
public sealed class RestrictedItems(Inventory inventory, Equipment equipment, IReadOnlyList<short> bodyPartShares, (string Sold, string Packed) lines)
{
    /// <summary>The D6STRING numbers of the two lines (<c>tguildstr</c> is strings 7000 to 7009).</summary>
    public const int SoldLine = 7004, PackedLine = 7005;

    /// <summary>How long a line stays in the dialog (<c>QueueCombatMsg_(text, 2000)</c>).</summary>
    public const int LineMs = 2000;

    private const byte Worn = 3;
    private const int PricedByValue = 0x10;     // the record's two low flag bits: worn (the pack's copy has them cleared)

    /// <summary>Takes off every worn item (slots 60 to 77) the member may not use; the lines said, in slot order (none when nothing changed).</summary>
    // orig: RemoveAllRestrictedItems_ (townsmit.c); as the original behaves: a slot with an item and IsItemUsableByPC_ 0 is removed; when one was, the party
    // panel's snapshot is made again (FreePCSnapshot_, PCMSnapshot_: presentation's)
    public IReadOnlyList<string> RemoveAll(PartyMember member)
    {
        var said = new List<string>();
        for (var slot = Equipment.FirstWorn; slot < Equipment.Slots; slot++)
        {
            var kind = member.Items[slot].Id;
            if (kind != 0 && !equipment.MayUse(member, kind))
            {
                said.Add(Remove(member, slot));
            }
        }
        return said;
    }

    // one worn item off: into the first pack slot it fits, or sold for its worth; the slot's kind cleared (the rest of its record stays), worn again, weighed
    // orig: RemoveRestrictedItem_ (townsmit.c); as the original behaves: SmitItemName_ with the slot (the member's own name of a known item, upper-cased, else
    // the kind's unknown name), GetNewInvSlot_, GetRestictedItemPrice_, the 0x56-byte record copied, ReEquip_, CarryLoad_, GivePCGold_(pc, -1, price),
    // sprintf(tguildstr[4] or [5]), QueueCombatMsg_(line, 2000)
    private string Remove(PartyMember member, int slot)
    {
        var item = member.Items[slot];
        var name = ItemNames.InShop(member, slot, inventory.Maker.Kinds);
        var pack = inventory.FreeSlot(member, item.Id);
        var price = 0;
        if (pack == Inventory.None)
        {
            price = Worth(member, slot);
        }
        else
        {
            member.Items[pack].CopyFrom(item);
            member.Items[pack].Flags &= unchecked((byte)~Worn);
        }
        item.Id = 0;
        equipment.Wear(member);
        member.Carried = (short)inventory.Load(member);
        if (price == 0)
        {
            return CFormat.Sprintf(lines.Packed, member.NameText, name);
        }
        inventory.GiveGold(member, Inventory.None, price);
        return CFormat.Sprintf(lines.Sold, member.NameText, price, name);
    }

    /// <summary>The rules the game plays with (Classic when none is given): the worth asks switches X2 and 1.1.21i, as a sale's.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>
    /// The worth of the item in a member's slot when it is sold off for want of room: the kind's price, by the charges of a priced-per-unit kind, its
    /// enchantments' worth added, by its condition of the most; nothing for an empty slot or gold.
    /// </summary>
    // orig: GetRestictedItemPrice_ (townsmit.c); as the original behaves: the sale's worth (GetSaleItemPrice_ mode 1) without its halves. C: its branch for
    // slot -1 (the kind's price alone) has no caller
    public int Worth(PartyMember member, int slot)
    {
        var item = member.Items[slot];
        var kinds = inventory.Maker.Kinds;
        if (item.Id == 0 || kinds[item.Id].Category == ItemKind.Gold)
        {
            return 0;
        }
        var k = kinds[item.Id];
        var p = (k.Flags & PricedByValue) != 0 ? k.Price * item.Charges : k.Price;
        p += ItemEnchants.Value(member, k, slot, bodyPartShares, GameRules);
        var most = (k.Durability.Count * k.Durability.Sides) + k.Durability.Bonus;
        return most > 0 ? item.Condition * p / most : p;
    }
}

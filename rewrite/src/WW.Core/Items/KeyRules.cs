using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What a member says about a key.</summary>
// orig: SwitchItemOK_ (events.c); the talk lines it passes to NetMsg_PCTALK_
public enum KeyTalk
{
    /// <summary>No item in hand (line 7).</summary>
    NothingInHand = 7,
    /// <summary>The key fits (line 0x15).</summary>
    Fits = 0x15,
    /// <summary>The item in hand is not the key (line 0x16).</summary>
    WrongItem = 0x16,
}

/// <summary>The talk the key rules make.</summary>
// new: the seam of KeyRules
public interface IKeySeams
{
    /// <summary>The member says a line about the item in hand (its name, the instance's or the kind's, goes with it).</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam: the member's talk
    void Talk(int member, KeyTalk line);
}

/// <summary>
/// Keys: whether a member's item in hand is a switch's key, whether an item is the key of any switch, and the event that makes a quest item of an
/// item in hand.
/// </summary>
// orig: SwitchItemOK_, SetItemStats_, UsingTheRightKey_ (events.c); as the original behaves; tests: WW.FunctionTests ItemAdapters
public sealed class KeyRules(IReadOnlyList<ItemKind> kinds, IReadOnlyList<PartyMember?> party, CreatureTable table, IKeySeams seams, IInventorySeams inventorySeams)
{
    // the name SetItemStats_ gives: the kind's name and this (its format "%s (+)")
    private static ReadOnlySpan<byte> QuestMark => " (+)"u8;

    /// <summary>
    /// Whether the member's item in a slot is the key: a member in the world and alive says what is in its hand (nothing, the key, or another item), and
    /// the answer is yes only for the key.
    /// </summary>
    // orig: SwitchItemOK_ (events.c); as the original behaves; ItemName_ (combat.c) names the item in the talk (presentation's)
    public bool KeyFits(int member, int key, int slot)
    {
        if (member is < 0 or >= CreatureTable.PartySlots || table[member].InUse == 0 || table[member].DeathState != 0)
        {
            return false;
        }
        if (slot == -1)
        {
            seams.Talk(member, KeyTalk.NothingInHand);
            return false;
        }
        var held = party[member]!.Items[slot].Id;
        if (held == 0)
        {
            return false;
        }
        seams.Talk(member, held == key ? KeyTalk.Fits : KeyTalk.WrongItem);
        return held == key;
    }

    /// <summary>
    /// An event makes the item in a member's slot a quest item: its name becomes the kind's with " (+)", and its spell, damage dice, enchantment, bonus
    /// to hit and charges are set; the others are told.
    /// </summary>
    // orig: SetItemStats_ (events.c); as the original behaves; C: the name is written as sprintf writes it (the bytes after its NUL stay)
    public void SetStats(int member, int slot, int spell, Dice damage, int enchantment, int hitBonus, int charges)
    {
        var it = party[member]!.Items[slot];
        var name = kinds[it.Id].Name;
        var length = Array.IndexOf(name, (byte)0);
        length = length < 0 ? name.Length : length;
        var text = name.AsSpan(0, length).ToArray().Concat(QuestMark.ToArray()).Append((byte)0).ToArray();
        text.AsSpan(0, text.Length < it.Name.Length ? text.Length : it.Name.Length).CopyTo(it.Name);
        it.Spell = (short)spell;
        it.Charges = charges;
        it.Damage = damage;
        it.Heft = (short)enchantment;
        it.HitBonus = (short)hitBonus;
        inventorySeams.TellItem(member, slot);
    }

    /// <summary>
    /// Whether the item in a member's slot is the key of some switch of the level for an object: <paramref name="tag"/> names it by its object tag, or
    /// (the top bit set) a BSP entity by its BSP number (bits 16..23) and its id (the low word).
    /// </summary>
    // orig: UsingTheRightKey_ (events.c); as the original behaves; C: a key of 0 or below never fits; switch 0 is not searched
    public bool RightKey(int member, int tag, int slot, IReadOnlyList<EventSwitch> switches, ObjectIds ids)
    {
        if (slot == -1)
        {
            return false;
        }
        var entity = (tag & unchecked((int)0x80000000)) != 0;
        var bsp = (tag & 0xFF0000) >> 16;
        var entityId = tag & 0xFFFF;
        for (var i = 1; i < switches.Count; i++)
        {
            var sw = switches[i];
            if (sw.IsEntity != (entity ? 1 : 0))
            {
                continue;
            }
            var same = entity ? sw.ObjectId / EntityIds == bsp && sw.ObjectId % EntityIds == entityId : ids.Tag(sw.ObjectId) == tag;
            if (same && sw.KeyItem > 0 && sw.KeyItem == party[member]!.Items[slot].Id)
            {
                return true;
            }
        }
        return false;
    }

    private const int EntityIds = 100000;
}

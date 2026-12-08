using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>Which name an item is shown by.</summary>
// orig: ItemName_ (combat.c), PCItemName_ (pcinvent.c), InvName_ (pccreate.c); the three sources they copy from
public enum ShownName
{
    /// <summary>The kind's name (+0x00).</summary>
    Kind,
    /// <summary>The kind's name before identification (+0x16).</summary>
    Unknown,
    /// <summary>The instance's own name (+0x0A), as made or changed.</summary>
    Instance,
}

/// <summary>Which name an item is shown by: its own once the member knows it (or it is unique), the kind's unknown name before; the kind's name where no member holds it.</summary>
// orig: ItemName_ (combat.c), PCItemName_ (pcinvent.c), InvName_ (pccreate.c); as the original behaves; the text itself is presentation's
public static class ItemNames
{
    /// <summary>The name of a member's item in a slot; a creature (6 and up) shows the kind's name.</summary>
    // orig: ItemName_ (combat.c); as the original behaves
    public static ShownName OfHeld(IReadOnlyList<PartyMember?> party, int holder, int slot) =>
        holder >= Creatures.CreatureTable.PartySlots ? ShownName.Kind : OfInstance(party[holder]!.Items[slot], true);

    /// <summary>The name of an item in a record's slot; no record shows the kind's name.</summary>
    // orig: PCItemName_ (pcinvent.c); as the original behaves
    public static ShownName OfSlot(PartyMember? member, int slot) => member is null ? ShownName.Kind : OfInstance(member.Items[slot], true);

    /// <summary>The name of an instance: its own once identified (or unique, where <paramref name="uniqueKnown"/>), else the kind's unknown name.</summary>
    // orig: InvName_ (pccreate.c); as the original behaves: InvName_ tests only the identified flag, the other two also the unique flag
    public static ShownName OfInstance(InventoryItem item, bool uniqueKnown = false) =>
        (item.Flags & InventoryItem.Identified) != 0 || (uniqueKnown && (item.Flags & InventoryItem.Unique) != 0) ? ShownName.Instance : ShownName.Unknown;

    /// <summary>A member's item's name in the town's shops: its own name once identified or unique, upper-cased, else the kind's unknown name.</summary>
    // orig: SmitItemName_ (townsmit.c); with a slot (flags 4 or 8: the instance's name and UpperCaseName_, else the kind's +0x16)
    public static string InShop(PartyMember member, int slot, IReadOnlyList<ItemKind> kinds)
    {
        var item = member.Items[slot];
        var known = (item.Flags & (InventoryItem.Identified | InventoryItem.Unique)) != 0;
        var bytes = Text(known ? ShownName.Instance : ShownName.Unknown, kinds[item.Id], item).ToArray();
        if (known)
        {
            Scripts.NpcReplyText.UpperCaseName(bytes);
        }
        return System.Text.Encoding.Latin1.GetString(bytes);
    }

    /// <summary>The bytes of a shown name (up to its first NUL).</summary>
    public static ReadOnlySpan<byte> Text(ShownName name, ItemKind kind, InventoryItem? item)
    {
        var bytes = name switch { ShownName.Instance => item!.Name, ShownName.Unknown => kind.UnknownName, _ => kind.Name };
        var end = Array.IndexOf(bytes, (byte)0);
        return bytes.AsSpan(0, end < 0 ? bytes.Length : end);
    }
}

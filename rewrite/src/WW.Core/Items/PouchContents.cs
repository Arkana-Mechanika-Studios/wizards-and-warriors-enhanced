using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>One item in a pouch (the Pouch, item kind 95): its cell in the pouch's grid and its whole item record.</summary>
/// <param name="Cell">Its cell, 0 to <see cref="PouchContents.Cells"/> - 1.</param>
/// <param name="Item">Its 86-byte item record, as a member's pack keeps one.</param>
// new: not in the original, which has no storage for a pouch
public sealed record PouchItem(byte Cell, InventoryItem Item);

/// <summary>
/// What the pouches of a game hold, by pouch key. The key is kept in the pouch's own item record (<see cref="InventoryItem.PouchKey"/>), so it goes wherever the record goes:
/// a member's pack, another member, a thief, the ground and the level's segment, a save. Key 0 is an empty pouch; a key is never given twice
/// (<see cref="NextKey"/> only grows), so an old copy of a pouch never shows another pouch's items.
/// </summary>
// new: not in the original
public sealed class PouchContents
{
    /// <summary>A pouch's cells (two rows of the pack's grid picture).</summary>
    public const int Cells = 16;

    /// <summary>The key of an empty pouch (every pouch the original or 1.0 made).</summary>
    public const uint None = 0;

    /// <summary>The contents of each pouch that holds something, by key.</summary>
    public SortedDictionary<uint, List<PouchItem>> ByKey { get; } = [];

    /// <summary>The key the next pouch to hold something takes (1 at first); it only grows.</summary>
    public uint NextKey { get; set; } = 1;

    /// <summary>Whether nothing is kept (no pouch holds anything and no key was given).</summary>
    public bool IsEmpty => ByKey.Count == 0 && NextKey == 1;

    /// <summary>The items in the pouch of this record (none for an empty pouch or a key with no contents).</summary>
    public IReadOnlyList<PouchItem> Of(InventoryItem pouch) => ByKey.GetValueOrDefault(pouch.PouchKey) ?? [];

    /// <summary>The contents of the pouch of this record to change: a pouch without a key takes the next one first.</summary>
    public List<PouchItem> Open(InventoryItem pouch)
    {
        var key = pouch.PouchKey;
        if (key == None)
        {
            key = NextKey++;
            pouch.PouchKey = key;
        }
        if (!ByKey.TryGetValue(key, out var items))
        {
            items = [];
            ByKey[key] = items;
        }
        return items;
    }

    /// <summary>A pouch that holds nothing gives its key up: its contents' entry goes, and its record's key is set to <see cref="None"/>.</summary>
    public void Settle(InventoryItem pouch)
    {
        var key = pouch.PouchKey;
        if (key != None && ByKey.GetValueOrDefault(key) is not { Count: > 0 })
        {
            ByKey.Remove(key);
            pouch.PouchKey = None;
        }
    }
}

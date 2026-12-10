using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Content.Records;

/// <summary>
/// Reads D6ITEM.DAT into item kinds with every field the item rules read: the fight's fields (<see cref="ItemKindReader"/>) and the rest
/// (names, icon, weight, invocation, price, charges, restrictions, curse, resistances, armour, costume, model), from the one decoder of the record
/// (<see cref="ItemDatabase"/>). For the merge: the fight's reader could then read these too.
/// </summary>
// orig: LoadItems_ (deep6.c); the fields of _Item (d6glob.c) that ItemToInv_, CarryLoad_, IsItemUsableByPC_, ReEquip_ and InvokeTheItem_ read
public static class ItemRulesReader
{
    /// <summary>Reads all kinds (the original's 1,000 slots).</summary>
    public static IReadOnlyList<ItemKind> Read(ReadOnlyMemory<byte> file)
    {
        var kinds = ItemKindReader.Read(file);
        var table = ItemDatabase.Parse(file);
        for (var id = 1; id <= table.Records.Count; id++)
        {
            Fill(kinds[id], table[id]);
            NameFixes.ItemNameBytes(id, kinds[id].Name, n => n <= table.Records.Count ? table[n].Name : string.Empty);
        }
        return kinds;
    }

    // the names are kept as the file holds them (22 bytes each): an instance copies the bytes up to the first NUL
    private static void Fill(ItemKind k, ItemRecord r)
    {
        var bytes = r.RecordBytes.Span;
        bytes[..InventoryItem.NameSize].CopyTo(k.Name);
        bytes.Slice(InventoryItem.NameSize, InventoryItem.NameSize).CopyTo(k.UnknownName);
        k.Icon = r.Icon;
        k.Weight = r.Weight;
        k.InvokeKind = r.InvokeKind;
        k.InvokeParameter = r.InvokeParameter;
        k.InvokeConsumes = r.InvokeConsumes;
        k.Price = r.Price;
        k.TextId = r.ReadTextId;
        k.Spell = r.Spell;
        k.Charges = new Dice(r.Charges.Count, r.Charges.Sides, r.Charges.Bonus);
        k.Restrictions = (uint)r.Restrictions;
        k.Cursed = r.Cursed;
        k.CurseEffect = r.CurseEffect;
        k.CurseTicks = r.CurseTicks;
        k.Guard = r.DamageExtra[1];
        for (var i = 0; i < InventoryItem.ResistanceCount; i++)
        {
            k.Resistances[i] = r.Resistances[i];
        }
        k.Penalty = r.Penalty;
        k.ArmorClass = r.ArmorClass;
        k.Regeneration = r.Regeneration;
        k.Costume = r.Costume;
        k.Model = r.Model;
    }
}

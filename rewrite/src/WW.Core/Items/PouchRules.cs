using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// The rules of a pouch that holds items (switch 2.2.4, Fixed): what goes in, where it lies in the pouch's grid of 8 by 2 cells, and what it weighs. Small
/// things only, nothing worn or wielded (the user's rule): no weapon but a wand or rod, no ammunition, armour, shield, jewellery, light (category 14:
/// torches, lanterns), gold or other pouch; and an icon that fits two rows (a staff, a lute or the trolley's lever does not).
/// </summary>
// new: not in the original, which has no storage for a pouch
public static class PouchRules
{
    /// <summary>The pouch's grid: as wide as the pack's, two rows.</summary>
    public const int Columns = PackGrid.Columns, Rows = PouchContents.Cells / PackGrid.Columns;

    /// <summary>Whether a kind is a pouch (category 13, the Pouch alone in the game's data).</summary>
    public static bool IsPouch(ItemKind k) => k.Category == ItemKind.Resource;

    /// <summary>Whether a kind may go in a pouch (its icon's size aside): the user's "small things only".</summary>
    // a wand or rod is a close weapon that casts a spell; the Serpent's Wand casts none but is bound (flag 1)
    public static bool Takes(ItemKind k) => k.Category switch
    {
        ItemKind.Weapon => k.WeaponKind == ItemKind.CloseWeapon && (k.Spell != 0 || (k.Flags & ItemKind.Bound) != 0),
        ItemKind.Ammunition or ItemKind.Armor or ItemKind.Shield or ItemKind.Jewelry or ItemKind.Clothing or ItemKind.Gold or ItemKind.Resource => false,
        _ => true,
    };

    /// <summary>The pouch's grid: each cell the index in <paramref name="items"/> of the item whose icon covers it, or -1.</summary>
    public static int[] Grid(IReadOnlyList<PouchItem> items, Func<int, IconSize> icon)
    {
        var grid = new int[PouchContents.Cells];
        Array.Fill(grid, -1);
        for (var i = 0; i < items.Count; i++)
        {
            var size = icon(items[i].Item.Id);
            for (var r = items[i].Cell / Columns; r < items[i].Cell / Columns + size.Height && r < Rows; r++)
            {
                for (var c = items[i].Cell % Columns; c < items[i].Cell % Columns + size.Width && c < Columns; c++)
                {
                    grid[r * Columns + c] = i;
                }
            }
        }
        return grid;
    }

    /// <summary>Whether an icon of this size fits at a cell of the grid: inside it and on free cells only.</summary>
    public static bool Fits(int[] grid, int cell, IconSize size)
    {
        if ((uint)cell >= PouchContents.Cells || cell % Columns + size.Width > Columns || cell / Columns + size.Height > Rows)
        {
            return false;
        }
        for (var r = cell / Columns; r < cell / Columns + size.Height; r++)
        {
            for (var c = cell % Columns; c < cell % Columns + size.Width; c++)
            {
                if (grid[r * Columns + c] != -1)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>The first cell, row by row, where an icon of this size fits, or -1.</summary>
    public static int FreeCell(int[] grid, IconSize size)
    {
        for (var cell = 0; cell < PouchContents.Cells; cell++)
        {
            if (Fits(grid, cell, size))
            {
                return cell;
            }
        }
        return -1;
    }

    /// <summary>What the contents weigh, as the pack counts its items (<see cref="Inventory.Load"/>): a stack its count times, gold nothing.</summary>
    public static int Weight(IReadOnlyList<PouchItem> items, Func<int, ItemKind> kind)
    {
        var sum = 0;
        foreach (var p in items)
        {
            var k = kind(p.Item.Id);
            sum += k.Category == ItemKind.Gold ? 0 : (k.Flags & ItemKind.Stacks) != 0 ? k.Weight * p.Item.Charges : k.Weight;
        }
        return sum;
    }
}

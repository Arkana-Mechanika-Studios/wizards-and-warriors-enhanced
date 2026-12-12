using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// The open pouch's page (switch 2.2.4, Fixed): the pouch's grid of 8 by 2 cells lies over two rows of the pack, the nearest rows to the pouch that no
/// item of the pack reaches into from outside (below it first), chosen as it opens; the pack cells under it are not offered while it is open, and an item
/// put in the pack may not reach into them. A click on a pouch cell picks
/// its item up and a right click opens its item box (<see cref="PouchBoxItem"/>); the held item joins a like stack under the clicked cell or goes into a
/// pouch cell where it fits, or into the first stack that takes it or the first free place of a pouch (open or closed) clicked in the pack. Only small
/// things go in (<see cref="PouchRules.Takes"/>); anything else is refused.
/// </summary>
// new: not in the original, whose open pack has no page
public sealed partial class InventoryBook
{
    private int _pouchRow = -1;

    /// <summary>The open pouch whose grid the page shows, null none (Classic shows the member's pack for an open pouch).</summary>
    public InventoryItem? ShownPouch =>
        OpenPack.Open && _items.Inventory.PouchesHold && (uint)OpenPack.Slot < PackGrid.Cells && _record.Items[OpenPack.Slot] is { Id: not 0 } pouch
            && PouchRules.IsPouch(_items.Kinds[pouch.Id]) ? pouch : null;

    /// <summary>What the shown pouch holds (none when no pouch is shown).</summary>
    public IReadOnlyList<PouchItem> PouchItems => ShownPouch is { } pouch ? _items.Inventory.Contents(pouch) : [];

    /// <summary>The item whose icon covers a cell of the shown pouch, or null.</summary>
    public InventoryItem? PouchItemAt(int cell) =>
        (uint)cell < PouchContents.Cells && PouchGrid()[cell] is var i and >= 0 ? PouchItems[i].Item : null;

    /// <summary>How many items a pouch in a pack slot holds (0 for any other item, or when pouches hold nothing).</summary>
    public int PouchCount(int slot) => (uint)slot < (uint)_record.Items.Length ? _items.Inventory.Contents(_record.Items[slot]).Count : 0;

    private int[] PouchGrid() => PouchRules.Grid(PouchItems, Icon);

    private IconSize Icon(int kind) => _items.Icons[_items.Kinds[kind].Icon];

    // the pouch's cells in place of the pack cells of its two rows, chosen as it opens and kept while it is open (TogglePack clears them)
    private void PouchFields(List<ScreenElement> e)
    {
        if (ShownPouch is null)
        {
            _pouchRow = -1;
            return;
        }
        if (_pouchRow < 0)
        {
            _pouchRow = PouchRow(OpenPack.Slot / PackGrid.Columns);
        }
        e.RemoveAll(f => f.Command == (int)SheetCommand.PackCell && UnderPouch(f.Argument / PackGrid.Columns));
        var items = PouchItems;
        var names = new string[PouchContents.Cells];
        Array.Fill(names, "");
        foreach (var p in items)
        {
            names[p.Cell] = System.Text.Encoding.Latin1.GetString(ItemNames.Text(ItemNames.OfInstance(p.Item, uniqueKnown: true), _items.Kinds[p.Item.Id], p.Item));
        }
        _layout.Pouch(e, _pouchRow, names);
    }

    private bool UnderPouch(int row) => _pouchRow >= 0 && row >= _pouchRow && row < _pouchRow + PouchRules.Rows;

    // the first of the two rows the grid covers: not the pouch's own row, the nearest to it (below first), one no pack item reaches into from a row the
    // grid leaves; when every pair is reached into, the nearest
    private int PouchRow(int pouchRow)
    {
        var rows = Enumerable.Range(0, PackGrid.Rows - PouchRules.Rows + 1).Where(r => pouchRow < r || pouchRow >= r + PouchRules.Rows)
            .OrderBy(r => r > pouchRow ? r - pouchRow - 1 : pouchRow - r - PouchRules.Rows).ThenBy(r => r < pouchRow).ToList();
        return rows.FirstOrDefault(Clear, rows[0]);
    }

    // no icon crosses the grid's top or bottom edge
    private bool Clear(int row)
    {
        var grid = _items.Inventory.Grid;
        for (var c = 0; c < PackGrid.Columns; c++)
        {
            var bottom = row + PouchRules.Rows - 1;
            if ((row > 0 && grid[c, row] != PackGrid.Free && grid[c, row] == grid[c, row - 1])
                || (bottom + 1 < PackGrid.Rows && grid[c, bottom] != PackGrid.Free && grid[c, bottom] == grid[c, bottom + 1]))
            {
                return false;
            }
        }
        return true;
    }

    // nothing held: a right click on a pouch item opens its box, as a pack item's
    private void BoxInPouch(int cell)
    {
        if (ShownPouch is not null && PouchItemAt(cell) is { } item)
        {
            _box = new ItemBox(Member, _record, OpenPack.Slot, _items, _items.Use, _items.Skills, _panel, _layout, _boxSeams,
                new PouchBoxItem(_record, OpenPack.Slot, item, _items.Inventory, Icon));
        }
    }

    // nothing held: the item under a pouch cell goes under the pointer, counted from the pouch's slot; the pouch gives its key up when it is empty
    private void TakeFromPouch(int cell)
    {
        if (ShownPouch is not { } pouch || PouchGrid()[cell] is not (var i and >= 0))
        {
            return;
        }
        var items = _items.Inventory.Pouches!.Open(pouch);
        _drag.Hold(items[i].Item, OpenPack.Slot);
        items.RemoveAt(i);
        _items.Inventory.Pouches.Settle(pouch);
    }

    // an item held: a pouch cell takes it where it fits (its icon's top left under the held item's, as the pack's cells); a pouch in the pack takes it in
    // its first free place; a pack cell under the grid's rows is refused. Whether the click was the pouch's
    private bool PouchTakes(SheetPick pick, ScreenPointer pointer)
    {
        if (!_items.Inventory.PouchesHold)
        {
            return false;
        }
        switch (pick.Command)
        {
            case SheetCommand.PouchCell when ShownPouch is { } open:
                Put(open, pick.Argument, _layout.PointedCell(pointer, _heldOffset.X, _heldOffset.Y) - _pouchRow * PouchRules.Columns);
                return true;
            case SheetCommand.PackCell when _record.Items[SlotAt(pick.Argument)] is { Id: not 0 } item && PouchRules.IsPouch(_items.Kinds[item.Id]):
                Put(item, -1, -1);
                return true;
            case SheetCommand.PackCell when _pouchRow >= 0 && _layout.PointedCell(pointer, _heldOffset.X, _heldOffset.Y) is var cell and >= 0 and < PackGrid.Cells
                && _record.Items[SlotAt(pick.Argument)].Id == 0:
                var top = cell / PackGrid.Columns;
                if (top < _pouchRow + PouchRules.Rows && top + Icon(_drag.Held.Id).Height > _pouchRow)
                {
                    _seams.Refuse();
                    return true;
                }
                return false;
            default:
                return false;
        }
    }

    // the held item into a pouch, as the pack's cells take it: on the item under the clicked cell, the stack's (TryToGroupItem_'s rule), else at the
    // pointed cell where it fits; a drop on the pouch itself (clicked -1): the first stack that takes it, else the first free place; or the refusal
    private void Put(InventoryItem pouch, int clicked, int cell)
    {
        var items = _items.Inventory.Contents(pouch);
        var grid = PouchRules.Grid(items, Icon);
        var under = clicked >= 0 ? grid[clicked] : -1;
        if (!PouchRules.Takes(_items.Kinds[_drag.Held.Id]))
        {
            _seams.Refuse();
            return;
        }
        if (under >= 0 || clicked < 0)
        {
            if (clicked < 0 ? items.Any(p => _drag.TryToGroup(_record, p.Item)) : _drag.TryToGroup(_record, items[under].Item))
            {
                return;
            }
            if (clicked >= 0)
            {
                _seams.Refuse();
                return;
            }
        }
        var size = Icon(_drag.Held.Id);
        var at = cell < 0 ? PouchRules.FreeCell(grid, size) : PouchRules.Fits(grid, cell, size) ? cell : -1;
        if (at < 0)
        {
            _seams.Refuse();
            return;
        }
        var into = new InventoryItem();
        _drag.Release(into);
        _items.Inventory.Pouches!.Open(pouch).Add(new PouchItem((byte)at, into));
    }
}

using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>What the inventory needs of the item rules: the kinds, their icons, the pack and the worn slots' rules, and the item box.</summary>
/// <param name="Kinds">The item kinds.</param>
/// <param name="Icons">The icons' sizes in cells, by icon.</param>
/// <param name="Inventory">The pack's rules (the grid, the load, the gold).</param>
/// <param name="Equipment">The worn slots' rules.</param>
/// <param name="Names">An item's name as the member sees it, for the layout's texts.</param>
/// <param name="Use">The item use rules (the box's use); null outside the world (the town's sheet).</param>
/// <param name="Skills">The item skills (the box's identifying and repairing).</param>
// new: the item rules a book of the sheet reads, gathered
public sealed record SheetItems(IReadOnlyList<ItemKind> Kinds, IReadOnlyList<IconSize> Icons, Inventory Inventory, Equipment Equipment, Func<PartyMember, int, string> Names,
    ItemUse? Use, ItemSkills Skills);

/// <summary>
/// The inventory book of the member's sheet: the pack of 8 by 7 cells and the eighteen worn slots around the member's figure. A click picks an item up or
/// puts the held one down (in a cell, on a stack of the same make, or on a worn slot it fits), a portrait takes the held item (given to that member), a
/// right click on an item opens its box; with nothing held the panel goes to another member or book or closes.
/// </summary>
// orig: PCInventory_, MakeInventory_ (pcinvent.c); its entry (CountPCGold_, ReEquip_, the held item cleared) and the rules of one turn
// (the grid and the load, CarryLoad_ into pc +0xFC; the branches by group with an item held and without); the drawing, the member's model, the tags and the
// info bar's lines are presentation; as the original behaves
// tests: SessionReplayTests (the session's inventory turns), MemberSheetTests
public sealed partial class InventoryBook : ISheetBook, IItemDragSeams
{
    private const int FirstWorn = 60;
    private readonly ISheetParty _party;
    private readonly SheetPanel _panel;
    private readonly ISheetLayout _layout;
    private readonly SheetItems _items;
    private readonly ISheetSeams _seams;
    private readonly IItemBoxSeams _boxSeams;
    private readonly ItemDrag _drag;
    private ItemBox? _box;
    private ScreenLayout _page = ScreenLayout.Empty;
    private readonly PartyMember _record;
    private PartyMember?[] _portraitsAtPickup = [];
    private (int X, int Y) _heldOffset;
    private bool _newEquipment;
    private bool _robed;
    private MemberModelAnimation? _model;

    /// <summary>The inventory of a member, as the switch box enters it.</summary>
    // orig: PCInventory_ (pcinvent.c); its start: the gold counted into pc +0x108, the worn items marked again, nothing held, no pack open
    public InventoryBook(int member, ISheetParty party, SheetPanel panel, ISheetLayout layout, SheetItems items, ISheetSeams seams, IItemBoxSeams boxSeams)
    {
        _boxSeams = boxSeams;
        Member = member;
        _party = party;
        _panel = panel;
        _layout = layout;
        _items = items;
        _seams = seams;
        _record = party.Record(member);
        _record.Gold = Inventory.GoldIn(_record);
        items.Equipment.Wear(_record);
        _robed = MemberForms.InRobes(_record, items.Kinds);       // gNewPCInRobesFlag, noted at the start
        _drag = new ItemDrag(items.Kinds, items.Icons, items.Equipment, items.Inventory, this);
    }

    /// <inheritdoc/>
    public SheetBook Book => SheetBook.Inventory;

    /// <inheritdoc/>
    public int Member { get; }

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <summary>The held item's slot (<c>selectInvSlot</c>), -1 none.</summary>
    public int HeldSlot => _drag.HeldSlot;

    /// <summary>The held item (<c>selectInvItem</c>).</summary>
    public InventoryItem Held => _drag.Held;

    /// <summary>Put the item under the pointer back before a session discards this page and saves its owner.</summary>
    public void ReturnHeldItem()
    {
        var slot = HeldSlot;
        if (slot == ItemDrag.None)
        {
            return;
        }
        if (OriginPouch is { } pouch)
        {
            Put(pouch, -1, -1);
        }
        if (HeldSlot != ItemDrag.None)
        {
            RestoreSlot(slot);
        }
        _record.Gold = Inventory.GoldIn(_record);
        _record.Carried = (short)_items.Inventory.Load(_record);
    }

    private InventoryItem? OriginPouch =>
        HeldSlot == OpenPack.Slot && PouchRules.Takes(_items.Kinds[Held.Id]) ? ShownPouch : null;

    private bool CanReequip(int slot) => slot >= FirstWorn && _record.Items[slot].Id == 0 &&
        _items.Equipment.MayWear(_record, slot, slot, Held.Id) == 0;

    /// <summary>Can Quit put away this item without leaving anything on the ground?</summary>
    public bool CanReturnHeldItem()
    {
        if (HeldSlot == ItemDrag.None || CanReequip(HeldSlot) ||
            (OriginPouch is not null && PouchRules.FreeCell(PouchGrid(), Icon(Held.Id)) >= 0))
        {
            return true;
        }
        // Try the real space and stack rules on a copy. No member number means no drops or notifications.
        var copy = new PartyMember();
        for (var slot = 0; slot < copy.Items.Length; slot++)
        {
            copy.Items[slot].CopyFrom(_record.Items[slot]);
        }
        return _items.Inventory.Give(copy, Inventory.None, Held.Id, ItemSource.Handed, Held.Copy(), out _) != Inventory.None;
    }

    private void RestoreSlot(int slot)
    {
        var original = _record.Items[slot];
        if (CanReequip(slot))
        {
            _drag.Release(original);
            _items.Equipment.Wear(_record);
            return;
        }
        // Another player may have filled the vacated cells or added coins to the empty gold stack.
        var inventory = _items.Inventory;
        var size = Icon(Held.Id);
        inventory.BuildGrid(_record);
        if (slot < PackGrid.Cells && original.Id == 0 && inventory.Grid.Fits(slot, size.Width, size.Height))
        {
            _drag.Release(original);
            return;
        }
        var item = new InventoryItem();
        _drag.Release(item);
        inventory.Give(_record, Member, item.Id, ItemSource.Handed, item, out _);
    }

    /// <summary>An inner pack is open (<c>gINVType</c>) and its slot (<c>gOpenPackSlot</c>).</summary>
    public (bool Open, int Slot) OpenPack { get; private set; } = (false, -1);

    /// <summary>The item box open over the page, or null.</summary>
    public ItemBox? Box => _box;

    /// <inheritdoc/>
    // orig: PCItemBox_ (pcinvent.c); the page is drawn again under the box each pass, its fields are not set
    public ScreenLayout Shown => _box is { } box ? new ScreenLayout([.. _page.Elements, .. box.Layout.Elements]) : Layout;

    /// <inheritdoc/>
    // orig: PCInventory_ (pcinvent.c); one pass of its loop after the world frame: at its end a change of the worn items (gNewEquipmentFlag) loads
    // the member's model (PCMInit_) where none is (its test of gNewEquipmentFlag after the pass); then the loop's top, before the next world frame, moves the loaded model on
    // (PCMAnimCheck_ with 1: its draw comes before the next frame's, as a session's put of a weapon shows); after the load, robes that differ from those noted
    // (gNewPCInRobesFlag) read the model again (PCMChangeModel_) and are noted; PCMSetCostume_ after it is the model's look
    // C: InvokeTheItem_ notes the robes after its use, and a model never loaded outside the walk is noted at the load; neither can
    // C: differ from the robes the next test reads here, since no invocation takes off a worn robe and the walk's members always have their slot's model
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        var turn = Pass(pointer, elapsedMs);
        if (turn != SheetTurn.Stay)
        {
            return turn;
        }
        if (_newEquipment)
        {
            _newEquipment = false;
            _model ??= _seams.LoadModel(Member);
            if (MemberForms.InRobes(_record, _items.Kinds) != _robed)
            {
                _seams.ChangeModel(Member);
                _robed = MemberForms.InRobes(_record, _items.Kinds);
            }
        }
        _model?.Advance(_record, elapsedMs);
        return turn;
    }

    // the pass's input: the item box while it is open, else the page's fields, the panel's deed, a held item's or a free pick
    private SheetTurn Pass(ScreenPointer pointer, int elapsedMs)
    {
        if (_box is { } box)
        {
            // PCItemBox_ is modal inside the inventory's turn: its own loop runs until it closes, then the inventory's loop goes on
            box.Turn(pointer, elapsedMs);
            Layout = box.Layout;
            LastPick = box.LastPick;
            if (box.Closed)
            {
                _box = null;
            }
            return SheetTurn.Stay;
        }
        _panel.CountDown(elapsedMs);
        // MakeInventory_: the grid of the member's pack and the load it carries
        _items.Inventory.BuildGrid(_record);
        _record.Carried = (short)_items.Inventory.Load(_record);
        var e = new List<ScreenElement>();
        _layout.PartyFields(e, _party, Member);
        _layout.BookFields(e, _party, Member, _panel, Book);
        _layout.Inventory(e, [.. Enumerable.Range(0, PackGrid.Cells).Select(CellName)], [.. Enumerable.Range(0, ClassicSheetLayout.WornSlots).Select(s => Name(FirstWorn + s))]);
        PouchFields(e);
        Layout = _page = new ScreenLayout(e);
        var pick = _layout.Pick(Layout, pointer);
        LastPick = pick;
        if (_panel.WaitingDeed(Member, elapsedMs) is { } deed)
        {
            return deed;
        }
        if (pick.Field == 0)
        {
            return SheetTurn.Stay;
        }
        return _drag.HeldSlot != ItemDrag.None ? Holding(pick, pointer) : Free(pick, pointer);
    }

    // an item is held: a portrait takes it, a cell or a worn slot is where it goes
    private SheetTurn Holding(SheetPick pick, ScreenPointer pointer)
    {
        var click = pointer.Clicked || pointer.RightClicked;
        if (click && PouchTakes(pick, pointer))
        {
            return SheetTurn.Stay;
        }
        switch (pick.Command)
        {
            case SheetCommand.Member when pointer.Clicked:
                var to = _party.Member(pick.Argument);
                var receiver = _party.Record(to);
                // A departure can move someone else into the clicked row, even reusing the same party slot.
                if (receiver.Group == _record.Group && ReferenceEquals(receiver, _portraitsAtPickup.ElementAtOrDefault(pick.Argument)))
                {
                    _drag.Give(_record, receiver, to, statusScreen: true);
                }
                else
                {
                    _seams.Refuse();
                }
                break;
            case SheetCommand.PackCell when click:
                _drag.SelectPackSlot(_record, SlotAt(pick.Argument), _layout.PointedCell(pointer, _heldOffset.X, _heldOffset.Y));
                break;
            case SheetCommand.WornSlot when click:
                _drag.SelectWornSlot(_record, FirstWorn + pick.Argument);
                break;
        }
        return SheetTurn.Stay;
    }

    // nothing held: the panel's commands, an item picked up, an item's box
    private SheetTurn Free(SheetPick pick, ScreenPointer pointer)
    {
        if (_panel.Command(Book, Member, pick, pointer) is { } turn)
        {
            return turn;
        }
        int slot;
        bool covered;
        switch (pick.Command)
        {
            case SheetCommand.PackCell:
                slot = SlotAt(pick.Argument);
                covered = Covered(pick.Argument);
                break;
            case SheetCommand.WornSlot:
                slot = FirstWorn + pick.Argument;
                covered = _record.Items[slot].Id != 0;
                break;
            case SheetCommand.PouchCell:
                if (pointer.Clicked)
                {
                    TakeFromPouch(pick.Argument);
                }
                else if (pointer.RightClicked)
                {
                    BoxInPouch(pick.Argument);
                }
                return SheetTurn.Stay;
            default:
                return SheetTurn.Stay;
        }
        if (pointer.Clicked)
        {
            if (pick.Command == SheetCommand.PackCell)
            {
                _drag.SelectPackSlot(_record, slot, _layout.PointedCell(pointer, _heldOffset.X, _heldOffset.Y));
            }
            else
            {
                _drag.SelectWornSlot(_record, slot);
            }
        }
        else if (pointer.RightClicked && covered)
        {
            _box = new ItemBox(Member, _record, slot, _items, _items.Use, _items.Skills, _panel, _layout, _boxSeams);
        }
        return SheetTurn.Stay;
    }

    // the slot whose item covers a cell, else the cell's own number
    // orig: PCInventory_ (pcinvent.c); its lookup of the grid (7 words a column) by the cell's buttVal
    private int SlotAt(int cell)
    {
        var slot = _items.Inventory.Grid[cell % PackGrid.Columns, cell / PackGrid.Columns];
        return slot != PackGrid.Free ? slot : cell;
    }

    /// <summary>The slot of the item under a pack cell (any cell it covers) or a worn slot of this page, -1 none.</summary>
    // orig: PCInventory_ (pcinvent.c); its hover: the cell's buttVal looked up in the grid, a worn slot's own item (+60)
    public int ItemSlot(SheetCommand command, int argument) => command switch
    {
        SheetCommand.PackCell when (uint)argument < PackGrid.Cells && Covered(argument) => SlotAt(argument),
        SheetCommand.WornSlot when (uint)argument < ClassicSheetLayout.WornSlots && _record.Items[FirstWorn + argument].Id != 0 => FirstWorn + argument,
        _ => ItemDrag.None,
    };

    /// <summary>Whether the member may use an item kind (the info bar's "unusable" tag).</summary>
    // orig: IsItemUsableByPC_ (townsmit.c); InvItemText_'s test
    public bool MayUse(int kind) => _items.Equipment.MayUse(_record, kind);

    // an item covers the cell (the grid names its slot)
    private bool Covered(int cell) => _items.Inventory.Grid[cell % PackGrid.Columns, cell / PackGrid.Columns] != PackGrid.Free;

    private string CellName(int cell)
    {
        var slot = _items.Inventory.Grid[cell % PackGrid.Columns, cell / PackGrid.Columns];
        return slot == cell ? Name(slot) : "";
    }

    private string Name(int slot) => (uint)slot < (uint)_record.Items.Length && _record.Items[slot].Id != 0 ? _items.Names(_record, slot) : "";

    // ---- IItemDragSeams: the pointer, the pack and the redraws are this screen's ----

    /// <inheritdoc/>
    public void HoldPointer(int slot, int kind)
    {
        _heldOffset = _layout.HeldOffset(_items.Icons[_items.Kinds[kind].Icon]);
        _portraitsAtPickup = new PartyMember?[_party.Count];
        for (var row = 0; row < _portraitsAtPickup.Length; row++)
        {
            var member = _party.Member(row);
            if (_party.InPlay(member))
            {
                _portraitsAtPickup[row] = _party.Record(member);
            }
        }
    }

    /// <inheritdoc/>
    public void ReleasePointer() => _heldOffset = (0, 0);

    /// <inheritdoc/>
    public void RestorePointer()
    {
    }

    /// <inheritdoc/>
    public void Refuse() => _seams.Refuse();

    /// <inheritdoc/>
    public void RedrawWorn(PartyMember member, int slot)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(MakeInventory_): the open pack's own page (MakeInventory_ with gINVType): the state is kept, the page shows the member's
    /// pack; the original's page reads an uninitialised local there and stops the game (C# ClassicSheetLayout.Inventory). With switch 2.2.4 on (Fixed)
    /// the open pouch shows its own grid over two rows of the pack (InventoryBook.Pouch.cs).</remarks>
    public void TogglePack(int slot)
    {
        OpenPack = OpenPack.Open ? (false, -1) : (true, slot);
        _pouchRow = -1;
    }

    /// <inheritdoc/>
    public void GiveLine(GiveResult result, int receiver) => _party.Gave(result, receiver, Held);

    /// <inheritdoc/>
    public void SheetChanged()
    {
    }

    /// <inheritdoc/>
    public void NewEquipment(bool changed) => _newEquipment = changed;

    /// <inheritdoc/>
    public void NoteRobes() => _robed = MemberForms.InRobes(_record, _items.Kinds);
}

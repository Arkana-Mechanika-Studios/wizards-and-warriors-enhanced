using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The operations of an item's box, by its balls' values.</summary>
// orig: ItemBoxOpList_, PCItemBox_ (pcinvent.c); the eight operations
public enum ItemOperation
{
    /// <summary>The box closes.</summary>
    Close = 0,
    /// <summary>The item is dropped where the member stands.</summary>
    Drop = 1,
    /// <summary>The item's text is read.</summary>
    Read = 2,
    /// <summary>A stack is divided.</summary>
    Divide = 3,
    /// <summary>Every stack of the same make is gathered into this one.</summary>
    GatherAll = 4,
    /// <summary>The item is used (invoked).</summary>
    Use = 5,
    /// <summary>The member tries to identify it.</summary>
    Identify = 6,
    /// <summary>The member tries to repair it.</summary>
    Repair = 7,
}

/// <summary>What an item's box does outside the item rules: the world for a drop, the text and the division that are other screens.</summary>
// orig: PCItemBox_ (pcinvent.c); its calls out of the box
public interface IItemBoxSeams
{
    /// <summary>The item is dropped in the world where the member stands.</summary>
    // orig: NetMsg_DROPITEM_ (network.c)
    void Drop(int member, InventoryItem item);

    /// <summary>The text of a numbered message (TEXTPAK.000), null when the messages were not read.</summary>
    // orig: GetTextMsg_ (textmsg.c)
    string? Message(int text);

    /// <summary>Font 8's widths, which the text page is laid out in; null when the font was not read.</summary>
    // orig: gFont[8] (D6FNT47.FNT)
    Text.FontMetrics? PageFont { get; }

    /// <summary>The stack needs another pack slot. Show the full-pack warning.</summary>
    void PackFull();

    /// <summary>The refusal sound.</summary>
    void Refuse();
}

/// <summary>
/// An item's box: a modal box over the inventory with a ball for each operation the item allows (close, drop, read, divide, gather, use, identify, repair).
/// A ball's operation waits for its press to show (300 ms); when the item is gone after it (used up, dropped) the box closes by itself two seconds later.
/// The panel's fields are made and thrown away by the original: only the balls are live.
/// </summary>
// orig: PCItemBox_, ItemBoxOpList_, ItemBoxReq_, UpdateItemOp_ (pcinvent.c); as the original behaves
// tests: SessionReplayTests (the session's item box), MemberSheetTests
public sealed class ItemBox
{
    private const int OperationPress = 200, Wait = 300, GoneWait = 2000, NoWait = -1, Operations = 8;
    private const short FirstWorn = 60;
    private readonly int _member;
    private readonly PartyMember _record;
    private readonly int _slot;
    private readonly int _kind;
    private readonly SheetItems _items;
    private readonly ItemUse? _use;
    private readonly ItemSkills _skills;
    private readonly SheetPanel _panel;
    private readonly ISheetLayout _layout;
    private readonly IItemBoxSeams _seams;
    private readonly PouchBoxItem? _inPouch;
    private readonly int[] _press = new int[Operations];
    private int _waiting = NoWait;
    private int _waitingMs;

    /// <summary>The box of a member's item, as the inventory opens it; or of an item in an open pouch (<paramref name="inPouch"/>, the slot the pouch's).</summary>
    public ItemBox(int member, PartyMember record, int slot, SheetItems items, ItemUse? use, ItemSkills skills, SheetPanel panel, ISheetLayout layout, IItemBoxSeams seams,
        PouchBoxItem? inPouch = null)
    {
        _member = member;
        _record = record;
        _slot = slot;
        _inPouch = inPouch;
        _kind = Item.Id;
        _items = items;
        _use = use;
        _skills = skills;
        _panel = panel;
        _layout = layout;
        _seams = seams;
    }

    /// <summary>The text page over the box (a read item's message), if it has been shown.</summary>
    public StatText? Page { get; private set; }

    /// <summary>The notice shown in place of the item's lines (an identification's or a repair's), or null.</summary>
    public ItemNotice? Notice => _skills?.Board.Current;

    /// <summary>The two lines of what the item taught, shown for four seconds in place of its lines, or null.</summary>
    public (string First, string Second)? Taught => _skills?.Board.Taught;

    /// <summary>The stack division open over the box, if any.</summary>
    public StackDivision? Division { get; private set; }

    /// <summary>The item's slot in the member's record (an item in a pouch: the pouch's).</summary>
    public int Slot => _slot;

    /// <summary>The item's record: the slot's, or the pouch's item (switch 2.2.4).</summary>
    public InventoryItem Item => _inPouch?.Item ?? _record.Items[_slot];

    /// <summary>Whether the member may use the item at all (the box's restricted line).</summary>
    // orig: IsItemUsableByPC_ (townsmit.c); ItemBoxText_ asks it
    public bool Usable => _items.Equipment.MayUse(_record, Item.Id);

    /// <summary>The box was closed.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout of its last turn.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>What the pointer was on in its last turn.</summary>
    public SheetPick LastPick { get; private set; }

    /// <summary>The item's operations the box offers, in their order.</summary>
    public IReadOnlyList<ItemOperation> Offered() => [.. Enum.GetValues<ItemOperation>().Where(Offers)];

    /// <summary>Whether the box offers an operation for the item.</summary>
    // orig: ItemBoxOpList_ (pcinvent.c); as the original behaves: single play, in the world; one operation a call, as the original asks
    public bool Offers(ItemOperation operation)
    {
        var item = Item;
        var kind = _items.Kinds[item.Id];
        if (operation == ItemOperation.Close)
        {
            return true;
        }
        // gold with no coins left offers nothing but the closing
        if (kind.Category == ItemKind.Gold && item.Charges == 0)
        {
            return false;
        }
        var stacks = (kind.Flags & ItemKind.Stacks) != 0;
        return operation switch
        {
            // C: in the world only the worn test; the kind's flags (bit 0 and 0x800) are the town's branch, not ported
            ItemOperation.Drop => (item.Flags & InventoryItem.Equipped) == 0,
            ItemOperation.Read => kind.TextId > 0,
            ItemOperation.Divide => stacks && item.Charges >= 2,
            ItemOperation.GatherAll => stacks,
            ItemOperation.Use => _items.Equipment.Restricted(_record, item.Id) < 1 && kind.InvokeKind > 0 && (item.Flags & ItemUse.Invoked) == 0 && _record.Petrified == 0,
            ItemOperation.Identify => (item.Flags & InventoryItem.Identified) == 0 && _record.SkillPoints[(int)Skill.Artifacts] > 0 && _record.Petrified == 0,
            ItemOperation.Repair => kind.Durability.Count * kind.Durability.Sides + kind.Durability.Bonus - item.Condition > 0
                && _record.SkillPoints[(int)Skill.Forge] > 0 && _record.Petrified == 0,
            _ => false,
        };
    }

    /// <summary>One turn of the box's loop after the world frame.</summary>
    // orig: PCItemBox_ (pcinvent.c); one pass of its loop
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        _panel.CountDown(elapsedMs);
        _skills?.Board.Tick(elapsedMs);
        if (Page is { Queued: true } page)
        {
            // orig: PCItemBox_ (pcinvent.c); while the text shows, the balls are not set: only the turn button is
            TurnPage(page, pointer, elapsedMs);
            return;
        }
        if (Division is { } division)
        {
            Layout = _layout.Division(division);
            LastPick = _layout.Pick(Layout, pointer);
            if (division.Turn(pointer, LastPick.Field == 0 ? -1 : LastPick.Argument, elapsedMs, _panel.Sounds))
            {
                Division = null;
                _inPouch?.Tidy();
                _record.Carried = (short)_items.Inventory.Load(_record);
            }
            return;
        }
        for (var i = 0; i < _press.Length; i++)
        {
            _press[i] = _press[i] > elapsedMs ? _press[i] - elapsedMs : 0;
        }
        var e = new List<ScreenElement>();
        _layout.ItemBox(e, Offered(), _press);
        Layout = new ScreenLayout(e);
        LastPick = _layout.Pick(Layout, pointer);
        if (_waiting != NoWait)
        {
            if (elapsedMs < _waitingMs)
            {
                _waitingMs -= elapsedMs;
                return;
            }
            Carry((ItemOperation)_waiting);
            return;
        }
        if (LastPick.Command != SheetCommand.BookElement || !pointer.Clicked)
        {
            return;
        }
        var operation = LastPick.Argument;
        if (operation >= (int)ItemOperation.Use && _record.Petrified != 0)
        {
            _seams.Refuse();
            return;
        }
        // orig: PCItemBox_ (pcinvent.c); sfxHandle[23] when an operation's ball is pressed and not refused
        _panel.Sounds?.Play(Sound.InterfaceSounds.Click);
        _press[operation] = OperationPress;
        _waiting = operation;
        _waitingMs = Wait;
    }

    // orig: PCItemBox_ (pcinvent.c); an item's text is queued in colour 15 (QueueStatTextMsg_)
    private void ReadText(int message)
    {
        if (message != 0 && _seams.PageFont is { } font && _seams.Message(message) is { } text)
        {
            Page ??= new StatText(font);
            Page.Queue(text);
        }
    }

    // the text page's turn: the loop's text check, and the turn button's press (a positive click on its field)
    // orig: PCItemBox_ (pcinvent.c), CheckTextQuStatTxt_ (pcsttext.c)
    private void TurnPage(StatText page, ScreenPointer pointer, int elapsedMs)
    {
        page.Turn(elapsedMs);
        var e = new List<ScreenElement>();
        _layout.TextPage(e, page.Pressed);
        Layout = new ScreenLayout(e);
        LastPick = _layout.Pick(Layout, pointer);
        if (LastPick.Command == SheetCommand.TextPageTurn && pointer.Clicked)
        {
            page.Press();
        }
    }

    // the operation after its press
    // orig: PCItemBox_ (pcinvent.c); its gJumpModule switch (table)
    // new: an item in a pouch (switch 2.2.4) is divided into a place of the pouch, gathers the pouch's stacks, and lends the pouch's slot to the slot rules
    private void Carry(ItemOperation operation)
    {
        var item = Item;
        switch (operation)
        {
            case ItemOperation.Close:
                Closed = true;
                return;
            case ItemOperation.Drop:
                if ((item.Flags & InventoryItem.Equipped) == 0)
                {
                    _seams.Drop(_member, item);
                    if (_items.Kinds[item.Id].Category == ItemKind.Gold && _slot == 0)
                    {
                        item.Charges = 0;
                    }
                    else
                    {
                        item.Id = 0;
                    }
                    _inPouch?.Tidy();
                    _record.Gold = Inventory.GoldIn(_record);
                    _record.Carried = (short)_items.Inventory.Load(_record);
                }
                Closed = true;
                return;
            case ItemOperation.Read:
                ReadText(_items.Kinds[item.Id].TextId);
                break;
            case ItemOperation.Divide:
                var free = _inPouch is { } pouch ? pouch.NewPlace() : _items.Inventory.FreeSlot(_record, item.Id) is var s and not Inventory.None ? _record.Items[s] : null;
                if (free is null)
                {
                    _seams.PackFull();
                }
                else
                {
                    Division = new StackDivision(item, free);
                }
                break;
            case ItemOperation.GatherAll when _inPouch is { } gathering:
                gathering.Gather();
                break;
            case ItemOperation.GatherAll:
                _items.Inventory.GroupStacks(_record, _slot);
                break;
            case ItemOperation.Use:
                // orig: InvokeTheItem_ (pcinvent.c) with the status screen's flag; both sheets have the use rules (C# ItemUse)
                OnSlot(slot => _use?.Invoke(_record, slot, statusScreen: true));
                break;
            case ItemOperation.Identify:
                OnSlot(slot => _skills.Identify(_record, slot));
                break;
            case ItemOperation.Repair:
                OnSlot(slot => _skills.Repair(_record, slot));
                break;
        }
        _waiting = NoWait;
        _waitingMs = 0;
        _inPouch?.Tidy();
        if (Item.Id == 0)
        {
            _waiting = (int)ItemOperation.Close;
            _waitingMs = GoneWait;
        }
        _record.Carried = (short)_items.Inventory.Load(_record);
    }

    // a rule on the item's slot: the slot's own, or the pouch's slot lent to the pouch's item
    private void OnSlot(Action<int> rule)
    {
        if (_inPouch is { } pouch)
        {
            pouch.Lend(rule);
        }
        else
        {
            rule(_slot);
        }
    }
}

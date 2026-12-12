using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The pouch's page on the town's sheet over the creation tour's party (switch 2.2.4). Fixed: a click
/// on the pouch opens its grid of 16 cells over the nearest two rows of the pack that no item reaches into (here rows 4 and 5: a sword reaches from row 0
/// to 3), kept while it is open, a potion goes in and comes out again, a sword is refused, a potion dropped on the closed pouch goes in, the pouch's line
/// on the info bar counts what it holds, and the load does not change as an item moves in. Classic: the open pouch shows the member's pack and a drop on
/// it is refused.
/// </summary>
public sealed class TownPouchTests
{
    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const short PouchKind = 95, PotionKind = 8, SwordKind = 24;
    private const int PouchSlot = 9, PotionSlot = 48, SwordSlot = 3;

    // the steered member's pack emptied but for its gold: the pouch at row 1, a sword at row 0 (four rows high), a heal potion at row 6
    private static (TownGame Town, Core.Characters.PartyMember Record)? Open(GameRules rules)
    {
        if (BuildingTests.Open() is not { } town)
        {
            return null;
        }
        town.Rules = () => rules;
        var member = town.Party.Steered;
        var record = town.Party.Records[member]!;
        for (var s = 1; s < Equipment.PackSlots; s++)
        {
            record.Items[s].Id = 0;
        }
        (record.Items[PouchSlot].Id, record.Items[SwordSlot].Id) = (PouchKind, SwordKind);
        (record.Items[PotionSlot].Id, record.Items[PotionSlot].Charges) = (PotionKind, 1);
        town.MemberSheet(member);
        return (town, record);
    }

    [Fact]
    public void FixedOpensThePouchsGridAndMovesSmallThingsInAndOut()
    {
        if (Open(GameRules.Fixed) is not { } opened)
        {
            return;
        }
        var (town, record) = opened;
        var frame = town.Turn(0, 0, PointerButtons.None, 45, []);
        var book = Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current);
        var load = record.Carried;

        // opened: 16 pouch cells over rows 4 and 5, whose pack cells are not offered
        frame = Click(town, frame, "PackCell", PouchSlot);
        Assert.NotNull(book.ShownPouch);
        Assert.Equal(16, Cells(frame, "PouchCell").Count);
        Assert.Equal([.. Enumerable.Range(0, 56).Where(c => c / 8 is not (4 or 5))], Cells(frame, "PackCell"));
        Assert.Equal(Cell(frame, "PackCell", 24).Bottom, Cell(frame, "PouchCell", 0).Top);

        // the potion into the pouch's first cell: the pack slot empties, the pouch holds it and shows it, the load is the same
        frame = Click(town, Click(town, frame, "PackCell", PotionSlot), "PouchCell", 0);
        Assert.Equal(ItemDrag.None, book.HeldSlot);
        Assert.Equal(0, record.Items[PotionSlot].Id);
        var held = Assert.Single(book.PouchItems);
        Assert.Equal((0, PotionKind), (held.Cell, held.Item.Id));
        Assert.Equal(load, record.Carried);
        var values = ScreenValues.Town(town);
        Assert.True(values.Pictures.ContainsKey("PouchCell:0"));
        Assert.EndsWith(" - holds 1", values.Texts[HoverKey(frame, "PackCell", PouchSlot)]);
        Assert.NotEmpty(values.Texts[HoverKey(frame, "PouchCell", 0)]);

        // a sword is refused, by the open pouch's cell and by the pouch itself; put back in the pack where it does not reach the pouch's rows
        frame = Click(town, frame, "PackCell", SwordSlot);
        Assert.Equal(SwordKind, book.Held.Id);
        frame = Click(town, Click(town, frame, "PouchCell", 3), "PackCell", PouchSlot);
        Assert.Equal((SwordKind, 1), (book.Held.Id, book.PouchItems.Count));
        frame = Click(town, frame, "PackCell", 10);                  // the sword's second cell under the pointer: its top in row 0, column 2
        Assert.Equal((ItemDrag.None, SwordKind), (book.HeldSlot, record.Items[2].Id));

        // the potion out again: the pouch gives its key up
        frame = Click(town, Click(town, frame, "PouchCell", 0), "PackCell", PotionSlot);
        Assert.Equal(PotionKind, record.Items[PotionSlot].Id);
        Assert.Empty(book.PouchItems);
        Assert.Equal(PouchContents.None, record.Items[PouchSlot].PouchKey);

        // closed, a potion dropped on the pouch goes in its first free cell
        frame = Click(town, frame, "PackCell", PouchSlot);
        Assert.Null(book.ShownPouch);
        Assert.Empty(Cells(frame, "PouchCell"));
        Click(town, Click(town, frame, "PackCell", PotionSlot), "PackCell", PouchSlot);
        Assert.Equal((ItemDrag.None, 0), (book.HeldSlot, record.Items[PotionSlot].Id));
        Assert.Equal(1, book.PouchCount(PouchSlot));
        Assert.Equal(load, record.Carried);
    }

    /// <summary>
    /// Fixed: like items stack in a pouch as in the pack (a potion put on the pouch's potion joins it), and a right click opens a pouch item's box with the
    /// pack's operations: the stack divided into a free place of the pouch, gathered again, then dropped (in a town, into the armory's list).
    /// </summary>
    [Fact]
    public void FixedStacksInThePouchAndAPouchItemHasItsBox()
    {
        if (Open(GameRules.Fixed) is not { } opened)
        {
            return;
        }
        var (town, record) = opened;
        (record.Items[PotionSlot + 1].Id, record.Items[PotionSlot + 1].Charges) = (PotionKind, 1);
        var frame = Click(town, town.Turn(0, 0, PointerButtons.None, 45, []), "PackCell", PouchSlot);
        var book = Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current);
        frame = Click(town, Click(town, frame, "PackCell", PotionSlot), "PouchCell", 0);
        frame = Click(town, Click(town, frame, "PackCell", PotionSlot + 1), "PouchCell", 0);
        var stack = Assert.Single(book.PouchItems).Item;
        Assert.Equal((ItemDrag.None, 2), (book.HeldSlot, stack.Charges));

        // the box of the pouch's potion: divided in two, half into the pouch's next free cell
        frame = Click(town, frame, "PouchCell", 0, PointerButtons.RightPressed | PointerButtons.RightHeld);
        var box = Assert.IsType<ItemBox>(book.Box);
        Assert.Same(stack, box.Item);
        Assert.True(box.Offers(ItemOperation.Divide) && box.Offers(ItemOperation.GatherAll));
        frame = Click(town, frame, "BookElement", (int)ItemOperation.Divide);
        Assert.NotNull(box.Division);
        frame = Click(town, frame, "DivideControl", 3);
        Assert.Null(box.Division);
        Assert.Equal([(0, 1), (1, 1)], book.PouchItems.Select(p => ((int)p.Cell, p.Item.Charges)));

        // gathered again, then dropped: the pouch is empty and gives its key up
        frame = Click(town, frame, "BookElement", (int)ItemOperation.GatherAll);
        Assert.Equal(2, Assert.Single(book.PouchItems).Item.Charges);
        Click(town, frame, "BookElement", (int)ItemOperation.Drop);
        Assert.Null(book.Box);
        Assert.Empty(book.PouchItems);
        Assert.Equal(PouchContents.None, record.Items[PouchSlot].PouchKey);
    }

    [Fact]
    public void ClassicShowsThePackForAnOpenPouchAndRefusesADropOnIt()
    {
        if (Open(GameRules.Classic) is not { } opened)
        {
            return;
        }
        var (town, record) = opened;
        var frame = Click(town, town.Turn(0, 0, PointerButtons.None, 45, []), "PackCell", PouchSlot);
        var book = Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current);
        Assert.True(book.OpenPack.Open);
        Assert.Null(book.ShownPouch);
        Assert.Empty(Cells(frame, "PouchCell"));
        Assert.Equal(56, Cells(frame, "PackCell").Count);
        Click(town, Click(town, frame, "PackCell", PotionSlot), "PackCell", PouchSlot);
        Assert.Equal(PotionKind, book.Held.Id);                     // refused: still held
        Assert.Equal(0, book.PouchCount(PouchSlot));
        Assert.Equal(0, record.Items[PotionSlot].Id);
    }

    private static List<int> Cells(ScreenFrame frame, string command) =>
        [.. frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command).Select(e => e.Argument)];

    private static WW.HostApi.ScreenElement Cell(ScreenFrame frame, string command, int argument) =>
        frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && e.Argument == argument);

    private static string HoverKey(ScreenFrame frame, string command, int argument)
    {
        var e = Cell(frame, command, argument);
        return $"{command}@{e.Left},{e.Top}.hover";
    }

    // a click on the frame's element with a command name and argument, then turns until it acts
    private static ScreenFrame Click(TownGame town, ScreenFrame frame, string command, int argument, PointerButtons buttons = Left)
    {
        var e = Cell(frame, command, argument);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        town.Turn(x, y, buttons, 45, []);
        for (var n = 0; n < 8; n++)
        {
            frame = town.Turn(x, y, PointerButtons.None, 45, []);
        }
        return frame;
    }
}

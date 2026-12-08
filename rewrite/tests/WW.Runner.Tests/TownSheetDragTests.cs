using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town's sheet over the creation tour's party at the hub: the bag of gold in pack slot 0 is dragged to the pack's last cell (PickUpSlotSelect_ twice).
/// As in the original (a capture of the same drag), slot 0 keeps its bag with no coins and stays drawn, the coins
/// go to the new cell, and no gold is made or lost; the info bar names the held item, then the item under the pointer.
/// </summary>
public sealed class TownSheetDragTests
{
    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const int LastCell = 55;

    [Fact]
    public void TheBagOfGoldDraggedFromSlotZeroLeavesItsEmptyBagAndKeepsTheGold()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Steered;
        var record = town.Party.Records[member]!;
        var bag = record.Items[0];
        Assert.Equal(ItemKind.Gold, town.ItemKinds[bag.Id].Category);
        var coins = bag.Charges;
        var gold = Inventory.GoldIn(record);
        Assert.True(coins > 0);
        town.MemberSheet(member);

        // picked up: the bag is held with every coin, slot 0 keeps its kind with none and is still drawn; the info bar names the held bag and its count
        var frame = Click(town, town.Turn(0, 0, PointerButtons.None, 45, []), "PackCell", 0);
        var book = Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current);
        Assert.Equal((0, coins, bag.Id, 0), (book.HeldSlot, book.Held.Charges, record.Items[0].Id, record.Items[0].Charges));
        var values = ScreenValues.Town(town);
        Assert.True(values.Pictures.ContainsKey("PackCell:0"));
        Assert.True(values.Pictures.ContainsKey("pointer.item"));
        Assert.EndsWith($" - {coins} Quantity", values.Texts["infobar"]);
        Assert.StartsWith("Bag Of Gold", values.Texts["infobar"]);
        Assert.DoesNotContain(values.Texts, t => t.Key.StartsWith("PackCell@", StringComparison.Ordinal));

        // put down in the last cell: nothing held, the coins there, the gold counted the same; each bag's cell names it with its own count
        frame = Click(town, frame, "PackCell", LastCell);
        Assert.Equal(ItemDrag.None, book.HeldSlot);
        Assert.Equal((bag.Id, coins), (record.Items[LastCell].Id, record.Items[LastCell].Charges));
        Assert.Equal((bag.Id, 0), (record.Items[0].Id, record.Items[0].Charges));
        Assert.Equal(gold, Inventory.GoldIn(record));
        values = ScreenValues.Town(town);
        Assert.True(values.Pictures.ContainsKey("PackCell:0") && values.Pictures.ContainsKey($"PackCell:{LastCell}"));
        Assert.Equal("Bag Of Gold - 0 Quantity", values.Texts[HoverKey(frame, 0)]);
        Assert.Equal($"Bag Of Gold - {coins} Quantity", values.Texts[HoverKey(frame, LastCell)]);

        // the member's record as the roster saves it: the empty bag in slot 0, the coins in the last cell, the gold the same
        var saved = town.Roster.Adopt(town.Roster.RecordOf(record));
        Assert.Equal((bag.Id, 0, bag.Id, coins), (saved.Items[0].Id, saved.Items[0].Charges, saved.Items[LastCell].Id, saved.Items[LastCell].Charges));
        Assert.Equal(gold, Inventory.GoldIn(saved));
    }

    // the info bar's value of a pack cell of the frame
    private static string HoverKey(ScreenFrame frame, int cell)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "PackCell" && e.Argument == cell);
        return $"PackCell@{e.Left},{e.Top}.hover";
    }

    // a click on the frame's element with a command name and argument, then turns until it acts
    private static ScreenFrame Click(TownGame town, ScreenFrame frame, string command, int argument)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && e.Argument == argument);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        town.Turn(x, y, Left, 45, []);
        for (var n = 0; n < 8; n++)
        {
            frame = town.Turn(x, y, PointerButtons.None, 45, []);
        }
        return frame;
    }
}

using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>Drives the stack request through the real item box, its original fields and the pack grid.</summary>
public sealed class StackDivisionTests
{
    private const ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    private sealed class Warnings : IItemBoxSeams
    {
        public int Full;
        public void PackFull() => Full++;
        public void Refuse() => throw new InvalidOperationException();
        public string? Message(int text) => throw new InvalidOperationException();
        public WW.Core.Text.FontMetrics? PageFont => null;
        public void Drop(int member, InventoryItem item) => throw new InvalidOperationException();
    }

    private static (ItemBox Box, PartyMember Member, Warnings Warnings) Open(bool full = false)
    {
        var member = new PartyMember();
        ItemKind[] kinds = [new(), new() { Flags = ItemKind.Stacks, Weight = 2 }];
        IconSize[] icons = [new(1, 1)];
        var maker = new ItemMaker(kinds, _ => 0);
        var equipment = new Equipment(maker, icons, [], null, null);
        var inventory = new Inventory(maker, equipment, icons, [member], null, new GameRandom(1), null!);
        var items = new SheetItems(kinds, icons, inventory, equipment, (_, _) => "", null, null!);
        var warnings = new Warnings();
        var box = new ItemBox(0, member, 0, items, null, null!, new SheetPanel(null!, null!), new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None), warnings);
        if (full)
        {
            foreach (var item in member.Items.Take(Equipment.PackSlots))
            {
                item.Id = 1;
            }
        }
        var source = member.Items[0];
        source.Id = 1;
        source.Flags = InventoryItem.Equipped | InventoryItem.Identified;
        source.Tail[4] = 29;
        source.Charges = 11;
        box.Turn(default, 0);
        var divide = box.Layout.Fields.Single(f => f.Argument == (int)ItemOperation.Divide);
        box.Turn(new(divide.Area.Left + 1, divide.Area.Top + 1, Click), 1);
        box.Turn(default, 300);
        return (box, member, warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ArrowAndClosingPressCommitOrRestoreBothSlots(bool cancel)
    {
        var (box, member, _) = Open();
        var (source, copy) = (member.Items[0], member.Items[1]);
        Assert.Equal((6, 5), (source.Charges, copy.Charges));
        Assert.Equal(InventoryItem.Identified, copy.Flags);
        Assert.True(source.SameMake(copy));
        box.Turn(new(218, 333, Click), 0);
        Assert.Equal((7, 4, 300), (box.Division!.Left, box.Division.Right, box.Division.Press[0]));
        Assert.Equal((6, 5), (source.Charges, copy.Charges));
        box.Turn(new(cancel ? 391 : 354, 320, Click), 100);
        Assert.Equal(cancel ? (11, 5, 0) : (7, 4, 1), (source.Charges, copy.Charges, (int)copy.Id));
        box.Turn(default, 299);
        Assert.NotNull(box.Division);
        box.Turn(default, 1);
        Assert.Null(box.Division);
        Assert.False(box.Closed);
        Assert.Equal(22, member.Carried);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingLeavesTheSlotsIntactWhenTheCombinedStackNoLongerFits(bool cancel)
    {
        var (box, member, _) = Open();
        member.Items[0].Charges = Inventory.StackLimit;
        box.Turn(new(cancel ? 391 : 354, 320, Click), 100);
        Assert.Equal(Inventory.StackLimit, member.Items[0].Charges);
        Assert.Equal(1, member.Items[1].Id);
        Assert.Equal(5, member.Items[1].Charges);
    }

    [Fact]
    public void CancellingDoesNotEraseAnItemThatHasReplacedTheCopy()
    {
        var (box, member, _) = Open();
        member.Items[1].Id = Inventory.GoldKind;
        member.Items[1].Charges = 93;
        box.Turn(new(391, 320, Click), 100);
        Assert.Equal(6, member.Items[0].Charges);
        Assert.Equal(Inventory.GoldKind, member.Items[1].Id);
        Assert.Equal(93, member.Items[1].Charges);
    }

    [Theory]
    [InlineData(-500, 0, 11)]
    [InlineData(900, 71, 0)]
    public void DragClampsAtEitherEndAndKeepsTheOriginalSlot(int mouse, int thumb, int left)
    {
        var (box, member, _) = Open();
        box.Turn(new(280, 337, Click), 0);
        box.Turn(new(mouse, 337, ScreenButtons.LeftHeld), 45);
        box.Turn(default, 45);
        Assert.Equal((thumb, left), (box.Division!.Thumb, box.Division.Left));
        box.Turn(new(354, 320, Click), 1);
        Assert.Equal((11, 0), (member.Items[0].Charges, (int)member.Items[1].Id));
        Assert.Equal(11 - left, member.Items[1].Charges);
    }

    [Fact]
    public void FullPackDisplaysTheWarningAndPreservesTheStack()
    {
        var (box, member, warnings) = Open(full: true);
        Assert.Equal(1, warnings.Full);
        Assert.Null(box.Division);
        Assert.Equal(11, member.Items[0].Charges);
    }
}

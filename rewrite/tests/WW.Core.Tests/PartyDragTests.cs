using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>The portrait drag's rules as DragPC_'s code gives them: the box under the dragged outline, the clamps, and the order after the drop.</summary>
// new: tests of PartyDrag (orig: DragPC_ (d6spoke.c), DragLPC_ (deep6.c))
public sealed class PartyDragTests
{
    private static ScreenPointer Held(int y) => new(590, y, ScreenButtons.LeftHeld);

    [Theory]
    [InlineData(10, 0)]
    [InlineData(39, 0)]
    [InlineData(40, 1)]      // (y + 40) * 0.0125 reaches 1 at y = 40
    [InlineData(119, 1)]
    [InlineData(120, 2)]
    [InlineData(700, 5)]     // held to 400: box 5
    public void TheBoxFollowsTheDraggedBoxsTop(int pointerY, int expected)
    {
        var drag = new PartyDrag();
        // taken from place 0 with the pointer at its top: the dragged box's top is the pointer's height
        drag.Begin(0, 0);
        Assert.True(drag.Move(Held(pointerY)));
        Assert.Equal(expected, drag.Box);
    }

    [Fact]
    public void TheDraggedBoxKeepsItsOffsetAndIsHeldWithinThePanel()
    {
        var drag = new PartyDrag();
        drag.Begin(1, 100);                       // box 1 starts at y 80: the pointer is 20 into it
        Assert.Equal(80, drag.Y);
        drag.Move(Held(-50));
        Assert.Equal(0, drag.Y);
        drag.Move(Held(900));
        Assert.Equal(PartyDrag.LowestY, drag.Y);
    }

    [Fact]
    public void LettingGoEndsTheDragAndTheDropIsHeldToTheParty()
    {
        var drag = new PartyDrag();
        drag.Begin(0, 20);
        drag.Move(Held(500));
        Assert.Equal(5, drag.Box);
        Assert.Equal(3, drag.Drop(4));
        Assert.False(drag.Move(new ScreenPointer(590, 500, ScreenButtons.None)));
        Assert.False(drag.Active);
    }

    [Fact]
    public void TheMembersBetweenMoveOnePlace()
    {
        int[] order = [10, 11, 12, 13, 14];
        PartyDrag.Reorder(order, 1, 3);
        Assert.Equal([10, 12, 13, 11, 14], order);
        PartyDrag.Reorder(order, 4, 0);
        Assert.Equal([14, 10, 12, 13, 11], order);
        PartyDrag.Reorder(order, 2, 2);
        Assert.Equal([14, 10, 12, 13, 11], order);
    }
}

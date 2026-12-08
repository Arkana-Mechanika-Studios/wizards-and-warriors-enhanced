using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>The graveyard's grid, its click-anywhere exit, and the item box's timed notice.</summary>
public class GraveyardTests
{
    private static readonly Grave[] Dead = [new("a", 0), new("b", 1), new("c", 2), new("d", 3), new("e", 4)];

    [Theory]
    [InlineData(0, 115, 276)]
    [InlineData(1, 184, 276)]
    [InlineData(3, 115, 165)]
    [InlineData(5, 253, 165)]
    [InlineData(6, 115, 54)]
    public void AGraveIsPlacedInThreeColumnsFromTheBottomRow(int n, int x, int y) => Assert.Equal((x, y), Graveyard.Place(n));

    [Theory]
    [InlineData(0, 145, 263)]
    [InlineData(1, 214, 344)]
    public void ANameIsAboveAnEvenGraveAndBelowAnOddOne(int n, int middle, int top) => Assert.Equal((middle, top), Graveyard.NamePlace(n));

    [Fact]
    public void AClickPressesTheExitAndTheNextTurnEndsTheScreen()
    {
        var graves = new Graveyard(Dead);
        graves.Turn(new ScreenPointer(10, 10, ScreenButtons.None));
        Assert.False(graves.Pressed);
        graves.Turn(new ScreenPointer(10, 10, ScreenButtons.RightPressed));
        Assert.True(graves.Pressed);
        Assert.False(graves.Done);
        graves.Turn(new ScreenPointer(10, 10, ScreenButtons.None));
        Assert.True(graves.Done);
    }

    [Fact]
    public void TheLayoutHoldsEachGraveAndTheExitBall()
    {
        var elements = new Graveyard(Dead).Layout.Elements;
        Assert.Equal(Dead.Length, elements.Count(e => e.Command == (int)GraveCommand.Grave));
        Assert.Single(elements, e => e.Command == (int)GraveCommand.Exit);
    }

    [Fact]
    public void ANoticeStaysTwoSecondsAndThenGoes()
    {
        var board = new ItemNoticeBoard();
        board.Post(ItemNotice.Failed);
        board.Tick(1999);
        Assert.Equal(ItemNotice.Failed, board.Current);
        board.Tick(1);
        Assert.Null(board.Current);
    }
}

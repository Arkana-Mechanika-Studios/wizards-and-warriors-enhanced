using WW.Core.Items;
using WW.Core.Text;
using Xunit;

namespace WW.Core.Tests;

/// <summary>The item box's message after an item taught something: UpperLowerCaseName_'s capitals and the board's four seconds.</summary>
public sealed class TaughtLinesTests
{
    [Theory]
    [InlineData("ARMOR OF the DEEP", "Armor Of The Deep")]
    [InlineData("o'neil's  bow", "O'neil's  bow")]
    [InlineData("", "")]
    public void EachWordStartsWithACapitalAndTheRestIsSmall(string name, string expected) => Assert.Equal(expected, TaughtLines.TitleCase(name));

    [Fact]
    public void WhatWasTaughtShowsFourSecondsAndAnyNoticeTakesItsPlace()
    {
        var board = new ItemNoticeBoard();
        board.Teach("*Strength*", "Learned");
        Assert.Equal(("*Strength*", "Learned"), board.Taught);
        board.Tick(ItemNoticeBoard.TaughtMs - 1);
        Assert.NotNull(board.Taught);
        board.Post(ItemNotice.Failed);
        Assert.Null(board.Taught);
        Assert.Equal(ItemNotice.Failed, board.Current);
        board.Teach("*A*", "B");
        board.Tick(ItemNoticeBoard.TaughtMs);
        Assert.Null(board.Taught);
    }
}

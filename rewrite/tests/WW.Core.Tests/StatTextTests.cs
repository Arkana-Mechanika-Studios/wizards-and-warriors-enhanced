using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Core.Tests;

/// <summary>The sheet's text page: its lines are broken at the parchment's width, a paragraph mark gives a blank row, and the turn button's press ends it.</summary>
public class StatTextTests
{
    // every character 10 wide with no spacing: 37 fit a line of 376
    private static StatText Page() => new(new FontMetrics(Enumerable.Repeat((short)10, 256).ToArray(), 0, 0));

    [Fact]
    public void ATextIsLaidOutOnTheFirstPassAndBrokenAtASpace()
    {
        var page = Page();
        page.Queue(string.Join(' ', Enumerable.Repeat("abcdefgh", 6)));
        Assert.False(page.Active);
        Assert.True(page.Turn(45));
        Assert.True(page.Active);
        Assert.Equal(["abcdefgh abcdefgh abcdefgh abcdefgh", "abcdefgh abcdefgh"], page.Lines.Where(l => l.Length > 0));
    }

    [Fact]
    public void AParagraphMarkEndsALineAndTheNextStartsAfterIt()
    {
        var page = Page();
        page.Queue("one@two]three");
        page.Turn(45);
        Assert.Equal(["one", "two", "three"], page.Lines.Take(3));
    }

    [Fact]
    public void TheTurnButtonEndsThePageAfterThreeHundredMilliseconds()
    {
        var page = Page();
        page.Queue("text");
        page.Turn(45);
        page.Press();
        Assert.True(page.Pressed);
        Assert.False(page.Turn(200));
        Assert.True(page.Active);
        Assert.True(page.Turn(100));
        Assert.False(page.Active);
        Assert.False(page.Queued);
        Assert.Empty(page.Lines);
    }

    [Fact]
    public void AnotherTextReplacesTheOneShown()
    {
        var page = Page();
        page.Queue("first");
        page.Turn(45);
        page.Queue("second");
        page.Turn(45);
        Assert.Equal("second", page.Lines[0]);
        Assert.Equal("", page.Lines[1]);
    }
}

namespace WW.Host.Common.Tests;

/// <summary>The host's message boxes wrap their text themselves (the system's box does not).</summary>
// new: tests of BoxText
public sealed class BoxTextTests
{
    /// <summary>The report's line breaks at spaces, only a single long word (the address) is longer than the width, and no word is lost.</summary>
    [Fact]
    public void ALongLineBreaksAtSpaces()
    {
        const string line = "Report saved: reports\\ww-report-20261203-101500.zip (beside the program). It holds 2 glitch mark(s). "
            + "Nothing is sent: attach the zip to a new issue at github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced.";
        var lines = BoxText.Wrapped(line).Split('\n');
        Assert.True(lines.Length > 2);
        Assert.All(lines, l => Assert.True(l.Length <= BoxText.Width || !l.Contains(' '), l));
        Assert.Equal(line.Split(' '), string.Join(" ", lines).Split(' '));
    }

    /// <summary>A word longer than the width stands whole on its own line, and the text's own line breaks stay.</summary>
    [Fact]
    public void ALongWordStandsWholeAndBreaksStay()
    {
        Assert.Equal("ab\nabcdefghij\ncd\n\nshort", BoxText.Wrapped("ab abcdefghij cd\n\nshort", 5));
    }
}

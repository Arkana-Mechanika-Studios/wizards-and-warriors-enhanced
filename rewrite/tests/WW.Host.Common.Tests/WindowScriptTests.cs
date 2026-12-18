namespace WW.Host.Common.Tests;

/// <summary>
/// The window's input script (--input-script, v17b): its steps read in their time's order, due by the wall's time, and a followed file's lines added later
/// given at once when their time has passed; a line that is no step is refused with its number.
/// </summary>
// new: no original counterpart; tests of WindowScript
public sealed class WindowScriptTests
{
    [Fact]
    public void StepsAreGivenByTheirTime()
    {
        var script = WindowScript.Parse("# the wizard\n2000 click 568 417\n1000 type Alda the Bold\n\n1000 press Return\n3000 hold 514 348\n3500 release 514 348\n4000 mark 01-host\n");
        Assert.Empty(script.Due(999));
        Assert.Equal(["type", "press"], script.Due(1000).Select(s => s.Action));
        var click = Assert.Single(script.Due(2500));
        Assert.Equal((568, 417), (click.X, click.Y));
        Assert.Equal(["hold", "release", "mark"], script.Due(9000).Select(s => s.Action));
        Assert.Empty(script.Pending);
        Assert.Equal("Alda the Bold", WindowScript.Parse("5 type Alda the Bold").Due(5)[0].Text);
        Assert.Equal("Left Shift", WindowScript.Parse("5 down Left Shift").Due(5)[0].Text);
        Assert.Contains("line 2", Assert.Throws<FormatException>(() => WindowScript.Parse("1 click 1 2\n2 jump 3")).Message);
    }

    [Fact]
    public void AFollowedFileGivesTheLinesAddedToIt()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ww-window-script-{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllText(path, "100 click 1 2\n");
            var script = WindowScript.Following(path);
            Assert.Single(script.Due(100));
            File.AppendAllText(path, "0 press Escape\n50 type x");            // the last line not whole yet
            script.Follow();
            Assert.Equal("Escape", Assert.Single(script.Due(200)).Text);
            File.AppendAllText(path, "y\n");
            script.Follow();
            Assert.Equal("xy", Assert.Single(script.Due(200)).Text);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

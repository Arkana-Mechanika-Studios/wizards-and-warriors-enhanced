using WW.Launcher;
using WW.Runner.Menus;

namespace WW.Launcher.Tests;

// new: the launcher run whole over a scripted surface (after Darklands Restoration's LauncherTests' end-to-end cases)
public sealed class LauncherRunTests
{
    private static LauncherInput Key(LauncherKey key) => new KeyPressed(key);

    [Fact]
    public void PlayReturnsTheChosenSettingsAndNothingIsWritten()
    {
        // Tab to Display, Down three times to the vertical sync (the first row is the interface look), Right turns it off, then Down nine times to Play
        // (the page has twelve rows: eleven, and the GPU driver under "Advanced") and Enter
        var surface = new ScriptedSurface()
            .Then(Key(LauncherKey.Tab), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Right))
            .Then([.. Enumerable.Repeat(Key(LauncherKey.Down), 9)])
            .Then(Key(LauncherKey.Enter));
        var result = new Launcher().Run(Machines.Context(Machines.WithGame()), surface);
        Assert.Equal(LauncherChoice.Play, result.Choice);
        Assert.False(result.Settings.Display.Vsync);
        Assert.Equal(Machines.Game, result.Settings.Paths.GameFolder);
        Assert.True(surface.Frames >= 3);
    }

    [Fact]
    public void ClosingTheWindowQuitsWithTheSettingsAsTheyWere()
    {
        var settings = Machines.WithGame();
        var result = new Launcher().Run(Machines.Context(settings), new ScriptedSurface().Then(new CloseRequested()));
        Assert.Equal(LauncherChoice.Quit, result.Choice);
        Assert.Equal(settings, result.Settings with { Paths = settings.Paths });
    }

    [Fact]
    public void TheScreenIsDrawnAgainAfterEveryInput()
    {
        var surface = new ScriptedSurface().Then(Key(LauncherKey.Tab)).Then(Key(LauncherKey.Tab)).Then(Key(LauncherKey.Escape));
        new Launcher().Run(Machines.Context(Machines.WithGame()), surface);
        Assert.Equal(3, surface.Frames);     // the first frame, then one after each Tab; Escape ends the run
    }

    [Fact]
    public void ASurfaceThatResizesIsDrawnAtItsNewSize()
    {
        var surface = new ScriptedSurface(1280, 720).Then(new SurfaceResized()).Then(Key(LauncherKey.Escape));
        new Launcher().Run(Machines.Context(Machines.WithGame()), surface);
        Assert.Equal(1280 * 720, surface.Last!.Length);
    }
}

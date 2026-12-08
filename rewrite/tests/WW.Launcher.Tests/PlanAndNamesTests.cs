using WW.Launcher;
using WW.Runner.Menus;

namespace WW.Launcher.Tests;

// new: when the launcher shows, what the command line fixes, and what is saved (after Darklands Restoration's launcher-reason tests)
public sealed class PlanAndNamesTests
{
    [Theory]
    [InlineData(false, true, false, true, true, LauncherReason.Asked)]      // --setup
    [InlineData(false, false, true, true, true, LauncherReason.Asked)]      // Shift held
    [InlineData(false, false, false, false, true, LauncherReason.GameNotFound)]
    [InlineData(false, false, false, true, false, LauncherReason.FirstRun)]
    [InlineData(false, false, false, false, false, LauncherReason.GameNotFound)]   // no game wins over a first start
    [InlineData(false, true, false, false, false, LauncherReason.Asked)]    // asked wins over everything
    public void TheLauncherShowsForTheReasonsOfDarklandsRestoration(bool no, bool setup, bool shift, bool holds, bool existed, LauncherReason reason) =>
        Assert.Equal(reason, LauncherPlan.Reason(no, setup, shift, holds, existed));

    [Fact]
    public void AConfiguredStartGoesStraightToTheGame() =>
        Assert.Null(LauncherPlan.Reason(noLauncher: false, setupAsked: false, shiftHeld: false, gameFolderHoldsGame: true, settingsFileExisted: true));

    [Theory]
    [InlineData(true, true, true, false, false)]
    [InlineData(true, false, false, false, false)]
    public void NoLauncherShowsItNever(bool no, bool setup, bool shift, bool holds, bool existed) =>
        Assert.Null(LauncherPlan.Reason(no, setup, shift, holds, existed));

    [Fact]
    public void EachFlagFixesItsRow()
    {
        var flags = new Dictionary<string, string> { ["--game"] = @"C:\G", ["--size"] = "800x600", ["--vsync"] = "off", ["--renderer"] = "cpu" };
        var fixedRows = SettingNames.Fixed(flags.GetValueOrDefault, ["--fullscreen"]);
        Assert.Equal("--game", fixedRows[SettingNames.GameFolder]);
        Assert.Equal("--size", fixedRows["Window size"]);
        Assert.Equal("--vsync", fixedRows["Vertical sync"]);
        Assert.Equal("--renderer", fixedRows["Renderer"]);
        Assert.Equal("--fullscreen", fixedRows["Full screen"]);
        Assert.False(fixedRows.ContainsKey("Brightness"));
    }

    [Fact]
    public void NoFlagsFixNothing() => Assert.Empty(SettingNames.Fixed(_ => null, []));

    [Fact]
    public void EveryFixedRowNamesARowThatExists()
    {
        var flags = new[] { "--game", "--saves", "--size", "--vsync", "--msaa", "--gpu-driver", "--renderer", "--gamma", "--ui-scale", "--camera", "--debug-views" };
        var labels = SettingRows.All.Select(r => r.Label).Append(SettingNames.GameFolder).Append(SettingNames.SaveFolder).Append(SettingNames.SavesKept).ToHashSet();
        foreach (var row in SettingNames.Fixed(f => flags.Contains(f) ? "x" : null, ["--fullscreen"]).Keys)
        {
            Assert.Contains(row, labels);
        }
    }

    [Fact]
    public void AFlagsValueNeverReachesTheFile()
    {
        var file = new GameSettings { Display = new DisplaySettings { Width = 1280, Height = 720, Vsync = true } };
        var edited = file with { Display = file.Display with { Width = 800, Height = 600, Vsync = false, Renderer = "cpu" } };
        var saved = SettingNames.ForFile(edited, file, new Dictionary<string, string> { ["Window size"] = "--size", ["Vertical sync"] = "--vsync" });
        Assert.Equal((1280, 720), (saved.Display.Width, saved.Display.Height));
        Assert.True(saved.Display.Vsync);
        Assert.Equal("cpu", saved.Display.Renderer);        // not fixed: the player's change is kept
    }

    [Fact]
    public void AGameFolderGivenOnTheCommandLineIsKeptOnlyWhenTheFileNamesNone()
    {
        var fixedRows = new Dictionary<string, string> { [SettingNames.GameFolder] = "--game" };
        var given = new GameSettings { Paths = new PathSettings { GameFolder = Machines.Game } };
        Assert.Equal(Machines.Game, SettingNames.ForFile(given, new GameSettings(), fixedRows).Paths.GameFolder);
        var named = new GameSettings { Paths = new PathSettings { GameFolder = @"D:\Mine" } };
        Assert.Equal(@"D:\Mine", SettingNames.ForFile(given, named, fixedRows).Paths.GameFolder);
    }
}

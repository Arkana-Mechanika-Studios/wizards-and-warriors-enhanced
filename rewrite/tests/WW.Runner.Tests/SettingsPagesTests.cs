using WW.Content.Text;
using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Playthrough;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The settings pages of release 0.9.0: each page's rows in the player's words, the original's options by its own
/// value names (the safeguard mode's order and its default Guarded), every row's explanation, the hidden settings still read and validated, the old
/// ViewResolution key kept in a map without a problem, the mouse's sensitivity row, and a scripted run keeping the original's mouse.
/// </summary>
// new: replaces nothing in the original; the settings pages are our own
public sealed class SettingsPagesTests
{
    private static IReadOnlyList<string> Labels(string page) => [.. SettingRows.Of(SettingRows.Pages.ToList().IndexOf(page)).Select(r => r.Label)];

    [Fact]
    public void EachPageShowsItsPlayerFacingRows()
    {
        Assert.Equal(["Display", "Mouse", "Keys", "Gameplay", "Sound"], SettingRows.Pages);
        Assert.Equal(["Interface look", "Window size", "Full screen", "Vertical sync", "Anti-aliasing", "Brightness", "Interface scaling", "Interface text",
            "Movie subtitles", "Town view", "Side bands"], Labels("Display"));
        Assert.Equal(["Look button", "Sideways motion", "Up-down motion", "Sensitivity", "Invert up-down"], Labels("Mouse"));
        Assert.Equal(["Random monsters", "Monster difficulty", "Safeguard mode", "View distance", "Game speed", "Fights start in", "Movement arrows", "Look/move cursors", "Tooltips",
            "Tooltip delay", "Rules for new games"], Labels("Gameplay"));
        Assert.Equal(SoundSettings.Names, Labels("Sound"));
        Assert.Equal(["Forward", "Back", "Step left", "Step right", "Turn left", "Turn right", "Look up", "Look down", "Run", "Jump", "Pass", "Time key", "Disarm",
            "Menu", "Centre view", "Override", "Distance in", "Distance out", "Up-down axis", "Pause", "Dialog window", "Talk", "Fight", "Attack", "Magic", "Steal", "Use",
            "Carry", "Automap", "Open settings", "Switch look"], Labels("Keys"));
        // the key rows bind the map's own action ids
        Assert.Equal(KeySettings.Actions.Except(["ViewResolution"]), SettingRows.Of(SettingRows.Pages.ToList().IndexOf("Keys")).Select(r => r.KeyAction));
        // nothing is only stored any more
        Assert.DoesNotContain(SettingRows.All, r => r.Label.Contains("stored", StringComparison.Ordinal));
        Assert.DoesNotContain("stored", new SettingsMenu(new GameSettings()) { }.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLauncherOnlyAndHiddenSettingsAreOnNoGamePage()
    {
        var gpu = Assert.Single(SettingRows.All, r => r.Label == "GPU driver");
        Assert.Equal(RowPlace.Advanced, gpu.Place);
        Assert.Equal(gpu, SettingRows.OnLauncher("Display")[^1]);
        foreach (var hidden in new[] { "Renderer", "Start view", "Debug views", "Tactical pick", "Up-down dead zone", "View resolution" })
        {
            Assert.Equal(RowPlace.Hidden, Assert.Single(SettingRows.All, r => r.Label == hidden).Place);
        }
        var shown = Enumerable.Range(0, SettingRows.Pages.Count).SelectMany(SettingRows.Of).ToList();
        Assert.All(shown, r => Assert.Equal(RowPlace.Shown, r.Place));
        Assert.DoesNotContain(shown, r => r.Label is "GPU driver" or "Renderer" or "Start view" or "Debug views" or "Tactical pick" or "Up-down dead zone");
    }

    [Fact]
    public void EveryRowHasAnExplanationAndTheLineShowsTheHoveredOrSelectedOnes()
    {
        Assert.All(SettingRows.All, r => Assert.False(string.IsNullOrWhiteSpace(r.Help), $"{r.Label} has no explanation"));
        Assert.All(SettingRows.All, r => Assert.True(r.Help.Length <= 90, $"{r.Label}'s explanation is long: {r.Help}"));
        var menu = new SettingsMenu(new GameSettings());
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Gameplay"));
        Assert.Equal("How often random monsters appear in the world (the original's spawn frequency).", menu.Line);   // the selected row
        var safeguard = menu.Rows.ToList().FindIndex(r => r.Label == "Safeguard mode");
        menu.Hover(safeguard);
        Assert.Equal("Protects friendly characters from your clicks; hold Ctrl to override.", menu.Line);
        menu.Press(MenuKey.Down);                                                      // a key gives the line back to the selected row
        Assert.Null(menu.Hovered);
        Assert.Equal(menu.Rows[1].Help, menu.Line);
        menu.Do(MenuCommand.Row, menu.Rows.Count - 1);
        menu.Press(MenuKey.Down);                                                      // on a button: what the * means
        Assert.Equal("* shows after a restart", menu.Line);
        // a key row's binding names its label
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Keys"));
        menu.Do(MenuCommand.Increase, menu.Rows.ToList().FindIndex(r => r.KeyAction == "FightClock"));
        Assert.Equal("Press a key for Time key (Escape gives up)", menu.Line);
    }

    /// <summary>
    /// The original's option names by choice, its options book's order (configstr 25 to 34): the safeguard mode's choice 0 is Safe (gSafeMode 3), 3 Deathmatch
    /// (gSafeMode 0), and the default choice 2 reads Guarded.
    /// </summary>
    [Fact]
    public void TheGameplayRowsShowTheOriginalsNames()
    {
        var row = (string label) => Assert.Single(SettingRows.All, r => r.Label == label);
        var safeguard = row("Safeguard mode");
        var d = new GameSettings();
        Assert.Equal(2, d.Gameplay.SafeMode);
        Assert.Equal("Guarded", safeguard.Value(d));
        Assert.Equal(1, d.RuleInputs().SafeMode);                                              // the global the rules read: 3 - 2
        var names = Enumerable.Range(0, 4).Select(c => safeguard.Value(d with { Gameplay = d.Gameplay with { SafeMode = c } })).ToList();
        Assert.Equal(["Safe", "Protected", "Guarded", "Deathmatch"], names);
        Assert.Equal([3, 2, 1, 0], Enumerable.Range(0, 4).Select(c => (d with { Gameplay = d.Gameplay with { SafeMode = c } }).RuleInputs().SafeMode));
        Assert.Equal("Deathmatch", safeguard.Value(safeguard.Step(d, 1)));
        Assert.Equal("Deathmatch", safeguard.Value(safeguard.Step(safeguard.Step(d, 1), 1)));   // held at the end
        Assert.Equal("Protected", safeguard.Value(safeguard.Step(d, -1)));

        Assert.Equal("Average", row("Random monsters").Value(d));
        Assert.Equal(["Seldom", "Average", "Often"], Enumerable.Range(0, 3).Select(c => row("Random monsters").Value(d with { Gameplay = d.Gameplay with { Encounters = c } })));
        Assert.Equal("Normal", row("Monster difficulty").Value(d));
        Assert.Equal(["Easy", "Normal", "Hard"], Enumerable.Range(0, 3).Select(c => row("Monster difficulty").Value(d with { Gameplay = d.Gameplay with { Difficulty = c } })));
        // the game speed in the original slider's direction: real time at 0, slow time at 10; no phase numbers
        Assert.Equal("0 (real time)", row("Game speed").Value(d));
        Assert.Equal("10 (slow time)", row("Game speed").Value(d with { Gameplay = d.Gameplay with { FightSpeed = 10 } }));
        Assert.Equal("5", row("Game speed").Value(d with { Gameplay = d.Gameplay with { FightSpeed = 5 } }));
        Assert.Equal("100 (far)", row("View distance").Value(d));
        Assert.Equal("0 (near)", row("View distance").Value(d with { Gameplay = d.Gameplay with { ViewDistance = 0 } }));
        Assert.Equal("50", row("View distance").Value(d with { Gameplay = d.Gameplay with { ViewDistance = 50 } }));
        Assert.Equal(("Off", "On"), (row("Movement arrows").Value(d), row("Look/move cursors").Value(d)));
    }

    /// <summary>The names are the original options book's own (its string table's configstr 25 to 34), in its lists' order.</summary>
    [Fact]
    public void TheNamesAreTheOptionsBooksOwn()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the options book's names need WW_GAME_DIR");
            return;
        }
        var strings = TextReaders.ReadStrings(new FolderGameFiles(game).Read(TextReaders.StringFile));
        string[] Items(int list) => [.. ClassicOptionsBook.DropLists[list].Items.Select(n => strings.Text(ClassicOptionsBook.ConfigStrings + n))];
        Assert.Equal(SettingRows.SpawnNames, Items(9));
        Assert.Equal(SettingRows.DifficultyNames, Items(10));
        Assert.Equal(SettingRows.SafeguardNames, Items(11));
    }

    /// <summary>
    /// Our settings screen and the original's options book share the values: a safeguard mode set on our row shows in the book's list, and one chosen in
    /// the book's list reads on our row.
    /// </summary>
    [Fact]
    public void TheSafeguardModeIsSharedWithTheOptionsBook()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the options book needs WW_GAME_DIR");
            return;
        }
        var files = new FolderGameFiles(game);
        var safeguard = Assert.Single(SettingRows.All, r => r.Label == "Safeguard mode");
        var ours = safeguard.Step(new GameSettings(), 1);                                // Guarded -> Deathmatch on our screen
        var book = new OptionsScreen(ours, files, page: ClassicOptionsBook.GamePage, keyScreen: 0, canReset: true);
        var frame = book.Turn(0, 0, PointerButtons.None, 45, null);
        Assert.Contains("Deathmatch", Texts(frame));
        Assert.DoesNotContain("Guarded", Texts(frame));

        // in the book: the safeguard list (drop list 11) opened, its first item (Safe) chosen; our row reads it
        frame = Click(book, frame, OptionsCommand.DropArrow, 11);
        frame = Click(book, frame, OptionsCommand.DropItem, 0);
        Assert.Contains("Safe", Texts(frame));
        Assert.Equal(0, book.Settings.Gameplay.SafeMode);
        Assert.Equal("Safe", safeguard.Value(book.Settings));
        Assert.Equal(3, book.Settings.RuleInputs().SafeMode);
    }

    private static List<string> Texts(ScreenFrame frame) => [.. frame.ElementSpan.ToArray().Select(e => frame.TextOf(e).ToString())];

    private static ScreenFrame Click(OptionsScreen book, ScreenFrame frame, OptionsCommand command, int argument)
    {
        var e = frame.ElementSpan.ToArray().First(e => e.Command == (int)command && e.Argument == argument);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        book.Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld, 45, null);
        return book.Turn(x, y, PointerButtons.None, 45, null);
    }

    /// <summary>The hidden settings stay in the file: read back, validated without a problem, and a bad value still reported.</summary>
    [Fact]
    public void TheHiddenSettingsStillLoadAndValidate()
    {
        var s = new GameSettings
        {
            Display = new DisplaySettings { Renderer = "cpu", GpuDriver = "vulkan" },
            Camera = new CameraSettings { StartView = "overhead", DebugViews = true, TacticalPick = false },
            Mouse = new MouseSettings { DeadZone = 4 },
        };
        var valid = s.Validated(out var none);
        Assert.Empty(none);
        Assert.Equal(("cpu", "vulkan", "overhead", true, false, 4), (valid.Display.Renderer, valid.Display.GpuDriver, valid.Camera.StartView, valid.Camera.DebugViews,
            valid.Camera.TacticalPick, valid.Mouse.DeadZone));
        var bad = (s with { Camera = new CameraSettings { StartView = "sideways" }, Mouse = new MouseSettings { DeadZone = 3 } }).Validated(out var problems);
        Assert.Equal(2, problems.Count);
        Assert.Equal(("party", 0), (bad.Camera.StartView, bad.Mouse.DeadZone));
        // a page's Defaults keep its hidden and launcher-only settings
        var display = SettingRows.Defaults(valid, SettingRows.Pages.ToList().IndexOf("Display"));
        Assert.Equal(("cpu", "vulkan"), (display.Display.Renderer, display.Display.GpuDriver));
        Assert.Equal(4, SettingRows.Defaults(valid, SettingRows.Pages.ToList().IndexOf("Mouse")).Mouse.DeadZone);
        // the gameplay page's Defaults take the tooltips with them
        var tips = new GameSettings { Interface = new InterfaceSettings { Tooltips = false } };
        Assert.True(SettingRows.Defaults(tips, SettingRows.Pages.ToList().IndexOf("Gameplay")).Interface.Tooltips);
    }

    /// <summary>The debug camera's keys are off by default in the release (the settings file or --debug-views turns them on); its other values are kept.</summary>
    [Fact]
    public void TheDebugViewsAreOffByDefault()
    {
        var camera = new CameraSettings();
        Assert.Equal(("party", false, true), (camera.StartView, camera.DebugViews, camera.TacticalPick));
    }

    /// <summary>A map saved with the original's view resolution key (r) loads without a problem, keeps it, and the Keys page does not show it.</summary>
    [Fact]
    public void AnOldMapWithTheViewResolutionKeyLoads()
    {
        var old = new GameSettings
        {
            Keys = new KeySettings { Map = new Dictionary<string, IReadOnlyList<string>> { ["ViewResolution"] = ["R"], ["Jump"] = ["J"] } },
        }.Validated(out var problems);
        Assert.Empty(problems);
        Assert.Equal(["R"], old.Keys.KeysOf("ViewResolution"));
        Assert.Equal(["J"], old.Keys.KeysOf("Jump"));
        Assert.DoesNotContain(SettingRows.Of(SettingRows.Pages.ToList().IndexOf("Keys")), r => r.KeyAction == "ViewResolution");
    }

    [Fact]
    public void TheSensitivityStepsByQuartersFromAQuarterToThree()
    {
        var row = Assert.Single(SettingRows.All, r => r.Label == "Sensitivity");
        var s = new GameSettings();
        Assert.Equal("1.0", row.Value(s));
        Assert.Equal(1.25f, row.Step(s, 1).Mouse.Sensitivity);
        Assert.Equal("1.25", row.Value(row.Step(s, 1)));
        var low = Enumerable.Range(0, 10).Aggregate(s, (a, _) => row.Step(a, -1));
        var high = Enumerable.Range(0, 20).Aggregate(s, (a, _) => row.Step(a, 1));
        Assert.Equal((0.25f, 3f), (low.Mouse.Sensitivity, high.Mouse.Sensitivity));
        Assert.Empty(Problems(low));
        Assert.Empty(Problems(high));
        // a value from an older file between the quarters steps to the next quarter; one out of range is replaced and reported
        Assert.Equal(1.5f, row.Step(s with { Mouse = s.Mouse with { Sensitivity = 1.3f } }, 1).Mouse.Sensitivity);
        Assert.Equal(1f, (s with { Mouse = s.Mouse with { Sensitivity = 5f } }).Validated(out var problems).Mouse.Sensitivity);
        Assert.Single(problems);
        var invert = Assert.Single(SettingRows.All, r => r.Label == "Invert up-down");
        Assert.Equal(("off", "on"), (invert.Value(s), invert.Value(invert.Step(s, 1))));
    }

    /// <summary>A scripted run plays with the original's mouse: sensitivity 1 and no inversion, whatever the player's settings say (the rest kept).</summary>
    [Fact]
    public void AScriptedRunKeepsTheOriginalsMouse()
    {
        var player = new GameSettings { Mouse = new MouseSettings { Sensitivity = 2.5f, InvertUpDown = true, LookButton = 1 }, Gameplay = new GameplaySettings { Encounters = 2 } };
        var scripted = player.ForScriptedRun();
        Assert.Equal((1f, false, 1, 2), (scripted.Mouse.Sensitivity, scripted.Mouse.InvertUpDown, scripted.Mouse.LookButton, scripted.Gameplay.Encounters));
        Assert.Equal((1f, false), (scripted.RuleInputs().Mouse.Sensitivity, scripted.RuleInputs().Mouse.InvertUpDown));
        Assert.Equal((2.5f, true), (player.RuleInputs().Mouse.Sensitivity, player.RuleInputs().Mouse.InvertUpDown));
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the playthrough's settings need WW_GAME_DIR");
            return;
        }
        var run = new PlaythroughRun(new FolderGameFiles(game), 1);
        Assert.Equal((1f, false), (run.Flow.Settings.Mouse.Sensitivity, run.Flow.Settings.Mouse.InvertUpDown));
    }

    private static IReadOnlyList<string> Problems(GameSettings s)
    {
        s.Validated(out var problems);
        return problems;
    }
}

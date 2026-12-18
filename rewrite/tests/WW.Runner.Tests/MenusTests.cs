using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The menus' models by their named commands, keys and clicks through the layout; the settings' rows, defaults and
/// validation; the original's option formulas; the rule inputs set on a walk, and a walk not given them keeping its own.
/// </summary>
// new: replaces nothing in the original; the menus are our own
public sealed class MenusTests
{
    // ---- the list menus ----

    [Fact]
    public void TheMainMenuSkipsWhatCannotBeChosenAndGivesEachCommand()
    {
        var menu = ListMenu.Main(canContinue: false, canStartNew: true, canLoad: true);
        Assert.Equal(MenuCommand.NewGame, menu.Items[menu.Selected].Command);   // continue cannot be chosen: the selection starts past it
        Assert.Equal(MenuCommand.NewGame, menu.Press(MenuKey.Enter));
        menu.Press(MenuKey.Up);                                                   // wraps round past continue to quit
        Assert.Equal(MenuCommand.Quit, menu.Press(MenuKey.Enter));
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        Assert.Equal(MenuCommand.Load, menu.Press(MenuKey.Enter));
        Assert.Equal(MenuCommand.None, menu.Click(MenuCommand.Continue));
        Assert.Equal(MenuCommand.Settings, menu.Click(MenuCommand.Settings));
        Assert.Equal(MenuCommand.None, menu.Press(MenuKey.Back));                // the main menu has no back
    }

    [Fact]
    public void TheInGameMenuGivesEachCommandAndBackResumes()
    {
        var menu = ListMenu.InGame(canSave: true);
        MenuCommand[] expected = [MenuCommand.Resume, MenuCommand.Save, MenuCommand.Load, MenuCommand.Settings, MenuCommand.MainMenu];
        foreach (var command in expected)
        {
            Assert.Equal(command, menu.Press(MenuKey.Enter));
            menu.Press(MenuKey.Down);
        }
        Assert.Equal(MenuCommand.Resume, menu.Press(MenuKey.Back));
        var noSaves = ListMenu.InGame(canSave: false);
        Assert.Equal(MenuCommand.None, noSaves.Click(MenuCommand.Save));
        Assert.Equal(MenuCommand.None, noSaves.Click(MenuCommand.Load));
    }

    [Fact]
    public void AClickThroughTheLayoutGivesTheElementsCommand()
    {
        var screens = MenuScreens.Default;
        var menu = ListMenu.Main(true, true, true);
        var layout = screens.Build(menu);
        var item = screens.Layout.FirstItem;
        for (var i = 0; i < menu.Items.Count; i++)
        {
            var y = item.Top + (i * screens.Layout.ItemStep) + 2;
            Assert.Equal(menu.Items[i].Command, MenuScreens.Pick(layout, item.Left + 2, y).Command);
        }
        Assert.Equal(MenuCommand.None, MenuScreens.Pick(layout, 0, 0).Command);  // the title is text: nothing to click

        // the same commands in another layout: the model does not change
        var moved = new MenuScreens(new MenuLayout { FirstItem = new MenuBox(10, 10, 100, 30), ItemStep = 25 });
        var other = moved.Build(menu);
        Assert.Equal(MenuCommand.Load, MenuScreens.Pick(other, 50, 10 + (2 * 25) + 5).Command);
    }

    [Fact]
    public void TheMenuFramesAreTheHostsMenuKind()
    {
        var frames = new MenuFrames(MenuScreens.Default);
        var frame = frames.Frame(ListMenu.InGame(true));
        Assert.Equal(ScreenKind.Menu, frame.Kind);
        Assert.Equal(7, frame.ElementCount);   // the title, five entries, the notice
        Assert.Equal("Resume", frame.TextOf(frame.ElementSpan[1]).ToString());
        var first = MenuScreens.Default.Layout.FirstItem;
        Assert.Equal((MenuCommand.Resume, 0), frames.Pick(first.Left + 1, first.Top + 1));
    }

    // ---- the settings ----

    [Fact]
    public void EverySettingsRowStepsBothWaysAndBackAgain()
    {
        for (var page = 0; page < SettingRows.Pages.Count; page++)
        {
            foreach (var row in SettingRows.Of(page).Where(r => r.KeyAction is null))
            {
                var start = new GameSettings();
                var up = row.Step(start, 1);
                var down = row.Step(start, -1);
                Assert.True(row.Value(up) != row.Value(start) || row.Value(down) != row.Value(start), $"{row.Label} does not step");
                Assert.Empty(Problems(up));
                Assert.Empty(Problems(down));
            }
        }
    }

    [Fact]
    public void TheSettingsMenuEditsADraftAndAppliesIt()
    {
        GameSettings? applied = null;
        IReadOnlyList<string> restart = [];
        var menu = new SettingsMenu(new GameSettings()) { Applied = (s, r) => (applied, restart) = (s, r) };
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Gameplay"));
        var encounters = menu.Rows.ToList().FindIndex(r => r.Label == "Random monsters");
        menu.Do(MenuCommand.Increase, encounters);
        Assert.Equal(2, menu.Draft.Gameplay.Encounters);
        Assert.Equal(1, menu.Current.Gameplay.Encounters);
        Assert.True(menu.Changed);
        menu.Press(MenuKey.Left);                        // the selected row (encounters) one step down
        Assert.Equal(1, menu.Draft.Gameplay.Encounters);
        menu.Do(MenuCommand.Increase, encounters);
        menu.Do(MenuCommand.Apply, 0);
        Assert.Equal(2, applied!.Gameplay.Encounters);
        Assert.Empty(restart);
        Assert.False(menu.Changed);

        // a display row that waits for a restart is named
        menu.Do(MenuCommand.Tab, 0);
        menu.Do(MenuCommand.Increase, menu.Rows.ToList().FindIndex(r => r.Label == "Anti-aliasing"));
        menu.Do(MenuCommand.Apply, 0);
        Assert.Equal(["Anti-aliasing"], restart);
        Assert.Equal(8, applied.Display.Msaa);

        // defaults reset the page in the draft only; back closes
        menu.Do(MenuCommand.Defaults, 0);
        Assert.Equal(4, menu.Draft.Display.Msaa);
        Assert.Equal(8, menu.Current.Display.Msaa);
        menu.Press(MenuKey.Back);
        Assert.True(menu.Closed);
    }

    [Fact]
    public void TheKeysAndButtonsOfTheSettingsMenu()
    {
        var menu = new SettingsMenu(new GameSettings());
        menu.Press(MenuKey.Up);                                  // from the first row up: the last button (Back)
        Assert.Equal(menu.Rows.Count + SettingsMenu.Buttons.Count - 1, menu.Selected);
        menu.Press(MenuKey.Right);                               // on a button: the next page
        Assert.Equal(1, menu.Page);
        menu.Press(MenuKey.Left);
        menu.Press(MenuKey.Left);                                // wraps to the last page
        Assert.Equal(SettingRows.Pages.Count - 1, menu.Page);
        menu.Do(MenuCommand.Row, 2);
        Assert.Equal(2, menu.Selected);
    }

    [Fact]
    public void AKeyRowBindsTheNextKeyAndTakesItFromAnotherAction()
    {
        var menu = new SettingsMenu(new GameSettings());
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Keys"));
        var jump = menu.Rows.ToList().FindIndex(r => r.KeyAction == "Jump");
        menu.Do(MenuCommand.Increase, jump);
        Assert.Equal("Jump", menu.Binding);
        Assert.True(menu.KeyPressed("Up"));
        Assert.Null(menu.Binding);
        Assert.Equal(["Up"], menu.Draft.Keys.KeysOf("Jump"));
        Assert.Equal(["Keypad 8"], menu.Draft.Keys.KeysOf("Forward"));  // Up was Forward's: taken from it
        menu.Do(MenuCommand.Decrease, jump);                      // a key row's step down: its default keys
        Assert.Equal(["Keypad 0"], menu.Draft.Keys.KeysOf("Jump"));
        menu.Do(MenuCommand.Increase, jump);
        menu.Press(MenuKey.Back);                                 // gives up the binding, does not close
        Assert.Null(menu.Binding);
        Assert.False(menu.Closed);
    }

    [Fact]
    public void ValidationReplacesWhatIsOutOfRange()
    {
        var bad = new GameSettings
        {
            Display = new DisplaySettings { Width = 10, Msaa = 3, Renderer = "metal", Gamma = 9f },
            Mouse = new MouseSettings { LookButton = 7, DeadZone = 2 },
            Gameplay = new GameplaySettings { Encounters = 5, SafeMode = -1, ViewDistance = 101 },
            Sound = new SoundSettings { Volumes = [1, 2] },
            Keys = new KeySettings { Map = new Dictionary<string, IReadOnlyList<string>> { ["Fly"] = ["F"], ["Menu"] = [] } },
        };
        var valid = bad.Validated(out var problems);
        Assert.Equal(12, problems.Count);
        Assert.Equal((1280, 4, "gpu", 1f), (valid.Display.Width, valid.Display.Msaa, valid.Display.Renderer, valid.Display.Gamma));
        Assert.Equal((0, 0), (valid.Mouse.LookButton, valid.Mouse.DeadZone));
        Assert.Equal((1, 2, 100), (valid.Gameplay.Encounters, valid.Gameplay.SafeMode, valid.Gameplay.ViewDistance));
        Assert.Equal([100, 75, 100, 100, 100], valid.Sound.Volumes);
        Assert.Equal(["Escape"], valid.Keys.KeysOf("Menu"));
        Assert.Equal(["Keypad 8", "Up"], valid.Keys.KeysOf("Forward"));  // missing from the map: its default
    }

    /// <summary>The town's view has the panels at the edges and the side bands blurred by default; an unknown value is replaced by the default and reported.</summary>
    [Fact]
    public void TheTownViewAndTheSideBandsAreSettings()
    {
        var d = new DisplaySettings();
        Assert.Equal(("edges", "blurred"), (d.TownView, d.SideBands));
        var valid = new GameSettings { Display = new DisplaySettings { TownView = "panoramic", SideBands = "pink" } }.Validated(out var problems);
        Assert.Equal(2, problems.Count);
        Assert.Equal(("edges", "blurred"), (valid.Display.TownView, valid.Display.SideBands));
        var wide = new GameSettings { Display = new DisplaySettings { TownView = "original", SideBands = "black" } }.Validated(out var none);
        Assert.Empty(none);
        Assert.Equal(("original", "black"), (wide.Display.TownView, wide.Display.SideBands));
        Assert.Contains(SettingRows.All, r => r.Page == "Display" && r.Label == "Town view");
        Assert.Contains(SettingRows.All, r => r.Page == "Display" && r.Label == "Side bands");
    }

    /// <summary>
    /// The interface's scaling is sharp-bilinear by default; smooth, whole steps and FSR are kept as written (an older file's "smooth" stays
    /// smooth); an unknown value becomes sharp and is reported; the settings row steps through all four and names each.
    /// </summary>
    [Fact]
    public void TheInterfaceScalingIsSharpByDefaultAndKeepsTheOthers()
    {
        Assert.Equal("sharp", new DisplaySettings().UiScaling);
        Assert.Equal(["sharp", "smooth", "integer", "fsr"], DisplaySettings.UiScalings);
        foreach (var scaling in DisplaySettings.UiScalings)
        {
            var kept = new GameSettings { Display = new DisplaySettings { UiScaling = scaling } }.Validated(out var none);
            Assert.Empty(none);
            Assert.Equal(scaling, kept.Display.UiScaling);
        }
        var unknown = new GameSettings { Display = new DisplaySettings { UiScaling = "hq4x" } }.Validated(out var problems);
        Assert.Single(problems);
        Assert.Equal("sharp", unknown.Display.UiScaling);

        // "xbrz" was a choice before 0.9.0 (dropped for its licence): an older file that holds it loads as sharp, with nothing reported to the player
        var dropped = new GameSettings { Display = new DisplaySettings { UiScaling = "xbrz" } }.Validated(out var droppedProblems);
        Assert.Empty(droppedProblems);
        Assert.Equal("sharp", dropped.Display.UiScaling);

        var row = Assert.Single(SettingRows.All, r => r.Page == "Display" && r.Label == "Interface scaling");
        var s = new GameSettings();
        var seen = new List<string>();
        for (var i = 0; i < DisplaySettings.UiScalings.Count; i++)
        {
            seen.Add(s.Display.UiScaling);
            Assert.False(string.IsNullOrEmpty(row.Value(s)));
            s = row.Step(s, 1);
        }
        Assert.Equal(DisplaySettings.UiScalings, seen);
        Assert.Equal("sharp", s.Display.UiScaling);       // round again
        Assert.Equal(4, DisplaySettings.UiScalings.Select(SettingRows.UiScalingName).Distinct().Count());
    }

    // ---- the interface look ----

    /// <summary>
    /// The interface look switch: Enhanced to Original sets each part to the original's (sharp, the town 4:3, black bands)
    /// and keeps the player's own choices; back to Enhanced gives them back exactly, not the defaults; the key does the same both ways.
    /// </summary>
    [Fact]
    public void TheLookSwitchGoesToTheOriginalAndBackToThePlayersOwnChoices()
    {
        var own = new GameSettings { Display = new DisplaySettings { UiScaling = "fsr", TownView = "edges", SideBands = "blurred", Gamma = 1.4f } };
        var row = Assert.Single(SettingRows.All, r => r.Page == "Display" && r.Label == "Interface look");
        Assert.Same(row, SettingRows.Of(0)[0]);                                         // the first row of the Display page
        Assert.Equal("Enhanced", row.Value(own));

        var original = row.Step(own, 1);
        Assert.Equal(("sharp", "original", "black", "original"), (original.Display.UiScaling, original.Display.TownView, original.Display.SideBands,
            original.Display.InterfaceLook));
        Assert.Equal("Original", row.Value(original));
        Assert.Equal(1.4f, original.Display.Gamma);                                     // nothing but the look's parts
        Assert.Equal("fsr", original.Display.EnhancedLook["uiScaling"]);

        var back = row.Step(original, 1);
        Assert.Equal(("fsr", "edges", "blurred", "enhanced"), (back.Display.UiScaling, back.Display.TownView, back.Display.SideBands, back.Display.InterfaceLook));
        Assert.Empty(back.Display.EnhancedLook);

        // the key: the same round trip, and the file keeps the choices while the look is the original's
        var keyed = own.LookToggled();
        Assert.Equal("original", keyed.Display.InterfaceLook);
        var reread = keyed.Validated(out var problems);
        Assert.Empty(problems);
        Assert.Equal("fsr", reread.LookToggled().Display.UiScaling);
        Assert.Equal(("fsr", "edges", "blurred"), (reread.LookToggled().Display.UiScaling, reread.LookToggled().Display.TownView, reread.LookToggled().Display.SideBands));
    }

    /// <summary>A part changed while the look is the original's makes it Custom; set back, it reads Original again; a part changed in Enhanced stays Enhanced.</summary>
    [Fact]
    public void APartChangedInTheOriginalLookMakesItCustom()
    {
        var scaling = Assert.Single(SettingRows.All, r => r.Label == "Interface scaling");
        var look = Assert.Single(SettingRows.All, r => r.Label == "Interface look");
        var original = new GameSettings { Display = new DisplaySettings { UiScaling = "fsr" } }.LookToggled();
        var custom = scaling.Step(original, 1);
        Assert.Equal(("smooth", "custom"), (custom.Display.UiScaling, custom.Display.InterfaceLook));
        Assert.StartsWith("Custom", look.Value(custom));
        Assert.Equal("original", scaling.Step(custom, -1).Display.InterfaceLook);
        // from Custom the key goes to the original's look, the row up to Enhanced (the choices kept before Original)
        Assert.Equal(("sharp", "original"), (custom.LookToggled().Display.UiScaling, custom.LookToggled().Display.InterfaceLook));
        Assert.Equal(("fsr", "enhanced"), (look.Step(custom, 1).Display.UiScaling, look.Step(custom, 1).Display.InterfaceLook));
        // in Enhanced a part is the player's own choice
        var enhanced = scaling.Step(new GameSettings(), 1);
        Assert.Equal(("smooth", "enhanced"), (enhanced.Display.UiScaling, enhanced.Display.InterfaceLook));
        // the settings menu's Defaults on the Display page: Enhanced and the default parts
        Assert.Equal("enhanced", SettingRows.Defaults(custom, 0).Display.InterfaceLook);
    }

    /// <summary>The file's look is validated: an unknown look becomes Enhanced, unknown kept choices are left out, a hand-edited original look reads Custom.</summary>
    [Fact]
    public void TheLookInTheFileIsValidated()
    {
        var bad = new GameSettings
        {
            Display = new DisplaySettings
            {
                InterfaceLook = "retro", EnhancedLook = new Dictionary<string, string> { ["uiScaling"] = "hq4x", ["colour"] = "sepia", ["townView"] = "edges" },
            },
        }.Validated(out var problems);
        Assert.Equal(3, problems.Count);
        Assert.Equal("enhanced", bad.Display.InterfaceLook);
        Assert.Equal(new Dictionary<string, string> { ["townView"] = "edges" }, bad.Display.EnhancedLook);
        var edited = new GameSettings { Display = new DisplaySettings { InterfaceLook = "original", UiScaling = "smooth" } }.Validated(out var none);
        Assert.Empty(none);
        Assert.Equal("custom", edited.Display.InterfaceLook);
        Assert.Equal("enhanced", new GameSettings().Validated(out _).Display.InterfaceLook);
        Assert.All(InterfaceLooks.Parts, p => Assert.Contains(p.Original, p.Choices));
    }

    /// <summary>
    /// The program's own keys: Alt-T opens the settings and Ctrl-F9 switches the look by default (the original binds no Alt chord and nothing from F7 to F12);
    /// a chord binds to them as pressed, every other action takes the key without its modifiers; an older map gets them.
    /// </summary>
    [Fact]
    public void TheSettingsAndLookKeysAreChordsAndRebindable()
    {
        var keys = new KeySettings();
        Assert.Equal(["Alt+T"], keys.KeysOf("Settings"));
        Assert.Equal(["Ctrl+F9"], keys.KeysOf("InterfaceLook"));
        Assert.Equal((true, false, "F9"), KeySettings.Split("Ctrl+F9"));
        Assert.Equal((true, true, "T"), KeySettings.Split("alt+Ctrl+T"));
        Assert.Equal((false, false, "Keypad +"), KeySettings.Split("Keypad +"));
        Assert.Equal("Ctrl+Alt+T", KeySettings.Chord(true, true, "T"));
        Assert.Contains(SettingRows.Of(SettingRows.Pages.ToList().IndexOf("Keys")), r => r.KeyAction == "Settings");

        var menu = new SettingsMenu(new GameSettings());
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Keys"));
        menu.Do(MenuCommand.Increase, menu.Rows.ToList().FindIndex(r => r.KeyAction == "Settings"));
        Assert.True(menu.KeyPressed("Ctrl+O"));
        Assert.Equal(["Ctrl+O"], menu.Draft.Keys.KeysOf("Settings"));
        menu.Do(MenuCommand.Increase, menu.Rows.ToList().FindIndex(r => r.KeyAction == "Jump"));
        Assert.True(menu.KeyPressed("Alt+J"));
        Assert.Equal(["J"], menu.Draft.Keys.KeysOf("Jump"));

        // a map saved before these keys existed takes them; T stays the fight clock's
        var older = new GameSettings { Keys = new KeySettings { Map = new Dictionary<string, IReadOnlyList<string>> { ["FightClock"] = ["T"] } } }.Validated(out var problems);
        Assert.Empty(problems);
        Assert.Equal(["Alt+T"], older.Keys.KeysOf("Settings"));
        Assert.Equal(["T"], older.Keys.KeysOf("FightClock"));
    }

    /// <summary>The look switched while the settings are open: the draft takes the look and keeps its other edits.</summary>
    [Fact]
    public void TheLookKeyInTheOpenSettingsKeepsTheirOtherEdits()
    {
        var menu = new SettingsMenu(new GameSettings());
        menu.Do(MenuCommand.Increase, menu.Rows.ToList().FindIndex(r => r.Label == "Brightness"));
        var applied = new GameSettings().LookToggled();
        menu.LookChanged(applied);
        Assert.Equal(("original", "black", 1.1f), (menu.Draft.Display.InterfaceLook, menu.Draft.Display.SideBands, menu.Draft.Display.Gamma));
        Assert.Equal("original", menu.Current.Display.InterfaceLook);
        Assert.Contains("Original", menu.Notice);
    }

    // ---- the original's options ----

    [Fact]
    public void TheOptionFormulasAreTheOriginals()
    {
        // gSafeMode = 3 - choice; gViewDist = (int)(v * 0.01 * 8) + 8 held to 8 .. 16; phase = (int)(v * 0.1 * 900) + 100 held to 100 .. 1000
        Assert.Equal([3, 2, 1, 0], Enumerable.Range(0, 4).Select(RuleOptions.SafeModeOf));
        Assert.Equal([8, 8, 12, 15, 16], new[] { 0, 12, 50, 99, 100 }.Select(RuleOptions.ViewDistanceOf));
        Assert.Equal([100, 190, 1000], new[] { 0, 1, 10 }.Select(RuleOptions.PhaseClockOf));
        // the defaults are the original's Medium set: spawn 1, difficulty 1, safe mode choice 2 (gSafeMode 1), the GOG dead zone 0;
        // the view distance is ours: the slider's top, 100 (16 tiles, the original's farthest), not Medium's 50 (12 tiles)
        var rules = new GameSettings().RuleInputs();
        Assert.Equal((1, 1, 1, 16, 0), (rules.SpawnFrequency, rules.Difficulty, rules.SafeMode, rules.ViewDistance, rules.Mouse.DeadZone));
        // the mouse look is ours (v18e): direct, the same turn at any frame rate; scripted runs keep the original filter
        Assert.Equal(new WW.Core.PartyMovement.MouseOptions(DeadZone: 0, Direct: true), rules.Mouse);
    }

    [Fact]
    public void TheRuleInputsAreSetOnTheWalkAndOnTheWorldsItBuilds()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var own = (game.World.EncounterState.SpawnFrequency, game.World.Sky.ViewDistance, game.World.Mouse);
        Assert.Null(game.Options);                       // a walk not given options keeps its own values (a replay's, a script's)
        var settings = new GameSettings
        {
            Gameplay = new GameplaySettings { Encounters = 2, ViewDistance = 0 },
            Mouse = new MouseSettings { DeadZone = 4, LookButton = 1 },
        };
        settings.ApplyTo(game);
        Assert.Equal(2, game.World.EncounterState.SpawnFrequency);
        Assert.Equal(8, game.World.Sky.ViewDistance);
        Assert.NotSame(own.Mouse, game.World.Mouse);
        Assert.Equal((1, 12), (own.SpawnFrequency, own.ViewDistance)); // 12: the start-up medium graphics set (replay.md V.2)
    }

    // ---- the main menu's load screen ----

    [Fact]
    public void TheMainMenusLoadScreenGivesTheResumedSlotsBytes()
    {
        var folder = WalkGameTests.GameFolder();
        var bytes = folder is null ? null : FixtureSave(folder);
        if (folder is null || bytes is null)
        {
            return;
        }
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]> { [2] = bytes }, new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Local));
        var screen = new MenuLoadScreen(saves, new FolderGameFiles(folder));
        var frame = screen.Turn(0, 0, PointerButtons.None, 16, default);
        Assert.Equal(ScreenKind.SaveLoad, frame.Kind);
        Assert.False(screen.Closed);
        // the slot's field, then the resume button, by their values (the classic layout's argument is the original's field value) in the frame
        Click(screen, frame, (int)WW.Core.Screens.SaveLoadCommand.Slot + 2);
        frame = screen.Turn(0, 0, PointerButtons.None, 300, default);
        Click(screen, frame, (int)WW.Core.Screens.SaveLoadCommand.Resume);
        for (var turn = 0; turn < 20 && !screen.Closed; turn++)
        {
            screen.Turn(0, 0, PointerButtons.None, 100, default);
        }
        Assert.True(screen.Closed);
        Assert.Equal(bytes, screen.Chosen);
    }

    // a click on the element of a field value in the frame
    private static void Click(MenuLoadScreen screen, ScreenFrame frame, int value)
    {
        foreach (var e in frame.ElementSpan.ToArray())
        {
            if (e.Command != 0 && e.Argument == value)
            {
                screen.Turn((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), PointerButtons.LeftPressed | PointerButtons.LeftHeld, 16, default);
                screen.Turn((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), PointerButtons.None, 300, default);
                return;
            }
        }
        Assert.Fail($"no element of value {value}");
    }

    private static IReadOnlyList<string> Problems(GameSettings s)
    {
        s.Validated(out var problems);
        return problems;
    }

    private static byte[]? FixtureSave(string game)
    {
        var path = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private static WalkStart? Start()
    {
        if (WalkGameTests.GameFolder() is not { } game || FixtureSave(game) is not { } bytes)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the menus' walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(bytes), new FolderGameFiles(game));
    }

}

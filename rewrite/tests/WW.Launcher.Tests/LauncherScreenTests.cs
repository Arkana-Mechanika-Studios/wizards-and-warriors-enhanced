using WW.Launcher;
using WW.Runner.Menus;
using static WW.Launcher.LauncherScreen;

namespace WW.Launcher.Tests;

// new: the screen's input and drawing (after Darklands Restoration's LauncherTests and LauncherLayoutTests, for this screen's rows and pages)
public sealed class LauncherScreenTests
{
    private static (LauncherScreen Screen, LauncherModel Model, ScriptedSurface Surface, Canvas Canvas) Open(LauncherContext? context = null, ScriptedSurface? surface = null)
    {
        context ??= Machines.Context(Machines.WithGame());
        surface ??= new ScriptedSurface();
        var model = new LauncherModel(context);
        var screen = new LauncherScreen(model, context, surface);
        var canvas = new Canvas(surface.Size.Width, surface.Size.Height);
        screen.Render(canvas);
        return (screen, model, surface, canvas);
    }

    private static LauncherChoice? Send(LauncherScreen screen, Canvas canvas, params LauncherInput[] inputs)
    {
        LauncherChoice? choice = null;
        foreach (var input in inputs)
        {
            choice ??= screen.Handle(input);
            screen.Render(canvas);
        }
        return choice;
    }

    private static LauncherInput Key(LauncherKey key, bool shift = false) => new KeyPressed(key, shift);

    private static LauncherInput[] Click(Rect area) => [new PointerPressed(area.X + (area.Width / 2), area.Y + (area.Height / 2)), new PointerReleased(area.X + (area.Width / 2), area.Y + (area.Height / 2))];

    [Fact]
    public void ItStartsOnTheFilesPageAtPlayWhenTheGameCanStart()
    {
        var (screen, _, _, _) = Open();
        Assert.Equal("Files", screen.Page);
        Assert.Equal((Kind.Play, 0), screen.Focus);
    }

    // two mods installed and a refused one; gems and yellow clash (both set item 164's name), other combines with either
    private static LauncherContext WithMods(params string[] chosen) => Machines.Context(Machines.WithGame() with { Packs = new PackSettings { Mods = chosen } }) with
    {
        Mods = [new("gems", "Gem names", "1.0"), new("yellow", "Yellow gems", "2.0"), new("other", "Other", "1.0"), new("broken", "broken", "", "mod.json is not JSON")],
        ModClashes = ids => ids.Contains("gems") && ids.Contains("yellow") ? [new LauncherModClash("gems", "yellow", "Gem names and Yellow gems both change items 164 name")] : [],
    };

    /// <summary>The Mods page: a row per installed mod, ticked for new games by a step (packs.mods), a refused one not, a chosen one not installed dropped by a step.</summary>
    [Fact]
    public void TheModsPageTicksTheModsOfNewGames()
    {
        var (screen, model, _, canvas) = Open(WithMods("other", "gone"));
        Send(screen, canvas, Key(LauncherKey.Tab, shift: true));
        Assert.Equal("Mods", screen.Page);
        Assert.Equal(["Gem names 1.0", "Yellow gems 2.0", "Other 1.0", "broken", "gone"], model.ModRows.Select(r => r.Label));
        Assert.Equal([LauncherModel.ModOff, LauncherModel.ModOff, LauncherModel.ModOn, LauncherModel.ModRefused, LauncherModel.ModMissing],
            model.ModRows.Select(r => r.Value(model.Settings)));
        Send(screen, canvas, Key(LauncherKey.Right));                                         // tick the first
        Assert.Equal(["other", "gone", "gems"], model.Settings.Packs.Mods);
        Assert.Null(screen.Message);
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Right));    // untick Other
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Right));                  // the refused one does not tick
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Left));                   // the missing one is dropped
        Assert.Equal(["gems"], model.Settings.Packs.Mods);
        Assert.Equal(["gems"], model.Result().Packs.Mods);
        Assert.Contains("does not use this mod: mod.json is not JSON", model.ModRows[3].Help);
        Assert.NotEmpty(screen.Areas(Kind.Row, 4, Part.Next));
    }

    /// <summary>
    /// A ticked look mod says it applies to every game; a folder of the packs folders that is not a mod is listed greyed, with no arrows and its reason in one
    /// line, and does not tick; a refused mod is greyed too.
    /// </summary>
    [Fact]
    public void TheModsPageMarksLookModsAndSaysWhyAFolderIsNotAMod()
    {
        var context = Machines.Context(Machines.WithGame() with { Packs = new PackSettings { Mods = ["portraits"] } }) with
        {
            Mods = [new("portraits", "Fixed portraits", "1.0") { Look = true }, new("broken", "broken", "", "mod.json is not JSON"),
                new("mods/pictures", "pictures", "", "it holds no pack.json ...") { Why = t => t.Of("launcher.refused.noModJson", "pictures") }],
        };
        var (screen, model, _, canvas) = Open(context);
        Send(screen, canvas, Key(LauncherKey.Tab, shift: true));
        Assert.Equal([LauncherModel.ModOnLook, LauncherModel.ModRefused, LauncherModel.ModRefused], model.ModRows.Select(r => r.Value(model.Settings)));
        Assert.Equal("Applies to every game", LauncherModel.ModOnLook);
        Assert.StartsWith("Whether every game shows Fixed portraits, a saved one too", model.ModRows[0].Help);
        Assert.Equal("pictures: no mod.json, so it is not a mod (see SETTINGS.md, Packs)", model.ModRows[2].Help);
        Assert.Equal([false, true, true], model.ModRows.Select(model.Greyed));
        Assert.NotEmpty(screen.Areas(Kind.Row, 0, Part.Next));
        Assert.Empty(screen.Areas(Kind.Row, 2, Part.Next));
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Right));
        Assert.Equal(["portraits"], model.Settings.Packs.Mods);
        Assert.Equal("pictures: no mod.json, so it is not a mod (see SETTINGS.md, Packs)", screen.RowHelp());
    }

    /// <summary>Two mods that clash: their rows say so, the message names them, and Play goes to the Mods page instead of starting.</summary>
    [Fact]
    public void ClashingModsAreShownAndPlayWaitsUntilOneIsUnticked()
    {
        var (screen, model, _, canvas) = Open(WithMods("gems"));
        Send(screen, canvas, Key(LauncherKey.Tab, shift: true), Key(LauncherKey.Down), Key(LauncherKey.Right));
        Assert.Equal([LauncherModel.ModClashing, LauncherModel.ModClashing, LauncherModel.ModOff], model.ModRows.Take(3).Select(r => r.Value(model.Settings)));
        Assert.Equal("These mods cannot be played together: Gem names and Yellow gems both change items 164 name. Untick one of them.", screen.Message);
        Send(screen, canvas, Key(LauncherKey.Tab));
        Assert.Equal("Files", screen.Page);
        Assert.Null(Send(screen, canvas, Click(screen.Area(Kind.Play))));
        Assert.Equal("Mods", screen.Page);
        Assert.StartsWith("These mods cannot be played together", screen.Message);
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Right));                  // untick Yellow gems
        Assert.Empty(model.ModClashes);
        Assert.Equal(LauncherChoice.Play, Send(screen, canvas, Click(screen.Area(Kind.Play))));
    }

    [Fact]
    public void AnEmptyModsPageSaysNoModIsInstalled()
    {
        var (screen, model, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Tab, shift: true));
        Assert.Equal(("Mods", 0), (screen.Page, screen.RowCount));
        Assert.Empty(model.ModRows);
        Assert.Contains("packs/mods", NoModsHeading);
    }

    [Fact]
    public void ItStartsAtTheGameFolderWhenThereIsNoGame()
    {
        var context = Machines.Context(reason: LauncherReason.GameNotFound) with { CheckGameFolder = _ => null };
        var (screen, model, _, _) = Open(context);
        Assert.False(model.CanPlay);
        Assert.Equal((Kind.Row, 0), screen.Focus);
    }

    [Fact]
    public void ThePlayButtonStartsTheGameWhenItCan()
    {
        var (screen, _, _, canvas) = Open();
        Assert.Equal(LauncherChoice.Play, Send(screen, canvas, Key(LauncherKey.Enter)));
    }

    [Fact]
    public void PlayWithoutAGameFolderAsksForOneInsteadOfStarting()
    {
        var context = Machines.Context(reason: LauncherReason.GameNotFound) with { CheckGameFolder = _ => null };
        var (screen, _, _, canvas) = Open(context);
        Assert.Null(Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Enter)));
        Assert.Contains("Choose the folder", screen.Message);
        Assert.Equal("Files", screen.Page);
    }

    [Fact]
    public void EscapeAndTheCloseButtonQuit()
    {
        var (screen, _, _, canvas) = Open();
        Assert.Equal(LauncherChoice.Quit, Send(screen, canvas, Key(LauncherKey.Escape)));
        Assert.Equal(LauncherChoice.Quit, Send(screen, canvas, new CloseRequested()));
    }

    [Fact]
    public void TabGoesThroughThePagesAndShiftTabBack()
    {
        var (screen, _, _, canvas) = Open();
        var pages = new List<string>();
        for (var i = 0; i < LauncherModel.Pages.Count; i++)
        {
            Send(screen, canvas, Key(LauncherKey.Tab));
            pages.Add(screen.Page);
        }
        Assert.Equal(["Display", "Sound", "Mods", "Files"], pages);
        Send(screen, canvas, Key(LauncherKey.Tab, shift: true));
        Assert.Equal("Mods", screen.Page);
    }

    /// <summary>
    /// The Display page: the game's own rows, then the launcher's only (the GPU driver) under the "Advanced" heading; the notice shows the explanation of the
    /// row in focus, and of the row under the pointer while it is there; every explanation fits the notice's two lines.
    /// </summary>
    [Fact]
    public void TheRowsExplainThemselvesAndTheGpuDriverIsAdvanced()
    {
        var (screen, _, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Tab));
        var rows = LauncherModel.RowsOf("Display");
        Assert.Equal("GPU driver", rows[^1].Label);
        Assert.Equal(RowPlace.Advanced, rows[^1].Place);
        Assert.Equal(SettingRows.Of(0), rows.Take(rows.Count - 1));
        Assert.Equal(rows[0].Help, string.Join(" ", screen.NoticeLines));                       // the row in focus
        // the page scrolls (more rows than its room): the wheel turned towards the player to its end, the focus kept on a row shown
        Send(screen, canvas, new WheelTurned(-20));
        Assert.Contains(screen.Focus.Index, screen.ShownRows);
        Assert.NotEqual(rows.Count - 1, screen.Focus.Index);
        Assert.Equal(rows[screen.Focus.Index].Help, string.Join(" ", screen.NoticeLines));
        var gpu = screen.Area(Kind.Row, rows.Count - 1);
        Send(screen, canvas, new PointerMoved(gpu.X + 4, gpu.Y + (gpu.Height / 2)));
        Assert.Equal(rows[^1].Help, string.Join(" ", screen.NoticeLines));                     // the row under the pointer
        var before = screen.Area(Kind.Row, rows.Count - 2);
        Assert.True(gpu.Y - before.Bottom >= before.Height / 2, "the heading takes a row's room between the rows");
        foreach (var page in LauncherModel.Pages.Where(p => p != LauncherModel.FilesPage))
        {
            Send(screen, canvas, new PointerMoved(0, 0));
            while (screen.Page != page || screen.Focus != (Kind.Row, 0))
            {
                Send(screen, canvas, Key(LauncherKey.Tab));
            }
            for (var i = 0; i < screen.RowCount; i++)
            {
                Assert.Equal(LauncherModel.RowsOf(page)[i].Help, string.Join(" ", screen.NoticeLines));
                Assert.DoesNotContain(screen.NoticeLines, l => l.Contains('…'));
                Send(screen, canvas, Key(LauncherKey.Down));
            }
        }
    }

    [Fact]
    public void ClickingATabOpensItsPage()
    {
        var (screen, _, _, canvas) = Open();
        Send(screen, canvas, Click(screen.Area(Kind.Tab, 2)));
        Assert.Equal("Sound", screen.Page);
    }

    /// <summary>The Files page's last row is the rules of new games, the game's own Gameplay row: it explains itself and steps the same <c>rules</c>.</summary>
    [Fact]
    public void TheFilesPageEndsWithTheRulesOfNewGames()
    {
        var (screen, model, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Tab), Key(LauncherKey.Tab), Key(LauncherKey.Tab), Key(LauncherKey.Tab));   // round to the Files page: the first row in focus
        Assert.Equal("Files", screen.Page);
        Assert.Equal(LauncherModel.FileRows + 1, screen.RowCount);
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down));
        Assert.Equal((Kind.Row, LauncherModel.FileRows), screen.Focus);
        Assert.Equal(LauncherModel.NewGameRules.Help, string.Join(" ", screen.NoticeLines));
        Assert.DoesNotContain(screen.NoticeLines, l => l.Contains('…'));
        Send(screen, canvas, Key(LauncherKey.Right));
        Assert.Equal("classic", model.Settings.Rules);
        Send(screen, canvas, Key(LauncherKey.Left));
        Assert.Equal("fixed", model.Settings.Rules);
        var rules = screen.Area(Kind.Row, LauncherModel.FileRows);
        Assert.True(rules.Bottom <= screen.Area(Kind.Play, 0).Y || rules.Right <= screen.Area(Kind.Play, 0).X, "the row stays above the buttons");
    }

    [Fact]
    public void ArrowsStepTheRowInFocusAndTheStepIsTheMenusStep()
    {
        var (screen, model, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Tab), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Down));   // Display: the fourth row is the vertical sync
        Assert.Equal((Kind.Row, 3), screen.Focus);
        Send(screen, canvas, Key(LauncherKey.Right));
        Assert.False(model.Settings.Display.Vsync);
        Send(screen, canvas, Key(LauncherKey.Left));
        Assert.True(model.Settings.Display.Vsync);
    }

    [Fact]
    public void ClickingAnArrowOrAValueSteps()
    {
        var (screen, model, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Tab));
        Send(screen, canvas, Click(screen.Area(Kind.Row, 2, Part.Next)));        // the full screen row (the first is the interface look)
        Assert.True(model.Settings.Display.Fullscreen);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 2, Part.Previous)));
        Assert.False(model.Settings.Display.Fullscreen);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 2)));                    // the value itself steps on
        Assert.True(model.Settings.Display.Fullscreen);
    }

    [Fact]
    public void AFixedRowShowsItsFlagAndSaysSoWhenStepped()
    {
        var context = Machines.Context(Machines.WithGame(), new Dictionary<string, string> { ["Full screen"] = "--fullscreen" });
        var (screen, model, _, canvas) = Open(context);
        Send(screen, canvas, Key(LauncherKey.Tab), Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Right));
        Assert.False(model.Settings.Display.Fullscreen);
        Assert.Contains("--fullscreen", screen.Message);
        Assert.Throws<InvalidOperationException>(() => screen.Area(Kind.Row, 2, Part.Next));     // no arrows on a fixed row
    }

    [Fact]
    public void TheFolderDialogChoosesTheGameFolder()
    {
        var surface = new ScriptedSurface { Picked = @"D:\Elsewhere\Wizards and Warriors" };
        var context = Machines.Context(Machines.WithGame(), found: [@"D:\Elsewhere\Wizards and Warriors"]);
        var (screen, model, _, canvas) = Open(context, surface);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 0, Part.Browse)));
        Assert.Equal(@"D:\Elsewhere\Wizards and Warriors", model.GameFolder);
        Assert.NotNull(surface.Asked);
        Assert.Contains("deep6.exe", surface.Asked!.Value.Title);
        Assert.Equal(Machines.Game, surface.Asked.Value.Start);
    }

    [Fact]
    public void ACancelledDialogChangesNothing()
    {
        var (screen, model, _, canvas) = Open(surface: new ScriptedSurface { Picked = null });
        Send(screen, canvas, Click(screen.Area(Kind.Row, 0, Part.Browse)));
        Assert.Equal(Machines.Game, model.GameFolder);
    }

    [Fact]
    public void WithoutADialogTheFolderIsTypedPastedOrDropped()
    {
        var surface = new ScriptedSurface { HasDialog = false, ClipboardText = "  \"C:\\Games\"  " };
        var (screen, model, _, canvas) = Open(surface: surface);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 0, Part.Browse)));
        Assert.True(screen.Editing);
        Assert.True(surface.Typing);
        Send(screen, canvas, Key(LauncherKey.Paste), Key(LauncherKey.Enter));
        Assert.False(screen.Editing);
        Assert.False(surface.Typing);
        Assert.Equal(Machines.Game, model.GameFolderChecked);                      // C:\Games holds the game in its subfolder
        Send(screen, canvas, new PathDropped(@"D:\Nothing"));
        Assert.False(model.CanPlay);
        Assert.Contains("holds no Wizards & Warriors", screen.Message);
    }

    [Fact]
    public void TypingAFolderAndEscapeKeepsTheOldOne()
    {
        var (screen, model, _, canvas) = Open();
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down));
        Assert.Equal((Kind.Row, 0), screen.Focus);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 0)));
        Assert.True(screen.Editing);
        Send(screen, canvas, new TextTyped(@"C:\Wrong"), Key(LauncherKey.Escape));
        Assert.False(screen.Editing);
        Assert.Equal(Machines.Game, model.GameFolder);
    }

    [Fact]
    public void ASavesFolderInTheGameFolderIsRefusedWithAMessage()
    {
        var surface = new ScriptedSurface { Picked = Path.Combine(Machines.Game, "saves") };
        var (screen, model, _, canvas) = Open(surface: surface);
        Send(screen, canvas, Click(screen.Area(Kind.Row, 1, Part.Browse)));
        Assert.Null(model.SaveFolder);
        Assert.Contains("never kept in the game folder", screen.Message);
    }

    [Fact]
    public void AFolderFixedOnTheCommandLineIsNotChangedByTheDialogOrTyping()
    {
        var context = Machines.Context(Machines.WithGame(), new Dictionary<string, string> { [SettingNames.GameFolder] = "--game" });
        var (screen, model, surface, canvas) = Open(context, new ScriptedSurface { Picked = @"D:\Other" });
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down), Key(LauncherKey.Enter));
        Assert.Equal(Machines.Game, model.GameFolder);
        Assert.Null(surface.Asked);
        Assert.False(screen.Editing);
    }

    [Fact]
    public void TheReasonsProblemIsTheFirstMessage()
    {
        var context = Machines.Context(Machines.WithGame(), reason: LauncherReason.StartFailed, problem: "The game could not start: no window");
        var (screen, _, _, _) = Open(context);
        Assert.Equal("The game could not start: no window", screen.Message);
    }

    [Theory]
    [InlineData(960, 540)]
    [InlineData(1024, 768)]
    [InlineData(1100, 600)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void EveryPageDrawsInsideTheSurfaceAtEverySize(int width, int height)
    {
        var context = Machines.Context(Machines.WithGame(), found: [Machines.Game, @"D:\Other\Wizards and Warriors"]);
        var surface = new ScriptedSurface(width, height);
        var (screen, _, _, canvas) = Open(context, surface);
        foreach (var page in LauncherModel.Pages)
        {
            Assert.Equal(page, screen.Page);
            Assert.True(canvas.Pixels.Distinct().Count() > 50, $"{page}: little is drawn");   // text, plates and the background
            foreach (var kind in new[] { Kind.Tab, Kind.Row, Kind.Play, Kind.Quit })
            {
                foreach (var i in kind == Kind.Row ? screen.ShownRows : Enumerable.Range(0, kind == Kind.Tab ? LauncherModel.Pages.Count : 1))
                {
                    var area = screen.Area(kind, i);
                    Assert.True(area.X >= 0 && area.Y >= 0 && area.Right <= width && area.Bottom <= height, $"{page} {kind} {i} {area} outside {width}x{height}");
                }
            }
            screen.Handle(Key(LauncherKey.Tab));
            screen.Render(canvas);
        }
    }

    [Fact]
    public void NoRowOfAPageOverlapsAnother()
    {
        // the Mods page with eight mods installed
        var many = Machines.Context(Machines.WithGame(), found: [Machines.Game, @"D:\Other"]) with
        {
            Mods = [.. Enumerable.Range(1, 8).Select(i => new LauncherMod($"mod{i}", $"Mod {i}", "1.0"))],
        };
        var (screen, _, _, canvas) = Open(many);
        foreach (var _ in LauncherModel.Pages)
        {
            var rows = screen.ShownRows.Select(i => screen.Area(Kind.Row, i)).ToList();
            for (var i = 1; i < rows.Count; i++)
            {
                Assert.True(rows[i].Y >= rows[i - 1].Bottom, $"{screen.Page}: row {i} overlaps row {i - 1}");
            }
            Assert.True(rows[^1].Bottom <= screen.Area(Kind.Play).Y, $"{screen.Page}: the last row reaches the buttons");
            Send(screen, canvas, Key(LauncherKey.Tab));
        }
    }

    /// <summary>
    /// A page with many rows (Display: eleven and the Advanced heading) gives each row less than the arrow plates' usual 40: the plates shrink to their
    /// row, so no plate reaches past its row's band into the next (the 0.9.x launcher stacked them over each other).
    /// </summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(960, 540)]
    [InlineData(1920, 1080)]
    public void TheArrowPlatesStayInsideTheirRow(int width, int height)
    {
        var (screen, _, _, canvas) = Open(surface: new ScriptedSurface(width, height));
        foreach (var _ in LauncherModel.Pages)
        {
            foreach (var i in screen.ShownRows)
            {
                var band = screen.Area(Kind.Row, i);
                foreach (var part in new[] { Part.Previous, Part.Next })
                {
                    if (screen.Areas(Kind.Row, i, part) is [var plate])
                    {
                        Assert.True(plate.Y >= band.Y && plate.Bottom <= band.Bottom, $"{screen.Page} row {i} {part} {plate} outside its row {band}");
                    }
                }
            }
            Send(screen, canvas, Key(LauncherKey.Tab));
        }
    }

    /// <summary>The "not found" line leaves once the folder in the field plays: it stood under a found game in the 0.9.x launcher.</summary>
    [Fact]
    public void TheNotFoundLineGoesWhenTheFolderPlays()
    {
        var context = Machines.Context(Machines.WithGame(), reason: LauncherReason.GameNotFound);
        var (screen, model, _, _) = Open(context);
        Assert.True(model.CanPlay);
        Assert.DoesNotContain(screen.NoticeLines, l => l.Contains("was not found"));
    }

    /// <summary>The link "make a problem report" is there only where the host offers a report; a click makes it and the notice says where it went.</summary>
    [Fact]
    public void TheReportLinkMakesAReportAndSaysWhereItWent()
    {
        var (without, _, _, _) = Open();
        Assert.Throws<InvalidOperationException>(() => without.Area(Kind.Report));
        var made = 0;
        var context = Machines.Context() with { ReportProblem = () => $"Report saved: reports/ww-report-{++made}.zip" };
        var (screen, _, _, canvas) = Open(context);
        Send(screen, canvas, Click(screen.Area(Kind.Report)));
        Assert.Equal(1, made);
        Assert.Equal("Report saved: reports/ww-report-1.zip", screen.Message);
    }

    /// <summary>The report link is the last stop of the keyboard's way round (Up and Down), and Enter makes the report.</summary>
    [Fact]
    public void TheKeyboardReachesTheReportLink()
    {
        var context = Machines.Context(Machines.WithGame()) with { ReportProblem = () => "made" };
        var (screen, _, _, canvas) = Open(context);
        Send(screen, canvas, Key(LauncherKey.Down), Key(LauncherKey.Down));    // Play, then Save and quit, then the link
        Assert.Equal((Kind.Report, 0), screen.Focus);
        Send(screen, canvas, Key(LauncherKey.Enter));
        Assert.Equal("made", screen.Message);
    }
}

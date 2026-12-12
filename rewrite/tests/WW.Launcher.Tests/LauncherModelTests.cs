using WW.Launcher;
using WW.Runner.Menus;

namespace WW.Launcher.Tests;

// new: the model's choices (after Darklands Restoration's LauncherTests): the game folder, the saves folder, the rows, the result
public sealed class LauncherModelTests
{
    private static readonly string Elsewhere = @"D:\Games\Wizards and Warriors";

    [Fact]
    public void ThePlayersGameFolderIsShownAndPlayable()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        Assert.Equal(Machines.Game, model.GameFolder);
        Assert.True(model.CanPlay);
        Assert.Null(model.GameFolderSource);
    }

    [Fact]
    public void WithoutAFolderTheFirstFoundOneIsTaken()
    {
        var model = new LauncherModel(Machines.Context(found: [Elsewhere]));
        Assert.Equal(Elsewhere, model.GameFolder);
        Assert.True(model.CanPlay);
        Assert.Equal("a test", model.GameFolderSource);
    }

    [Fact]
    public void WithNoFolderAndNothingFoundThereIsNoGame()
    {
        var model = new LauncherModel(Machines.Context(reason: LauncherReason.GameNotFound) with { CheckGameFolder = _ => null });
        Assert.Null(model.GameFolder);
        Assert.False(model.CanPlay);
    }

    [Fact]
    public void AFolderThatHoldsNoGameCannotPlayAndIsNotKept()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        model.SetGameFolder(@"C:\Empty");
        Assert.False(model.CanPlay);
        Assert.Equal(@"C:\Empty", model.GameFolder);
        Assert.Equal(Machines.Game, model.Result().Paths.GameFolder);     // the settings keep the folder that held the game
    }

    [Fact]
    public void AGameFolderNamedAsItsParentIsResolvedToTheGameFolder()
    {
        var model = new LauncherModel(Machines.Context());
        model.SetGameFolder(@"C:\Games");
        Assert.True(model.CanPlay);
        Assert.Equal(Machines.Game, model.GameFolderChecked);
        Assert.Equal(Machines.Game, model.Result().Paths.GameFolder);
    }

    [Fact]
    public void TheFoundFoldersAreCycledThrough()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame(Machines.Game), found: [Machines.Game, Elsewhere]));
        model.CycleFoundFolder(1);
        Assert.Equal(Elsewhere, model.GameFolder);
        model.CycleFoundFolder(1);
        Assert.Equal(Machines.Game, model.GameFolder);
        model.CycleFoundFolder(-1);
        Assert.Equal(Elsewhere, model.GameFolder);
    }

    [Fact]
    public void TheSavesFolderDefaultsToTheUsersOwnFolderAndNeverToTheGameFolder()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        Assert.Null(model.SaveFolder);
        Assert.Contains("WizardsAndWarriorsEnhanced", model.SaveFolderShown);
        Assert.False(GameFolders.IsInside(model.SaveFolderShown, Machines.Game));
        Assert.Equal("", model.Result().Paths.SaveFolder);
    }

    [Fact]
    public void TheSavesPlaceIsBesideTheProgramUntilTheGameFolderIsChosenAndFallsBackWhereItCannotBeWritten()
    {
        var context = Machines.Context(Machines.WithGame()) with { GameSaves = game => game == Machines.Game ? GameFolders.OriginalSaves(game) : null };
        var model = new LauncherModel(context);
        Assert.False(model.SavesInGameFolder);
        model.ToggleSavesKept();
        Assert.True(model.Result().Paths.SavesInGameFolder);
        Assert.Equal(GameFolders.OriginalSaves(Machines.Game), model.SaveFolderShown);
        Assert.False(model.InGameSavesUnavailable);
        // the same choice where the game folder cannot be written: the default is shown and the row says so
        var unwritable = new LauncherModel(context with { GameSaves = _ => null });
        unwritable.ToggleSavesKept();
        Assert.True(unwritable.InGameSavesUnavailable);
        Assert.Equal(@"X:\AppData\WizardsAndWarriorsEnhanced\saves", unwritable.SaveFolderShown);
        model.ToggleSavesKept();
        Assert.False(model.Result().Paths.SavesInGameFolder);
    }

    [Fact]
    public void TheOriginalsOwnSavesFolderCanBeNamedButNoOtherFolderInTheGameFolder()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        Assert.True(model.SetSaveFolder(Path.Combine(Machines.Game, "save")));
        Assert.False(model.SetSaveFolder(Path.Combine(Machines.Game, "save", "x")));
    }

    [Fact]
    public void ASavesFolderInsideTheGameFolderIsRefused()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        Assert.False(model.SetSaveFolder(Path.Combine(Machines.Game, "saves")));
        Assert.False(model.SetSaveFolder(Machines.Game));
        Assert.Null(model.SaveFolder);
        Assert.True(model.SetSaveFolder(@"D:\MySaves"));
        Assert.Equal(@"D:\MySaves", model.Result().Paths.SaveFolder);
    }

    [Fact]
    public void FoldersTypedAsRelativePathsAreStoredWhole()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        Assert.True(model.SetSaveFolder("saves"));
        Assert.Equal(Path.GetFullPath("saves"), model.SaveFolder);
        Assert.True(Path.IsPathFullyQualified(model.Result().Paths.SaveFolder));
        model.SetGameFolder(Path.Combine("some", "where"));
        Assert.True(Path.IsPathFullyQualified(model.GameFolder!));
    }

    [Fact]
    public void ASavesFolderInTheSettingsFileInsideTheGameFolderIsNotShownAsChosen()
    {
        var settings = new GameSettings { Paths = new PathSettings { GameFolder = Machines.Game, SaveFolder = Path.Combine(Machines.Game, "saves") } };
        var model = new LauncherModel(Machines.Context(settings));
        Assert.Null(model.SaveFolder);
        Assert.Equal("", model.Result().Paths.SaveFolder);
    }

    [Fact]
    public void ChoosingAGameFolderThatHoldsTheSavesFolderGoesBackToTheDefault()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame(Elsewhere), found: [Elsewhere, Machines.Game]));
        Assert.True(model.SetSaveFolder(Path.Combine(Machines.Game, "saves")));
        model.SetGameFolder(Machines.Game);
        Assert.Null(model.SaveFolder);
    }

    [Fact]
    public void EmptyingTheSavesFolderReturnsToTheDefault()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        model.SetSaveFolder(@"D:\MySaves");
        Assert.True(model.SetSaveFolder("  "));
        Assert.Null(model.SaveFolder);
    }

    [Fact]
    public void TheSettingsRowsAreTheSameTheInGameMenuSteps()
    {
        foreach (var page in LauncherModel.Pages.Where(p => p is not LauncherModel.FilesPage and not LauncherModel.ModsPage))
        {
            Assert.Equal(SettingRows.All.Where(r => r.Page == page && r.Place == RowPlace.Shown), LauncherModel.RowsOf(page).Where(r => r.Place == RowPlace.Shown));
            Assert.Equal(SettingRows.Of(SettingRows.Pages.ToList().IndexOf(page)), LauncherModel.RowsOf(page).Where(r => r.Place == RowPlace.Shown));
            Assert.DoesNotContain(LauncherModel.RowsOf(page), r => r.Place == RowPlace.Hidden);
            Assert.NotEmpty(LauncherModel.RowsOf(page));
        }
    }

    [Fact]
    public void AStepChangesTheSettingAsTheMenuWould()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        var vsync = LauncherModel.RowsOf("Display").First(r => r.Label == "Vertical sync");
        Assert.True(model.Step(vsync, 1));
        Assert.False(model.Settings.Display.Vsync);
        var master = LauncherModel.RowsOf("Sound").First(r => r.Label == SoundSettings.Names[SoundSettings.Master]);
        Assert.True(model.Step(master, -1));
        Assert.Equal(95, model.Settings.Sound.Volumes[SoundSettings.Master]);
        Assert.Equal(model.Settings, model.Result() with { Paths = model.Settings.Paths });
    }

    [Fact]
    public void TheRulesOfNewGamesAreTheGamesOwnRowAndWriteTheSameSetting()
    {
        Assert.DoesNotContain("Gameplay", LauncherModel.Pages);                      // the game's options stay in the game (0.9.0)
        var model = new LauncherModel(Machines.Context(Machines.WithGame()));
        var rules = LauncherModel.NewGameRules;
        Assert.Same(Assert.Single(SettingRows.All, r => r.Label == SettingRows.RulesForNewGames), rules);
        Assert.Equal("Fixed", rules.Value(model.Settings));                            // the default
        Assert.True(model.Step(rules, 1));
        Assert.Equal(("classic", "Classic"), (model.Settings.Rules, rules.Value(model.Settings)));
        Assert.Equal("classic", model.Result().Rules);
        Assert.True(model.Step(rules, 1));
        Assert.Equal("fixed", model.Settings.Rules);
    }

    [Fact]
    public void AFixedRowDoesNotChange()
    {
        var model = new LauncherModel(Machines.Context(Machines.WithGame(), new Dictionary<string, string> { ["Vertical sync"] = "--vsync" }));
        var vsync = LauncherModel.RowsOf("Display").First(r => r.Label == "Vertical sync");
        Assert.False(model.Step(vsync, 1));
        Assert.True(model.Settings.Display.Vsync);
        Assert.Equal("--vsync", model.FixedBy("Vertical sync"));
        Assert.Null(model.FixedBy("Brightness"));
    }

    [Fact]
    public void TheResultKeepsEveryValueTheLauncherDoesNotShow()
    {
        var settings = Machines.WithGame() with { Camera = new CameraSettings { StartView = "overhead" }, Mouse = new MouseSettings { LookButton = 2 } };
        var result = new LauncherModel(Machines.Context(settings)).Result();
        Assert.Equal("overhead", result.Camera.StartView);
        Assert.Equal(2, result.Mouse.LookButton);
    }

    /// <summary>The Display page's Language row comes after Interface text; stepping it puts the launcher in that language's words at once.</summary>
    [Fact]
    public void TheLanguageRowSwitchesTheLaunchersWords()
    {
        var german = MenuTexts.English.Over(new Dictionary<string, string> { ["launcher.button.play"] = "Spielen" });
        var model = new LauncherModel(Machines.Context(Machines.WithGame()) with
        {
            Languages = [("de", "Deutsch")],
            TextsIn = id => id == "de" ? german : MenuTexts.English,
        });
        var rows = model.RowsOn("Display").ToList();
        var language = rows.Single(r => r.Id == "language");
        Assert.Equal(rows.FindIndex(r => r.Id == "interfaceText") + 1, rows.IndexOf(language));
        Assert.Equal("Play", model.Texts["launcher.button.play"]);
        Assert.True(model.Step(language, 1));
        Assert.Equal("de", model.Settings.Packs.Language);
        Assert.Equal("Spielen", model.Texts["launcher.button.play"]);
        Assert.DoesNotContain(new LauncherModel(Machines.Context(Machines.WithGame())).RowsOn("Display"), r => r.Id == "language");
    }
}

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using WW.TestSupport;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The Workshop's notices: no game program beside it (the start page says so, offers to choose the program's folder, and New pack never writes where the
/// game won't look), and no game folder known (a notice with Choose the game folder… on the start page and above the editor; choosing reads the pack
/// again with the game's texts).
/// </summary>
// new: tests of the Workshop's notices
public sealed class WorkshopNoticeTests : IDisposable
{
    private const string NoProgram = "The game's program is not beside the Workshop";
    private const string NoGame = "No game folder known";

    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void WithoutTheProgramTheStartPageSaysSoAndNeverPromisesTheGameFindsAPack() => WorkshopWindowTests.Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        var window = new WorkshopWindow(places, settings, []);
        window.Show();

        var words = Words(window.Page!);
        Assert.Contains(NoProgram, words);
        Assert.Contains(words, w => w.Contains(Path.TrimEndingDirectorySeparator(places.WorkshopFolder), StringComparison.Ordinal));
        Assert.DoesNotContain(words, w => w.Contains("where the game finds", StringComparison.Ordinal));
        Assert.DoesNotContain(words, w => w.Contains(places.LanguagesFolder, StringComparison.Ordinal));
        Assert.Contains("Choose the game's program folder…", Buttons(window.Page!));
        window.Close();
    });

    [Fact]
    public void AChosenProgramFolderIsRememberedAndThePacksGoThere() => WorkshopWindowTests.Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        var window = new WorkshopWindow(places, settings, []);
        window.Show();
        Assert.False(window.UseProgram(_packs.Folder("nothing-here")));

        var game = _packs.Folder("game-program");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, GamePlay.ProgramFile), "");
        Assert.True(window.UseProgram(game));

        Assert.True(window.Places.HasProgram);
        Assert.Equal(Path.GetFullPath(game), settings.ProgramFolder);
        Assert.Equal(Path.GetFullPath(game), WorkshopSettings.Load(settings.File).ProgramFolder);
        var words = Words(window.Page!);
        Assert.DoesNotContain(NoProgram, words);
        Assert.Contains(words, w => w.Contains($"New pack makes one in {window.Places.LanguagesFolder}, where the game finds it", StringComparison.Ordinal));
        // a Workshop started again outside the game's folder takes the remembered one
        if (!GamePlay.HoldsProgram(GamePlay.ProgramFolder(AppContext.BaseDirectory)))
        {
            Assert.Equal(Path.GetFullPath(game), WorkshopPlaces.Here(settings).ProgramFolder);
        }
        window.Close();
    });

    [Fact]
    public async Task WithoutTheProgramNewPackAsksFirstAndWritesNothingWhenCancelled()
    {
        var (places, settings) = _packs.Workshop();
        await WorkshopWindowTests.Session.Dispatch(async () =>
        {
            var window = new WorkshopWindow(places, settings, []);
            window.Show();
            var asking = window.NewPack();
            Dispatcher.UIThread.RunJobs();
            var dialog = Assert.Single(window.OwnedWindows.OfType<ChoiceDialog>());
            Assert.Contains("Choose the game's program folder…", Buttons(dialog));
            Assert.Contains("A folder of my own…", Buttons(dialog));
            dialog.Close(false);
            await asking;
            Assert.Empty(window.OwnedWindows.OfType<NewPackDialog>());
            Assert.Null(window.Editor);
            window.Close();
        }, CancellationToken.None);
        Assert.False(Directory.Exists(places.LanguagesFolder));
    }

    [Fact]
    public void WithoutAGameFolderTheStartPageAndTheEditorSaySoAndOfferToChooseIt() => WorkshopWindowTests.Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        var start = new WorkshopWindow(places, settings, []);
        start.Show();
        Assert.Contains(NoGame, Words(start.Page!));
        Assert.Contains("Choose the game folder…", Buttons(start.Page!));
        start.Close();

        var window = new WorkshopWindow(places, settings, [_packs.Make("fr")]);
        window.Show();
        Assert.NotNull(window.Editor);
        Assert.Contains(NoGame, Words(window.Page!));
        Assert.Contains("Choose the game folder…", Buttons(window.Page!));
        window.Close();
    });

    [Fact]
    public async Task AChosenGameFolderReadsThePackAgainWithTheGamesTexts()
    {
        if (TestSettings.GameFolder() is not { } game || WW.Host.Common.GameFolderSearch.GameFolderIn(game) is null)
        {
            TestSettings.NotRun("NOT RUN: choosing the game folder needs WW_GAME_DIR (the game's texts)");
            return;
        }
        var (places, settings) = _packs.Workshop();
        await WorkshopWindowTests.Session.Dispatch(async () =>
        {
            var window = new WorkshopWindow(places, settings, [_packs.Make("fr")]);
            window.Show();
            Assert.False(window.Editor!.Project.HasGameTexts);

            await window.UseGame(game);

            Assert.True(window.Editor!.Project.HasGameTexts);
            Assert.DoesNotContain(NoGame, Words(window.Page!));
            Assert.NotNull(settings.GameFolder);
            window.Close();
        }, CancellationToken.None);
    }

    // the words of a page's text blocks
    private static List<string> Words(Control page) => [.. page.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];

    // the words of a page's buttons
    private static List<string> Buttons(Control page) => [.. page.GetLogicalDescendants().OfType<Button>().Select(b => b.Content as string ?? "")];
}

using System.Diagnostics;
using Avalonia;
using Avalonia.Headless;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The window without a screen (Avalonia's headless platform): the start page, a pack opened in the editor, a text chosen and its preview drawn, the check
/// and Play in game's start (a stand-in for the game's program).
/// </summary>
// new: tests of WW.Workshop's window, after Darklands Restoration's WorkshopWindowTests
public sealed class WorkshopWindowTests : IDisposable
{
    private static readonly Lazy<HeadlessUnitTestSession> LazySession = new(() => HeadlessUnitTestSession.StartNew(typeof(HeadlessApp)));

    private readonly Packs _packs = new();

    /// <summary>The headless application's session, one for the tests.</summary>
    internal static HeadlessUnitTestSession Session => LazySession.Value;

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void TheStartPageOpensAndAPackOpensInTheEditor() => Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        var start = new WorkshopWindow(places, settings, []);
        start.Show();
        Assert.Null(start.Editor);
        var pack = _packs.Make("de", ("ww.ftl", "ww-menus-main-quit = Beenden\n"));

        var window = new WorkshopWindow(places, settings, [pack]);
        window.Show();

        var editor = Assert.IsType<TextEditorView>(window.Editor);
        Assert.Equal("Beenden", editor.Project.FindKey("ww:menus.main.quit")!.Translation);
        editor.Select(editor.Project.FindKey("ww:menus.main.quit")!);
        Assert.Equal("ww:menus.main.quit", editor.Current!.Key);
        Assert.Equal([Path.GetFullPath(pack)], settings.RecentPacks);
        window.Close();
        start.Close();
    });

    [Fact]
    public void TheEditorOpensOnTheFirstTextToDo() => Run(() =>
    {
        // a new pack over the made-up game: the string table's first text, shown in the right-hand panel
        var fresh = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { });
        Assert.Equal("The string table", fresh.Group?.Title);
        Assert.Equal("str:10", fresh.Current?.Key);

        // the string table done (str:12 has only arguments: nothing to translate): the first text to do of the next group
        var pack = _packs.Make("fr", ("strings.ftl", "str-10 = Bonjour { $arg0 }, { $arg1 } pièces.\nstr-11 = Guilde des guerriers\n"));
        var started = new TextEditorView(Packs.Open(pack), _ => { });
        Assert.Equal("The narration", started.Group?.Title);
        Assert.Equal("msg:3", started.Current?.Key);
    });

    [Fact]
    public void ASampleIsNeverOpenedInPlace() => Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        var sample = Path.Combine(places.SamplesFolder, "sample-de");
        var window = new WorkshopWindow(places, settings, [sample]);
        Assert.Null(window.Editor);
        Assert.Contains("Start from this sample", window.StatusText, StringComparison.Ordinal);
    });

    [Fact]
    public async Task PlayInGameStartsTheProgramWithThePack()
    {
        var (places, settings) = _packs.Workshop();
        File.WriteAllText(places.GameProgram, "");
        var pack = _packs.Make("de");
        var started = new List<ProcessStartInfo>();
        await Session.Dispatch(async () =>
        {
            var window = new WorkshopWindow(places, settings, [pack], start => { started.Add(start); return true; });
            await window.Play(pack);
        }, CancellationToken.None);
        var start = Assert.Single(started);
        Assert.Equal(places.GameProgram, start.FileName);
        Assert.Equal(["--language-pack", Path.GetFullPath(pack), "--saves", Path.GetFullPath(GamePlay.SavesOf(pack)), "--no-launcher"], start.ArgumentList.Take(5));
        Assert.True(Directory.Exists(GamePlay.SavesOf(pack)));
    }

    // runs on the headless application's thread
    internal static void Run(Action test) => Session.Dispatch(test, CancellationToken.None).GetAwaiter().GetResult();

    // new: the headless application (Avalonia's headless platform, drawn by Skia)
    public static class HeadlessApp
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<WorkshopApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

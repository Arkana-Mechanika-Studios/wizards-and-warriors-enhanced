using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;

namespace WW.Workshop.Tests;

/// <summary>
/// Pictures of the Workshop's pages drawn without a screen, for a report: written only when <c>WW_WORKSHOP_SHOTS</c> names a folder (else the test does
/// nothing). The start page with no game program and no game folder, the editor without a game folder, and the editor over the made-up game (and a search in it).
/// </summary>
// new: a report's before and after pictures of the Workshop
public sealed class WorkshopShots : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ThePagesAreDrawnWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        WorkshopWindowTests.Run(() =>
        {
            // a Workshop unpacked on its own: no game program above it, no game folder
            var (places, settings) = _packs.Workshop();
            var start = new WorkshopWindow(places, settings, ["--game", _packs.Folder("no-game")]);
            Shoot(start, Path.Combine(folder, "start-no-program.png"));

            var pack = _packs.Make("fr", ("ww.ftl", "ww-menus-main-quit = Quitter\n"));
            var window = new WorkshopWindow(places, settings, ["--game", _packs.Folder("no-game"), pack]);
            Shoot(window, Path.Combine(folder, "editor-no-game.png"));

            // the editor over the made-up game: every section in the left column
            var full = new Window { Width = 1280, Height = 820, Content = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { }).View };
            Shoot(full, Path.Combine(folder, "editor-sections.png"));

            // a search: each heading counts what it finds
            var searched = new TextEditorView(Packs.Open(_packs.Make("fr")), _ => { });
            searched.View.GetLogicalDescendants().OfType<TextBox>().First().Text = "tower";
            Shoot(new Window { Width = 1280, Height = 820, Content = searched.View }, Path.Combine(folder, "editor-search.png"));
        });
    }

    [Fact]
    public void TheStartPageWithCopiesOfTheSamePacksIsDrawnWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        WorkshopWindowTests.Run(() =>
        {
            // the game's own packs (ru, fr) and two other copies' ru and fr remembered from before: made-up packs of our own
            var (places, settings) = _packs.Workshop();
            File.WriteAllText(places.GameProgram, "");
            foreach (var (root, tags) in new[] { (places.ProgramFolder, new[] { "ru", "fr" }), (_packs.Folder("test-copy-1"), ["ru", "fr"]), (_packs.Folder("test-copy-2"), ["fr"]) })
            {
                foreach (var tag in tags)
                {
                    var pack = Path.Combine(root, "packs", "languages", tag);
                    Directory.CreateDirectory(Path.Combine(pack, "text", tag));
                    File.WriteAllText(Path.Combine(pack, "pack.json"), $"{{ \"language\": \"{tag}\", \"name\": \"Test {tag}\" }}\n");
                    File.WriteAllText(Path.Combine(pack, "text", tag, "ww.ftl"), "ww-menus-main-quit = x\n");
                    if (root != places.ProgramFolder)
                    {
                        settings.Opened(Path.GetFullPath(pack));
                    }
                }
            }
            Shoot(new WorkshopWindow(places, settings, []), Path.Combine(folder, "start-packs.png"));
        });
    }

    // the window drawn into a PNG, then closed
    private static void Shoot(Window window, string file)
    {
        window.Show();
        window.CaptureRenderedFrame()?.Save(file);
        window.Close();
    }
}

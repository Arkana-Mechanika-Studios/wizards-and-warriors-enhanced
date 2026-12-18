using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace WW.Workshop.Tests;

/// <summary>
/// Where the Workshop keeps its settings (beside itself, the game's rule; the application data folder only when its folder cannot be written) and how the
/// start page tells copies of a pack apart, notes the ones remembered from elsewhere and lets them be removed from the list.
/// </summary>
// new: tests of the Workshop's settings place and its packs rows (2026-12-12: two "Русский" rows that looked the same)
public sealed class WorkshopSettingsTests : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void TheSettingsAreBesideTheWorkshopWhenItsFolderCanBeWrittenAndTheApplicationDataIsNeverLooked()
    {
        var asked = new List<string>();
        var (file, notice) = WorkshopSettings.PlaceOf("work", "appdata", folder => { asked.Add(folder); return true; });
        Assert.Equal(Path.Combine("work", "settings.json"), file);
        Assert.Null(notice);
        Assert.Equal(["work"], asked);
    }

    [Fact]
    public void TheSettingsAreInTheApplicationDataWhenTheWorkshopsFolderCannotBeWrittenAndTheNoticeSaysSo()
    {
        var (file, notice) = WorkshopSettings.PlaceOf("work", "appdata", _ => false);
        Assert.Equal(Path.Combine("appdata", "settings.json"), file);
        Assert.Contains("appdata", notice, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRealPlaceIsTheWorkshopsOwnFolderHere()
    {
        // the test program's folder is a build folder: writable, so beside it (the real application data is not looked at)
        var (file, notice) = WorkshopSettings.Here();
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "settings.json"), file);
        Assert.Null(notice);
        Assert.True(WorkshopSettings.FolderWritable(_packs.Folder("probe")));

        var existingFile = _packs.Folder("occupied");
        File.WriteAllText(existingFile, "");
        Assert.False(WorkshopSettings.FolderWritable(existingFile));
    }

    [Fact]
    public void ANoticeIsShownOnTheStartPage() => WorkshopWindowTests.Run(() =>
    {
        var (places, _) = _packs.Workshop();
        var settings = WorkshopSettings.Load(Path.Combine(_packs.Folder("settings"), "settings.json"), "The Workshop's folder cannot be written: elsewhere.");
        var window = new WorkshopWindow(places, settings, []);
        window.Show();
        Assert.Contains(Words(window.Page!), w => w.Contains("cannot be written: elsewhere", StringComparison.Ordinal));
        window.Close();
    });

    [Fact]
    public void CopiesOfTheSamePackFolderNameAreToldApartByTheirOwnFolders()
    {
        var program = Path.Combine(_packs.Folder("game"), "program");
        var own = Path.Combine(program, "packs", "languages", "ru");
        var a = Path.Combine(_packs.Folder("copy-a"), "packs", "languages", "ru");
        var b = Path.Combine(_packs.Folder("copy-b"), "packs", "languages", "ru");
        var labels = PackLabels.Of(program, [own], [a, b]);

        Assert.Equal(Path.Combine("packs", "languages", "ru"), labels[own]);
        Assert.Equal(3, new[] { labels[own], labels[a], labels[b] }.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("copy-a", labels[a], StringComparison.Ordinal);
        Assert.Contains("copy-b", labels[b], StringComparison.Ordinal);
    }

    [Fact]
    public void ARememberedPackOutsideTheGamesPacksHasANoteAndCanBeRemovedFromTheListWithoutDeletingIt() => WorkshopWindowTests.Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        File.WriteAllText(places.GameProgram, "");
        Directory.CreateDirectory(places.LanguagesFolder);
        var own = Path.Combine(places.LanguagesFolder, "fr");
        Directory.CreateDirectory(Path.Combine(own, "text", "fr"));
        File.WriteAllText(Path.Combine(own, "pack.json"), "{ \"language\": \"fr\", \"name\": \"Own fr\" }\n");
        var elsewhere = _packs.Make("fr", ("ww.ftl", "ww-menus-main-quit = Quitter\n"));
        settings.Opened(Path.GetFullPath(elsewhere));
        settings.Opened(Path.GetFullPath(own));
        var window = new WorkshopWindow(places, settings, []);
        window.Show();

        Assert.Equal(2, window.Start!.Packs.Count);
        Assert.Single(Words(window.Page!), w => w == "opened from elsewhere");
        var menus = window.Page!.GetLogicalDescendants().OfType<Border>().Where(b => b.ContextMenu is not null).ToList();
        Assert.Single(menus);

        ((MenuItem)menus[0].ContextMenu!.Items[0]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.Equal([Path.GetFullPath(own)], settings.RecentPacks);
        Assert.Equal([Path.GetFullPath(own)], WorkshopSettings.Load(settings.File).RecentPacks);
        Assert.Equal([Path.GetFullPath(own)], window.Start!.Packs.Select(p => Path.GetFullPath(p.Folder)));
        Assert.True(Directory.Exists(elsewhere));
        Assert.True(File.Exists(Path.Combine(elsewhere, "pack.json")));
        Assert.DoesNotContain(window.Page!.GetLogicalDescendants().OfType<Border>(), b => b.ContextMenu is not null);
        window.Close();
    });

    private static List<string> Words(Control page) => [.. page.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
}

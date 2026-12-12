using WW.Host.Common.Languages;
using WW.Host.Common.Packs;

namespace WW.Host.Common.Tests;

/// <summary>
/// The language setting names an installed pack by its id; a folder of that name in the current folder (a translation's source folder "Ru" beside the
/// program, GitHub issue #1) does not hide it. A path is read as a pack only when no installed pack has that id. The current folder is changed, so these
/// run one at a time.
/// </summary>
[Collection("console")]
public sealed class LanguageChoiceTests : IDisposable
{
    private const string Russian = """{ "language": "ru", "name": "Русский" }""";
    private readonly string _root = Directory.CreateTempSubdirectory("ww-language-").FullName;
    private readonly string _was = Environment.CurrentDirectory;

    public void Dispose()
    {
        Environment.CurrentDirectory = _was;
        Directory.Delete(_root, recursive: true);
    }

    private string Write(string folder, string file, string text)
    {
        var path = Path.Combine(_root, folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return Path.Combine(_root, folder);
    }

    [Fact]
    public void AnInstalledPacksIdWinsOverAFolderOfThatNameInTheCurrentFolder()
    {
        Write(Path.Combine(PackCatalog.FolderName, "languages", "ru"), "pack.json", Russian);
        Write(Path.Combine(PackCatalog.FolderName, "languages", "ru"), "text/ru/a.ftl", "");
        Write("Ru", "TEXT/notes.txt", "a translation's source files, not a pack");
        Environment.CurrentDirectory = _root;
        var catalog = PackCatalog.Find([Path.Combine(_root, PackCatalog.FolderName)], ProductVersion.Text);
        var said = new List<string>();

        var pack = LanguageChoice.Choose("ru", catalog, said.Add);

        Assert.NotNull(pack);
        Assert.Equal(Path.Combine(_root, PackCatalog.FolderName, "languages", "ru"), pack.Path);
        Assert.Empty(said);
    }

    [Fact]
    public void APathIsReadWhenNoInstalledPackHasThatId()
    {
        var elsewhere = Write("work", "pack.json", Russian);
        Write("work", "text/ru/a.ftl", "");
        Write("Source", "notes.txt", "not a pack");
        var catalog = PackCatalog.Find([Path.Combine(_root, "none")], ProductVersion.Text);
        var said = new List<string>();

        Assert.Equal(elsewhere, LanguageChoice.Choose(elsewhere, catalog, said.Add)?.Path);
        Assert.Null(LanguageChoice.Choose(Path.Combine(_root, "Source"), catalog, said.Add));
        Assert.Null(LanguageChoice.Choose("nowhere", catalog, said.Add));
        Assert.Equal(2, said.Count);
        Assert.Contains("not a pack", said[0]);
        Assert.Contains("\"nowhere\"", said[1]);
    }
}

/// <summary>A converted pack is named after its language in the launcher's list, not after its source folder.</summary>
public sealed class ConvertedPackNameTests
{
    [Fact]
    public void AConvertedPackIsNamedAfterItsLanguage()
    {
        Assert.Equal("Русский (converted)", KeyboardTranslation.PackName("ru"));
        Assert.EndsWith(" (converted)", KeyboardTranslation.PackName("xx-unknown"));
    }
}

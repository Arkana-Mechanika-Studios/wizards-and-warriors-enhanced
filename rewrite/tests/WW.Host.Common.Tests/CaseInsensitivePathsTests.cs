namespace WW.Host.Common.Tests;

/// <summary>
/// The game's files are found whatever their case, as on Windows, also on a file system that tells case apart (Linux): simulated here, on any system, by a
/// lookup whose "is it there" answers only for the exact name of a listing (a fake tree, and a real folder read through a case-sensitive check).
/// </summary>
// new: tests of CaseInsensitivePaths, DirectoryGameFiles and DirectorySaveFolder over a case-sensitive file system; replaces nothing in the original
public sealed class CaseInsensitivePathsTests
{
    // a case-sensitive tree in memory: folders and files by their exact names
    private static CaseInsensitivePaths Tree(string[] folders, string[] files, Action<string>? listed = null) => new(
        files.Contains,
        folders.Contains,
        folder =>
        {
            listed?.Invoke(folder);
            return folders.Concat(files).Where(e => Path.GetDirectoryName(e) == folder);
        },
        _ => DateTime.UnixEpoch,
        systemIgnoresCase: false);

    private static readonly string Root = Path.Combine(Path.GetTempPath(), "ww-game");

    private static string In(params string[] parts) => Path.Combine([Root, .. parts]);

    [Fact]
    public void ANameInAnotherCaseFindsTheFileAndItsFoldersAsTheyAreOnTheDisk()
    {
        var paths = Tree([Root, In("DATA"), In("DATA", "Movies")], [In("DATA", "D6ITEM.DAT"), In("DATA", "Movies", "Intro.BIK"), In("deep6.exe")]);
        Assert.Equal(In("DATA", "D6ITEM.DAT"), paths.FindFile(In("data", "d6item.dat")));
        Assert.Equal(In("DATA", "Movies", "Intro.BIK"), paths.FindFile(In("Data", "MOVIES", "intro.bik")));
        Assert.Equal(In("deep6.exe"), paths.FindFile(In("DEEP6.EXE")));
        Assert.Equal(In("DATA", "Movies"), paths.FindFolder(In("data", "movies")));
        Assert.Null(paths.FindFile(In("data", "d6mons.dat")));
        Assert.Null(paths.FindFile(In("data", "movies")));                         // a folder is not a file
        Assert.Null(paths.FindFolder(In("deep6.exe")));                            // nor a file a folder
    }

    [Fact]
    public void TheExactNameWinsAndTheListingIsLeftAloneWhenItIsThere()
    {
        var listings = new List<string>();
        var paths = Tree([Root], [In("save.dat"), In("SAVE.DAT")], listings.Add);
        Assert.Equal(In("SAVE.DAT"), paths.FindFile(In("SAVE.DAT")));
        Assert.Equal(In("save.dat"), paths.FindFile(In("save.dat")));
        Assert.Empty(listings);
        Assert.Equal(In("SAVE.DAT"), paths.FindFile(In("Save.dat")));             // neither exact: the first in ordinal order
    }

    [Fact]
    public void WhereTheFileSystemIgnoresCaseNothingIsListed()
    {
        var paths = new CaseInsensitivePaths(_ => false, _ => false, _ => throw new InvalidOperationException("listed"), _ => DateTime.UnixEpoch, systemIgnoresCase: true);
        Assert.Null(paths.FindFile(In("data", "d6item.dat")));
        Assert.Equal(In("save", "game00.sav"), paths.ForWriting(In("save", "game00.sav")));
    }

    [Fact]
    public void AWriteReplacesTheFileInItsCaseOrGoesIntoTheFolderInItsCase()
    {
        var paths = Tree([Root, In("SAVE")], [In("SAVE", "GAME03.SAV")]);
        Assert.Equal(In("SAVE", "GAME03.SAV"), paths.ForWriting(In("save", "game03.sav")));
        Assert.Equal(In("SAVE", "game04.sav"), paths.ForWriting(In("save", "game04.sav")));
        Assert.Equal(In("new", "game00.sav"), paths.ForWriting(In("new", "game00.sav")));
    }

    [Fact]
    public void AFolderIsListedOnceUntilItIsWrittenAgain()
    {
        var files = new List<string> { In("D6ITEM.DAT") };
        var listings = 0;
        var written = DateTime.UnixEpoch;
        var paths = new CaseInsensitivePaths(files.Contains, f => f == Root, _ => { listings++; return [.. files]; }, _ => written, systemIgnoresCase: false);
        Assert.Equal(In("D6ITEM.DAT"), paths.FindFile(In("d6item.dat")));
        Assert.Equal(In("D6ITEM.DAT"), paths.FindFile(In("d6item.dat")));
        Assert.Null(paths.FindFile(In("d6mons.dat")));                             // a file that is not there costs no listing either
        Assert.Equal(1, listings);
        files[0] = In("D6Item.dat");                                                // renamed: the folder's write time changes
        written = written.AddSeconds(1);
        Assert.Equal(In("D6Item.dat"), paths.FindFile(In("d6item.dat")));
        Assert.Equal(2, listings);
    }

    // a real folder read as Linux would: a name is there only in the case of its folder's listing
    private static CaseInsensitivePaths CaseSensitive(string root) => new(
        p => File.Exists(p) && ExactCase(root, p),
        p => Directory.Exists(p) && ExactCase(root, p),
        Directory.EnumerateFileSystemEntries,
        Directory.GetLastWriteTimeUtc,
        systemIgnoresCase: false);

    private static bool ExactCase(string root, string path)
    {
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path));
        if (relative == ".")
        {
            return true;
        }
        if (relative.StartsWith("..", StringComparison.Ordinal))
        {
            return Path.GetFullPath(path) == Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) || Directory.Exists(path) || File.Exists(path);
        }
        var folder = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            if (!Directory.EnumerateFileSystemEntries(folder).Select(e => Path.GetFileName(e)).Contains(part, StringComparer.Ordinal))
            {
                return false;
            }
            folder = Path.Combine(folder, part);
        }
        return true;
    }

    private static string RealFolder()
    {
        var folder = Directory.CreateTempSubdirectory("ww-case-").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        File.WriteAllBytes(Path.Combine(folder, "Data", "D6Item.DAT"), [1, 2, 3]);
        Directory.CreateDirectory(Path.Combine(folder, "SAVE"));
        File.WriteAllBytes(Path.Combine(folder, "SAVE", "GAME03.SAV"), [7]);
        return folder;
    }

    [Fact]
    public void TheGameFilesAreReadAndOpenedWhateverTheCaseTheGameAsksFor()
    {
        var folder = RealFolder();
        try
        {
            var files = new DirectoryGameFiles(folder, CaseSensitive(folder));
            Assert.True(files.Exists("data/d6item.dat"));
            Assert.Equal([1, 2, 3], files.Read("DATA/D6ITEM.DAT"));
            using (var stream = files.Open("data/D6ITEM.dat"))
            {
                Assert.Equal(3, stream.Length);
            }
            Assert.False(files.Exists("data/d6mons.dat"));
            Assert.Throws<FileNotFoundException>(() => files.Read("data/d6mons.dat"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheOriginalsSavesAreReadAndWrittenInTheirOwnCase()
    {
        var folder = RealFolder();
        try
        {
            var saves = new DirectorySaveFolder(Path.Combine(folder, "save"), Path.Combine(folder, "work"), CaseSensitive(folder));
            Assert.Equal([7], saves.Read(3));
            Assert.Equal(3, WW.Runner.Flow.PlayerFolders.Newest(saves));
            saves.Write(3, [8, 9]);
            Assert.Equal([8, 9], File.ReadAllBytes(Path.Combine(folder, "SAVE", "GAME03.SAV")));
            Assert.Equal(new[] { "GAME03.SAV" }, Directory.GetFiles(Path.Combine(folder, "SAVE")).Select(f => Path.GetFileName(f)).ToArray());
            saves.Write(4, [4]);
            Assert.Contains("game04.sav", Directory.GetFiles(Path.Combine(folder, "SAVE")).Select(f => Path.GetFileName(f)));
            Assert.Equal(new[] { "Data", "SAVE" }, Directory.GetDirectories(folder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

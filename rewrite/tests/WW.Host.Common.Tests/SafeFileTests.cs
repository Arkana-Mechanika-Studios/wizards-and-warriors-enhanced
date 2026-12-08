using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// The product's files written safely (original-register.md 8.22): the settings, the saves and the roster's and shops' files go through a temporary file and a
/// move, so a crash or a kill mid-write leaves the older file whole; the settings keep their last good file as a backup, read when the file is torn; the
/// saves' bytes are the game's, unchanged.
/// </summary>
// new: tests of SafeFile, SettingsFile.Read and Write, DirectorySaveFolder; replaces nothing in the original
public sealed class SafeFileTests
{
    // the test's own folder in the project's scratch (WW_ROOT), else the temp folder
    private static string Folder(string name)
    {
        if (Environment.GetEnvironmentVariable("WW_ROOT") is { Length: > 0 } root && Directory.Exists(Path.Combine(root, "scratch", "rewrite")))
        {
            var folder = Path.Combine(root, "scratch", "rewrite", "safefile", "tests", name);
            Directory.CreateDirectory(folder);
            foreach (var file in Directory.GetFiles(folder))
            {
                File.Delete(file);                                                  // the last run's files (the folder holds files only)
            }
            return folder;
        }
        return Directory.CreateTempSubdirectory("ww-safefile-").FullName;
    }

    private static GameSettings Sized(int width) => new() { Display = new DisplaySettings { Width = width, Height = 600 } };

    /// <summary>A write leaves the file and its backup (the file before it), no temporary file; the text is the settings' JSON as before.</summary>
    [Fact]
    public void AWriteKeepsTheFileBeforeItAsTheBackup()
    {
        var path = Path.Combine(Folder("backup"), "settings.json");
        SettingsFile.Write(path, Sized(800));
        Assert.False(File.Exists(path + ".bak"));                                   // nothing to keep yet
        SettingsFile.Write(path, Sized(1024));
        Assert.Equal(1024, SettingsFile.Read(path).Display.Width);
        Assert.Equal(SettingsFile.ToJson(Sized(800)), File.ReadAllText(path + ".bak"));
        Assert.Equal(SettingsFile.ToJson(Sized(1024)), File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    /// <summary>A torn settings file (a write cut off by a crash or a kill) is not read: its backup is; without a backup, the defaults.</summary>
    [Fact]
    public void ATornFileFallsBackToTheBackupThenTheDefaults()
    {
        var path = Path.Combine(Folder("torn"), "settings.json");
        SettingsFile.Write(path, Sized(800));
        SettingsFile.Write(path, Sized(1024));
        var whole = File.ReadAllText(path);
        File.WriteAllText(path, whole[..(whole.Length / 2)]);                        // torn halfway
        Assert.Equal(800, SettingsFile.Read(path).Display.Width);                   // the backup
        File.WriteAllBytes(path, []);                                               // torn before its first byte
        Assert.Equal(800, SettingsFile.Read(path).Display.Width);
        File.Delete(path + ".bak");
        Assert.Equal(SettingsFile.ToJson(new GameSettings()), SettingsFile.ToJson(SettingsFile.Read(path)));
        File.WriteAllText(path + ".bak", "{ \"display\": ");                       // a torn backup too: the defaults
        Assert.Equal(SettingsFile.ToJson(new GameSettings()), SettingsFile.ToJson(SettingsFile.Read(path)));
    }

    /// <summary>A write over a torn file does not make it the backup: the last good file stays the backup.</summary>
    [Fact]
    public void AWriteOverATornFileKeepsTheGoodBackup()
    {
        var path = Path.Combine(Folder("over"), "settings.json");
        SettingsFile.Write(path, Sized(800));
        SettingsFile.Write(path, Sized(1024));
        File.WriteAllText(path, "{ \"disp");
        SettingsFile.Write(path, Sized(1280));
        Assert.Equal(1280, SettingsFile.Read(path).Display.Width);
        Assert.Equal(SettingsFile.ToJson(Sized(800)), File.ReadAllText(path + ".bak"));
    }

    /// <summary>A write killed before its move leaves only a temporary file beside the older file, which is read whole; the next write takes its place.</summary>
    [Fact]
    public void AWriteCutOffBeforeItsMoveLeavesTheOlderFile()
    {
        var path = Path.Combine(Folder("cut"), "settings.json");
        SettingsFile.Write(path, Sized(800));
        File.WriteAllText(path + ".tmp", "{ \"display\": { \"wid");                // what a killed write leaves
        Assert.Equal(800, SettingsFile.Read(path).Display.Width);
        SettingsFile.Write(path, Sized(1024));
        Assert.Equal(1024, SettingsFile.Read(path).Display.Width);
        Assert.False(File.Exists(path + ".tmp"));
    }

    /// <summary>The saves and the roster's file are written through a temporary file with the game's bytes unchanged; an older slot is replaced whole.</summary>
    [Fact]
    public void TheSavesKeepTheGamesBytes()
    {
        var folder = Folder("saves");
        var saves = new DirectorySaveFolder(folder);
        byte[] first = [.. Enumerable.Range(0, 70_000).Select(i => (byte)(i * 7))];
        byte[] second = [.. Enumerable.Range(0, 50_000).Select(i => (byte)(i * 13))];
        File.WriteAllBytes(Path.Combine(folder, "game03.sav.tmp"), [1, 2, 3]);       // a write killed earlier
        saves.Write(3, first);
        Assert.Equal(first, saves.Read(3));
        saves.Write(3, second);
        Assert.Equal(second, File.ReadAllBytes(Path.Combine(folder, "game03.sav")));
        Assert.False(File.Exists(Path.Combine(folder, "game03.sav.tmp")));
        Assert.False(File.Exists(Path.Combine(folder, "game03.sav.bak")));          // the saves keep no backup: the save screen's slot is the player's choice
        saves.WriteFile("ROSTER.DAT", first);
        Assert.Equal(first, saves.ReadFile("ROSTER.DAT"));
    }
}

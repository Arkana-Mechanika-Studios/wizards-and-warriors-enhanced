using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Runner.Flow;
using WW.Runner.Screens;
using WW.Runner.Walk;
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

    private static byte[] Roster(int value)
    {
        var roster = new RosterFile(null);
        roster.Write(0, roster.Read(0), value);
        return roster.Bytes();
    }

    [Fact]
    public void ACommandLineGuestStopsBeforeConnectingWithATornRoster()
    {
        var folder = Folder("torn");
        var file = Path.Combine(folder, ProgramFlow.RosterName);
        var torn = Roster(1)[..^1];
        File.WriteAllBytes(file, torn);
        Assert.Null(NetPlay.Greeting(key => key == "--roster" ? file : null, new WW.TestSupport.FolderGameFiles(folder)));
        Assert.Equal(torn, File.ReadAllBytes(file));
    }

    [Fact]
    public void ACommandLineGuestOnlyConfirmsWritesToAnExplicitFile()
    {
        Assert.Null(NetPlay.OpenRoster(null));
        var path = Path.Combine(Folder("guest"), "ROSTER.DAT");
        var roster = NetPlay.OpenRoster(path)!;
        Assert.Null(roster.Read());
        var checkpoint = Roster(1);
        roster.Write(checkpoint);
        Assert.Throws<InvalidDataException>(() => roster.Write(checkpoint[..^1]));
        Assert.Equal(checkpoint, NetPlay.OpenRoster(path)!.Read());
        Assert.False(File.Exists(path + SafeFile.TempSuffix));
    }

    private static byte[] Pouch(short condition)
    {
        var extras = new GameExtras();
        var potion = new InventoryItem { Id = 8, Charges = 1, Condition = condition };
        extras.Pouches.Open(new InventoryItem { Id = 95 }).Add(new PouchItem(0, potion));
        return ExtrasRecord.Write(extras);
    }

    [Fact]
    public void DamagedPouchesCannotReplaceAValidCheckpointOrBeReadAsEmpty()
    {
        var roster = Roster(1);
        var valid = Pouch(42);
        var badCheck = valid.ToArray();
        badCheck[^1] ^= 1;
        var unsupported = valid.ToArray();
        unsupported[ExtrasRecord.Marker.Length]++;
        foreach (var damaged in new[] { badCheck, valid[..^1], unsupported })
        {
            var folder = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
            var files = Files(folder);
            files.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = valid });
            files.Write(roster);
            files.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = damaged });
            Assert.Throws<InvalidDataException>(() => files.Write(roster));
            Assert.Equal(roster, files.Read());
            Assert.Equal(valid, files.Pouches);

            var name = ProgramFlow.RosterName + ".1.wwp";
            byte[] companion = [.. System.Security.Cryptography.SHA256.HashData(roster), .. damaged];
            folder.WriteFile(name, companion);
            Assert.Throws<InvalidDataException>(() => Files(folder).Read());
            Assert.Equal(roster, folder.ReadFile(ProgramFlow.RosterName));
            Assert.Equal(companion, folder.ReadFile(name));
        }
    }

    [Fact]
    public void FailureWritingTheNextRosterLeavesThePreviousCompanionReadable()
    {
        var folder = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
        var guest = Files(folder);
        guest.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = Pouch(42) });
        guest.Write(Roster(1));
        var failed = new SessionRoster(ProgramFlow.RosterName, folder.ReadFile, (name, bytes) =>
        {
            if (name == ProgramFlow.RosterName)
            {
                throw new IOException();
            }
            folder.WriteFile(name, bytes);
        });
        Assert.Equal(Roster(1), failed.Read());
        failed.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = Pouch(77) });
        Assert.Throws<IOException>(() => failed.Write(Roster(2)));

        var reopened = Files(folder);
        Assert.Equal(Roster(1), reopened.Read());
        var empty = new WW.TestSupport.FolderGameFiles(Path.GetTempPath());
        Assert.Equal(Pouch(42), reopened.Files(empty)[TownGame.PouchFile]);
        folder.WriteFile(ProgramFlow.RosterName, Roster(0));
        Assert.Equal(Roster(0), reopened.Read());
        Assert.DoesNotContain(TownGame.PouchFile, reopened.Files(empty).Keys);
    }

    [Fact]
    public void OnlyTheCompanionChangesWhenTheRosterIsIdentical()
    {
        var folder = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
        var files = Files(folder);
        files.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = Pouch(42) });
        files.Write(Roster(1));
        var fail = true;
        var player = new SessionRoster(ProgramFlow.RosterName, folder.ReadFile, (name, bytes) =>
        {
            Assert.NotEqual(ProgramFlow.RosterName, name);
            if (fail)
            {
                throw new IOException("Disk full");
            }
            folder.WriteFile(name, bytes);
        });
        Assert.Equal(Roster(1), player.Read());
        player.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = Pouch(77) });
        Assert.Throws<IOException>(() => player.Write(Roster(1)));
        var previous = Files(folder);
        Assert.Equal(Roster(1), previous.Read());
        Assert.Equal(Pouch(42), previous.Pouches);
        fail = false;
        player.Write(Roster(1));
        Assert.Equal(Roster(1), previous.Read());
        Assert.Equal(Pouch(77), previous.Pouches);
    }

    [Fact]
    public void EmptyingTheLastPouchClearsTheNextGreetingAndNeverWritesOtherTownFiles()
    {
        var folder = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
        var guest = Files(folder);
        guest.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = Pouch(42), ["unknown"] = [91] });
        guest.Write(Roster(1));
        guest.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = [] });
        guest.Write(Roster(2));
        var reopened = Files(folder);
        Assert.Equal(Roster(2), reopened.Read());
        Assert.Empty(reopened.Files(new WW.TestSupport.FolderGameFiles(Path.GetTempPath()))[TownGame.PouchFile]);
        Assert.Null(folder.ReadFile("unknown"));
    }

    private static SessionRoster Files(MemorySaveFolder folder) => new(ProgramFlow.RosterName, folder.ReadFile, folder.WriteFile);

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

using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Net.Tests;

/// <summary>
/// v18h: a session that continues a save writes the save's roster over the host's roster file, as single play's load does (the original's
/// <c>RestoreCurrentGame_</c> restores <c>ROSTER.DAT</c> from the save's archive): the same bytes after either. v18g saw the host's roster hold the save's
/// party after a session and asked whether it was multiplayer's alone; it is not, and MULTIPLAYER.md now says so. Needs the game copy,
/// <c>fixtures/save100-game00.sav</c> and the creation tour's roster.
/// </summary>
// new: no original counterpart; tests of SessionStart.Make over ProgramFlow.PlaySession beside ProgramFlow.StartFromSave
public sealed class ContinuedSaveRosterTests
{
    [Fact]
    public void ATornArchiveCannotReplaceTheLocalRoster()
    {
        if (Fixture() is not (var files, var save, var roster))
        {
            return;
        }
        var file = SaveFile.Parse(save);
        var archive = GameArchive.Parse(file.Archive!);
        archive.Set(GameArchive.RosterFile, archive.Roster![..^1]);
        file.Archive = archive.Bytes();
        var player = Folder(roster);
        var flow = new ProgramFlow(files, player, () => 7, null);
        Assert.Throws<InvalidDataException>(() => flow.StartFromSave(file.Bytes()));
        Assert.Equal(roster, player.ReadFile(ProgramFlow.RosterName));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContinuingASaveUsesItsPouchesEvenIfALocalKeyMatches(bool hosting)
    {
        if (Fixture() is not (var files, var save, var roster))
        {
            return;
        }
        var file = SaveFile.Parse(save);
        var archive = GameArchive.Parse(file.Archive!);
        var saved = new RosterFile(archive.Roster);
        var index = Array.FindIndex(saved.Places, p => p > 0);
        var member = saved.Read(index);
        var pouch = member.Items[9];
        pouch.Id = 95;
        var extras = new GameExtras();
        var potion = new InventoryItem { Id = 8, Charges = 1, Condition = 84 };
        extras.Pouches.Open(pouch).Add(new PouchItem(0, potion));
        saved.WriteRecord(index, member);
        archive.Set(GameArchive.RosterFile, saved.Bytes());
        file.Archive = archive.Bytes();
        file.Gap = SaveGap.Join(RulesRecord.Write(RulePreset.Fixed), ExtrasRecord.Write(extras));

        // The local companion uses the same key for a different potion.
        var player = Folder(roster);
        var local = SessionRoster.For(player);
        potion.Condition = 21;
        var companion = ExtrasRecord.Write(extras);
        local.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = companion });
        local.Write(roster);
        var start = new SessionStart(file.Bytes(), local.Read(), 7, new GameplaySettings(), new MouseSettings()) { HostPouches = local.Pouches };
        var flow = new ProgramFlow(files, player, () => 7, null);
        if (hosting)
        {
            flow.PlaySession(start.Make, local.OpenTown);
        }
        else
        {
            flow.StartFromSave(file.Bytes());
        }
        Assert.Equal(saved.Bytes(), local.Read());
        var contents = ExtrasRecord.Read(local.Pouches!).Pouches;
        Assert.Equal(84, Assert.Single(contents.Of(pouch)).Item.Condition);
    }

    [Fact]
    public void ContinuingASaveWritesTheRosterFileAsSinglePlaysLoad()
    {
        if (Fixture() is not (var files, var save, var roster))
        {
            return;
        }
        var saved = GameArchive.OfSave(save).Roster!;
        Assert.NotEqual(roster, saved);

        // single play: the main menu's load
        var single = Folder(roster);
        new ProgramFlow(files, single, () => 17, null).StartFromSave(save);
        Assert.Equal(saved, single.ReadFile(ProgramFlow.RosterName));

        // a session continuing the same save: the host's town over the same roster file
        var host = Folder(roster);
        var flow = new ProgramFlow(files, host, () => 17, null);
        var start = new SessionStart(save, null, 17, new GameplaySettings(), new MouseSettings());
        flow.PlaySession(start.Make, SessionRoster.For(host).OpenTown);
        Assert.Equal(saved, host.ReadFile(ProgramFlow.RosterName));
    }

    // Load fresh bytes for each case so changes to the archive stay in memory.
    private static (FolderGameFiles Files, byte[] Save, byte[] Roster)? Fixture()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (folder is null || path is null || !File.Exists(path) || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy, saved adventure and local roster.");
            return null;
        }
        return (new FolderGameFiles(folder), File.ReadAllBytes(path), roster);
    }

    // a player's folder holding a roster file
    private static MemorySaveFolder Folder(byte[] roster)
    {
        var folder = new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 14, 12, 0, 0));
        folder.WriteFile(ProgramFlow.RosterName, roster);
        return folder;
    }
}

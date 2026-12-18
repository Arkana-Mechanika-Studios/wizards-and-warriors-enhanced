using WW.Content.Saves;
using WW.Core.Screens;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// v17c: a session's player that lost its host goes back to the session's start town with the members that were
/// out with it in its party; the original's (HostLost_, ReturnToTown_ 0x12) and a plain new game's party is empty.
/// </summary>
// new: a test of NewGame.Back, a DIVERGENCE from HostLost_ (network.c)
public sealed class HostLostPartyTests
{
    [Fact]
    public void APlayerThatLostItsHostFindsItsMembersInItsParty()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "lastparty-roster.dat"));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: HostLostPartyTests needs the game folder and fixtures/lastparty-roster.dat");
            return;
        }
        var files = new FolderGameFiles(folder);
        var roster = new RosterFile(File.ReadAllBytes(path));
        var listed = RosterRules.Listed(roster);
        Assert.NotEmpty(listed);
        foreach (var slot in listed)
        {
            roster.Values[slot] = Inn.AtTheInn;
        }
        roster.Values[listed[0]] = Inn.OutOnAdventure;               // the member the player took into the session
        roster.WriteHeader();
        var bytes = roster.Bytes();

        Assert.Equal(0, NewGame.Start(files, bytes, _ => { }, 1).Party.Count);
        var back = NewGame.Back(files, bytes, _ => { }, 1, 2);
        Assert.Equal(1, back.Party.Count);
        Assert.Equal(2, back.Town.Town);
        Assert.Equal(Inn.InTheParty, back.Town.Roster.Values[listed[0]]);
        Assert.All(listed.Skip(1), s => Assert.Equal(Inn.AtTheInn, back.Town.Roster.Values[s]));
    }
}

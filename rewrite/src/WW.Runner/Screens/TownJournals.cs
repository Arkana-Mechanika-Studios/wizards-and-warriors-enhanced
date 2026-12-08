using WW.Content.Journal;
using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The town's journals: jentry.c's state over the town's working files, the local members' journals open while the party is in a building (where a
/// guild master's talk writes entries) and written back and closed when it leaves.
/// </summary>
// orig: LoadLPCJournals_, CloseLPCJournals_ (jentry.c); each building's Init and Done call them (InitHall_.).
// C: the original's state is one with the walk's (the same globals); a block kept from the walk matters only for a file shorter than its write position
internal sealed class TownJournals(Func<WorkingFiles> folder)
{
    private readonly JournalState _state = new();

    /// <summary>The local members' journals opened (each by its record's roster slot): the entries a building's talk writes.</summary>
    public JournalEntries Open(TownParty party)
    {
        var files = Files();
        files.OpenAll(party.Order.Select(m => (m, party.Records[m]?.RosterSlot ?? -1)));
        return new JournalEntries(_state, files);
    }

    /// <summary>The local members' journals written back and closed.</summary>
    // orig: DoneHall_ (townhall.c); the live journals close on leaving the hall, pawn shop and yard
    // orig: DonePawn_ (townpawn.c); the live journals close on leaving the hall, pawn shop and yard
    // orig: DoneYard_ (townyard.c); the live journals close on leaving the hall, pawn shop and yard
    public void Close(TownParty party) => Files().CloseAll(party.Order);

    private JournalFiles Files() => new(_state, new FolderJournals(folder));
}

using WW.Core.Screens;

namespace WW.Runner.Screens;

/// <summary>The temple's graveyard, where a party wiped out in a level comes back to the town.</summary>
// orig: PartyToTempleGraveyard_ (pccreate.c)
// tests: PartyWipeTests
public sealed partial class TownGame
{
    // DIVERGENCE (D61): rewinding one player can duplicate a gift. The host's archive also contains shared levels.
    private bool UsesAdventureRollback => !MultiPlayer || LegacySessionRules;

    /// <summary>Recordings through WWMP 7 used the original inn, graveyard and inventory rules.</summary>
    internal bool LegacySessionRules { get; set; }

    /// <summary>Whether the inn offers Revert. A town replay can supply the original archive flag.</summary>
    public bool AdventureArchived
    {
        get => UsesAdventureRollback && (_adventureArchived ?? Folder.Adventure is not null);
        set => _adventureArchived = value;
    }

    private bool? _adventureArchived;

    // orig: SaveArchive_ (segwrite.c); at the gate and after the graveyard.
    private void ArchiveAdventure()
    {
        if (UsesAdventureRollback)
        {
            Folder.AdventureBegins(Roster.Bytes());
        }
    }

    /// <summary>
    /// Fallen characters reach the temple graveyard with their current records in a session.
    /// Single play restores the last adventure first and renews its archive afterwards.
    /// The graves' screen (<see cref="Core.Screens.Graveyard"/>: each member's grave, dead portrait and name) shows until a click; the hub follows it.
    /// </summary>
    // orig: PartyToTempleGraveyard_ (pccreate.c)
    // the slots of value 1 noted, RestoreArchive_ when D6ARCHIV.DAT is there, the records, SaveArchive_
    // orig: PlayDeep6_ (deep6.c)
    // the main loop calls it for gGameState 0x12, then sets gGameState 2
    public void Graveyard()
    {
        var wereOut = Enumerable.Range(0, RosterRules.Slots).Where(s => Roster.Values[s] == Inn.OutOnAdventure).ToList();
        if (UsesAdventureRollback && Folder.Revert() is { } roster)
        {
            Roster.Restore(roster);
        }
        TownReturn.ToGraveyard(Roster, Party, wereOut);
        ArchiveAdventure();
        // the screen: the dead records as ToGraveyard left them (the roster's own order), the hub closed under it
        OpenGraveyard([.. wereOut.Select(slot => Roster.Read(slot)).Select(m => (m.NameText, WorldValues.DeadPortrait(m)))]);
    }

    /// <summary>The graves' screen opens over the closed hub.</summary>
    // orig: PartyToTempleGraveyard_ (pccreate.c); its drawing and its loop until a click
    public void OpenGraveyard(IReadOnlyList<(string Name, int Portrait)> graves)
    {
        _hub = null;
        _graveyard = new Core.Screens.Graveyard([.. graves.Select(g => new Grave(g.Name, g.Portrait))], Sounds);
    }

    private Core.Screens.Graveyard? _graveyard;

    /// <summary>The graveyard open after a party wipe, or null.</summary>
    public Core.Screens.Graveyard? Graves => _graveyard;

    // one turn of the graves' screen: a click, then the hub
    // orig: PartyToTempleGraveyard_ (pccreate.c); gGameState 2 after the click
    private void GraveyardTurn(Core.Screens.Graveyard graves, ScreenPointer pointer)
    {
        graves.Turn(pointer);
        if (graves.Done)
        {
            _graveyard = null;
            OpenHub(Town);
        }
    }
}

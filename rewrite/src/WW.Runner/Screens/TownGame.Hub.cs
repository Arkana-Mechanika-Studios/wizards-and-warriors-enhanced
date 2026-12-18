using WW.Core.Screens;

namespace WW.Runner.Screens;

// new: TownGame's turn of the hub, apart from TownGame.cs
public sealed partial class TownGame
{
    /// <summary>This machine's player (<c>gLocalPlayer</c>): 1 in single play and for the host; a session's other player its own id, written in its members.</summary>
    public int LocalPlayer { get; set; } = 1;

    /// <summary>
    /// The town is a player's in a network game (<c>gMultiPlayer</c>): the inn takes one member into the party (the player's one character), and the way
    /// into the world is the session's (<see cref="Walk.WalkGame"/>'s seats).
    /// </summary>
    public bool MultiPlayer { get; set; }

    // The hub may still be visible underneath a conversation, a question or a character sheet.
    internal bool IdleForCampaign => Request is null && _sheet is null && _creation is null && _building is null &&
        _graveyard is null && _guide is null && Gate is null && ReturnTrip is null && CheckpointError is null;

    // one turn of the hub: the inn opens, a gate leads into the world where its level can be entered, the exit ends the game; a building is not ported (the hub again)
    // orig: PlayDeep6_ (deep6.c), Deep6Town_ (townhub.c); its loop by gGameState after the second
    // orig: SetSpokeEntry_ (deep6.c): C# TownGates.Leads
    private void HubTurn(TownScreen hub, ScreenPointer pointer, int elapsed)
    {
        hub.Hub.Turn(pointer, elapsed);
        // a town ball moves the game to that town: its inn, its buildings and the hub they go back to are the new town's
        // orig: Deep6Town_ (townhub.c); the balls set gTownNumber and run InitTown_, and every screen after reads gTownNumber
        Town = hub.Hub.Town;
        switch (hub.Hub.Stage)
        {
            case GameStage.TownHub:
                return;
            case GameStage.Inn:
                OpenInn();
                return;
            case GameStage.World:
                var (spoke, entry) = TownGates.Leads(hub.Hub.Town, hub.Hub.SpokeEntry, 0);
                if (CanEnter(spoke))
                {
                    _hub = null;
                    Gate = (spoke, entry);
                    return;
                }
                Asked.Add($"level {spoke}, entry {entry}");
                break;
            case GameStage.MainMenu:
                Quit = true;
                return;
            case GameStage.Tavern or GameStage.Shipyard or GameStage.TownHall or GameStage.PawnShop or GameStage.Dojo or GameStage.MagicShop or GameStage.Temple
                or GameStage.Armory:
                OpenBuilding(hub.Hub.Stage);
                return;
            case GameStage.LoadGame:
                _hub = null;
                LoadAsked = true;
                return;
            default:
                // the stages that open nothing (the multiplayer one): the hub again
                Asked.Add($"stage {hub.Hub.Stage}");
                break;
        }
        Asked.AddRange(hub.Asked);
        OpenHub(Town);
    }

    /// <summary>
    /// A viewing aid for a host's pictures (no game logic): a game begins in the village's hub and the roster's first <paramref name="members"/> join the party
    /// (a party already in town goes to the inn first). False without a member.
    /// </summary>
    // new: no original counterpart; the SDL host's --menu-pictures
    public bool HubWithMembers(int members)
    {
        Inn.PartyToInn(Roster, Party);
        RosterRules.ResetToInn(Roster);
        OpenHub(0);
        foreach (var slot in RosterRules.Listed(Roster).Take(members))
        {
            Party.Add(Roster.Read(slot));
        }
        return Party.Count > 0;
    }

    /// <summary>
    /// The party goes to the inn, every member of the roster is back at the inn as a game begins, and the hub of <paramref name="town"/> opens: a session's
    /// start from the game room, where each player then chooses its one member at the inn. A player's members
    /// out on an adventure (its single play's saved party) would otherwise stay out and the player could choose none (v17b's two-copy check).
    /// </summary>
    // orig: PartyToInn_ and PartyResetToInn_ (pccreate.c, a game begins); the network game's town: Deep6TownInn_ takes one member (deep6.c)
    public void AllToInn(int town)
    {
        Inn.PartyToInn(Roster, Party);
        RosterRules.ResetToInn(Roster);
        OpenHub(town);
    }
}

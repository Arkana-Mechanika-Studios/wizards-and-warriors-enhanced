using WW.Core.Screens;

namespace WW.Runner.Screens;

// new: TownGame's turn of the hub, apart from TownGame.cs
public sealed partial class TownGame
{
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
}

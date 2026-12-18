using WW.Core.Composition;
using WW.Core.Screens;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// The walk's options bar: the save screen, the questions, the end of the game in the world, and the options book's request for the host.
// orig: ExecSystemOption_ (d6spoke.c)
public sealed partial class WalkGame
{
    /// <summary>
    /// The options ball asked for the options book (the world's, or the hub's of the town the walk is in): the host opens it between frames and calls
    /// <see cref="OptionsClosed"/> when it closes.
    /// </summary>
    // orig: ExecSystemOption_ (d6spoke.c); its value 52 calls ConFig_Display_
    public bool OptionsAsked => _optionsAsked || (_town?.OptionsAsked ?? false) || (_home?.Hub?.OptionsAsked ?? false);

    private bool _optionsAsked;

    // a world over a start with the chosen difficulty: the level's creatures are made with it, as the original reads gMonsterDifficulty in InitMONSToMonster_
    // orig: InitMONSToMonster_ (monster.c)
    private WalkWorld NewWorld(StartingGame game, WalkLevelData level) => new(_options is { } options ? game with { Difficulty = options.Difficulty } : game, level);

    /// <summary>The options book has closed: the request is cleared.</summary>
    public void OptionsClosed()
    {
        _optionsAsked = false;
        if (_town is { } town)
        {
            town.OptionsAsked = false;
        }
        if (_home?.Hub is { } hub)
        {
            hub.OptionsAsked = false;
        }
    }

    // ExecSystemOption_'s screens over the walk
    // orig: ExecSystemOption_ (d6spoke.c); its calls
    // (a session's seat's own: its quit takes that seat's player out, whichever seat the call comes in)
    private sealed class GameOptions(WalkGame game, WalkSeat? seat = null) : ISystemOptionSeams
    {
        // the game state ExecSystemOption_'s quit sets (ReturnToTown_'s argument)
        private const int LeaveGameState = 15;

        public void SaveScreen(Action<int> closed) => game.OpenSaveLoad(restore: false, s => closed(s.Result));

        public void Ask(string question, Action<int> answered)
        {
            game._seat.Question = new ButtonRequest(question, new ClassicRequestLayout(), game.Sounds);
            game._seat.Answered = answered;
        }

        // the options book is the host's (it holds the settings): the walk notes the request and the host opens the book between frames
        public void OptionsScreen()
        {
            if (!game._seat.Leads)
            {
                game.TownAsked.Add("options of another seat");     // the book is the host's settings (R5 gives each player its own)
                return;
            }
            game.TownAsked.Add("options");
            game._optionsAsked = true;
        }

        // gGameState 15: the world's loop ends and the main program comes back to the town's hub, the party in the inn
        // STAND-IN(PartyToInn_): PartyToInn_ (the roster is not ported): the hub shows no party
        public void LeaveGame()
        {
            // a network game's quit: the player in play leaves the world for its own town (gGameState 14), the world running on for the others
            if (game._world.InSession)
            {
                game.SeatLeaves(seat ?? game._seat, QuitState);
                return;
            }
            // a walk from the town goes back to it; ReturnParty_ with 15 records nothing and leaves the town's party empty
            if (game._home is not null)
            {
                game.ReturnHome(game._home.Town, LeaveGameState);
                return;
            }
            if (game._walkStart.Town is not { } content)
            {
                game.TownAsked.Add("leave the game without the town's files");
                return;
            }
            game._townView ??= new TownView(content.Tables.StartFrame);
            game._town = new TownScreen(content, game._homeTown, game._townView, new NoTownParty(), sounds: game.Sounds);
        }
    }
}

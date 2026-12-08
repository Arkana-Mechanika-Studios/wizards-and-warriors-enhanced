namespace WW.Runner.Walk;

// The walk's ending movie: the event code's request, handed to the host once the party is back in the town.
// orig: Deep6Spoke_ (d6spoke.c)
public sealed partial class WalkGame
{
    /// <summary>
    /// The ending's movie the event code asked for (ENDGAME: 1 to 3), once, when the level has been left for the town: the host plays it between two
    /// frames. 0: none asked for, or the level is not left yet.
    /// </summary>
    // orig: Deep6Spoke_ (d6spoke.c); after ReturnToTown_: EventMovie_ with gEventMovieFlag when it is not 0, then the flag cleared
    public int TakeEndingMovie()
    {
        if (_world.Events?.DeedState is not { EndingMovie: not 0 } deed || deed.GameState == Core.Events.EventDeedState.LeaveLevelState)
        {
            return 0;
        }
        (var movie, deed.EndingMovie) = (deed.EndingMovie, 0);
        return movie;
    }
}

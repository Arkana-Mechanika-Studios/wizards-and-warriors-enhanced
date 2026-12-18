using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: a session started from the game room: every player, the host's too, starts in its own
// town with its party at the inn (one member each), in the town the room chose, the room's safeguard set on the world. No original counterpart as one
// method: the original's DoGameCreation_NoWOL_ (mpconn.c, not written in the project) set g_gameOptions and each machine went to its town (gGameState 2)
public sealed partial class WalkGame
{
    /// <summary>
    /// The session starts as the game room left it: the world's network role on with the room's safeguard (<paramref name="safeMode"/>: 3 Safe, 2 Protected,
    /// 1 PC Guard, 0 Deathmatch), the host's player sent from the world to its own town (<paramref name="town"/>: 0 to 2) as its quit sends it, its members to
    /// the inn, where it chooses its one member as every player does (D4). The world is written and set aside until the first player enters it by a gate; a new
    /// adventure's (<see cref="SetAside"/>) is set aside already, and nobody leaves it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The game has no town of its own (a session needs the host's).</exception>
    // orig: PlayDeep6_ (deep6.c): after the game room every machine's gGameState 2 (its town); ReturnToTown_ (d6spoke.c) for a party
    // in the world; Deep6TownInn_'s room of one in a network game
    public void StartSessionInTown(int safeMode, int town)
    {
        StartSession(safeMode);
        var host = _seats[0];
        if (host.Town is not { } home)
        {
            throw new InvalidOperationException("a session from the game room needs the host's town");
        }
        if (!_worldSetAside && host.Front is { LeftTheWorld: false } front && _world.Fronts.Contains(front))
        {
            SeatLeaves(host, Core.Screens.TownReturn.EnterTownState, town);
        }
        home.AllToInn(town);
        host.InTown = true;
    }

    // Resume without the new adventure's greeting or the single-player load that replaces a personal roster.
    internal static WalkGame ResumeInTown(WalkStart start, TownGame home) =>
        new(start) { Home = home, _worldSetAside = true };

    /// <summary>
    /// A session's world set aside from its start (a new adventure, v18d: <see cref="Screens.NewGame.SessionWorld"/>): the level <paramref name="start"/> made
    /// with nobody in it, <paramref name="home"/> the host's town. Nothing of it is written: the first player to enter by a gate makes its level again from the
    /// town's working files (<see cref="EnterTheWorldAgain"/>), as a new game's gate does.
    /// </summary>
    // new: no original counterpart (the original's controller always started from its own adventure)
    public static WalkGame SetAside(WalkStart start, TownGame home) => new(start) { Home = home, _worldSetAside = true, NewAdventure = true };

    /// <summary>
    /// The session plays a new adventure (<see cref="SetAside"/>): every player's town greets its party with the guide's opening talk the first time it leaves
    /// its inn with a member, as the host's town does (each player's own, answered by that player); a continued save's greets nobody.
    /// </summary>
    // orig: PlayDeep6_ (deep6.c); on each machine, after its inn: gInitGarethFlag from that machine's own gGarethFlag (gameopt.dat) and its own party
    // DIVERGENCE (D34 of the design note): the flag is the session's new adventure, as our single play's new game sets it (TownGame.OpenGuide's DIVERGENCE),
    // not each machine's gameopt.dat
    public bool NewAdventure { get; private init; }
}

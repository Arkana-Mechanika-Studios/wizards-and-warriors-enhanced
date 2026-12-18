using WW.Core.Characters;
using WW.Core.Creatures;

namespace WW.Core.Composition;

/// <summary>
/// The players of a multiplayer session (<c>gPlayerIds</c>, <c>gPlayerPCAop</c>): each player's id by its place (the host's first), and the member each
/// steers. The rules ask a player's place (<c>PlayerIndex_</c>): the experience of a kill is shared per player, the members' turns read their player's
/// steered member. Single play has none: every seam answers the one player's place, 0, as before the sessions.
/// </summary>
// orig: _gPlayerIds (deep6.c), _gPlayerPCAop (d6glob.c), PlayerIndex_ (deep6.c)
public sealed class SessionPlayers(CreatureTable creatures)
{
    /// <summary>Each player's id by place, 0 no player (<c>gPlayerIds</c>, six places).</summary>
    public int[] Ids { get; } = new int[Party.Size];

    /// <summary>The member each player steers, by place (<c>gPlayerPCAop</c>); -1 no player.</summary>
    public int[] Steered { get; } = [.. Enumerable.Repeat(-1, Party.Size)];

    /// <summary>A player's place, -1 for an id no player has.</summary>
    // orig: PlayerIndex_ (deep6.c); the id's place in gPlayerIds
    public int IndexOf(int player) => player > 0 ? Array.IndexOf(Ids, player) : -1;

    /// <summary>The place of a member's player (its creature's player id).</summary>
    public int IndexOfMember(int member) => IndexOf(creatures[member].Player);
}

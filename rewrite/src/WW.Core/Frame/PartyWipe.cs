namespace WW.Core.Frame;

/// <summary>
/// The party's end in a level: while no member of this player stands alive (life state 0), a grave time runs down by the frame's milliseconds; when it has
/// run out the warning shows and the game leaves the level for the temple's graveyard (game state 18). Checked once a frame, at the end of the world loop's
/// pass and of each loop it enters.
/// </summary>
// orig: CheckPartyWipe_, CheckTerminateGameLoop_ (d6spoke.c); as the original behaves
// orig: _gGraveTime (d6spoke.c); Deep6Spoke_ (d6spoke.c)
// the level's loop sets the grave time to 5000 as the level starts
// tests: PartyWipeTests
public sealed class PartyWipe
{
    /// <summary>The game state of the way to the graveyard (<c>gGameState</c> 0x12).</summary>
    public const int GraveyardState = 0x12;

    /// <summary>The warning's text: "The Entire Party~Has Been Wiped Out!" (spokestr[114], string 5114).</summary>
    public const int WarningText = 5114;

    /// <summary>The grave time a level starts with (ms).</summary>
    public const int StartMs = 5000;

    private const short Alive = 1;

    /// <summary>The grave time left (<c>gGraveTime</c>, ms).</summary>
    public int GraveTime { get; set; } = StartMs;

    /// <summary>The party was found wiped out: the game state is the graveyard's (<c>gGameState</c> 0x12).</summary>
    public bool Over { get; set; }

    /// <summary>One check: true once, the frame the grave time runs out with no member of this player alive (the warning is then due).</summary>
    /// <param name="members">Each member of the party (<c>gPartyI</c>): its player (pc +0) and its life state (pc +0x19C: 0 alive, 1 stone, 3 dead).</param>
    /// <param name="localPlayer">This machine's player (<c>gLocalPlayer</c>).</param>
    /// <param name="frameMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
    // orig: CheckPartyWipe_ (d6spoke.c); a member of this player below 1 ends the check; the time runs down while it is above the frame's
    public bool Check(IEnumerable<(int Player, short LifeState)> members, int localPlayer, int frameMs)
    {
        if (Over || HasSurvivor(members, localPlayer))
        {
            return false;
        }
        if (GraveTime > frameMs)
        {
            GraveTime -= frameMs;
            return false;
        }
        Over = true;
        return true;
    }

    // Another player can still revive this player's character while the warning is on screen.
    internal bool TryRecover(IEnumerable<(int Player, short LifeState)> members, int localPlayer)
    {
        if (!HasSurvivor(members, localPlayer))
        {
            return false;
        }
        GraveTime = StartMs;
        Over = false;
        return true;
    }

    private static bool HasSurvivor(IEnumerable<(int Player, short LifeState)> members, int localPlayer) =>
        members.Any(m => m.Player == localPlayer && m.LifeState < Alive);
}

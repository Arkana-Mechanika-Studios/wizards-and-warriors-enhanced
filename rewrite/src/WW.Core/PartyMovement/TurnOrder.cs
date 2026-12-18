using WW.Core.Creatures;

namespace WW.Core.PartyMovement;

/// <summary>
/// The order the steering passes through the members in a turn-based fight (<c>gPCNextOrder</c>): the member steered last stands at its end, so the
/// steering goes to the member that has waited longest. Outside a fight it is set anew each frame from the party's order, starting after the steered member.
/// </summary>
// orig: _gPCNextOrder (d6spoke.c); six ints after gPCCombatID, saved and restored with it (Deep6Spoke_ sets it anew as the level starts)
public sealed class TurnOrder
{
    /// <summary><c>gPCNextOrder</c>: the members, the next to be steered first.</summary>
    public int[] Next { get; } = new int[PartyMotion.Members];

    /// <summary>The order is set from the party's: the members from <paramref name="member"/> on, then those before it; then <paramref name="member"/> goes last.</summary>
    /// <param name="member">The steered member (<c>gPCaop</c>).</param>
    /// <param name="party">The party's members in its order (<c>gPartyI</c>, <c>gPartyN</c>).</param>
    // orig: InitPCAOPNextOrder_ (d6spoke.c); as the original behaves; a member not in the party starts the order at the party's end (the first loop is empty)
    public void Init(int member, IReadOnlyList<int> party)
    {
        var at = 0;
        while (at < party.Count && party[at] != member)
        {
            at++;
        }
        var n = 0;
        for (var k = at; k < party.Count; k++)
        {
            Next[n++] = party[k];
        }
        for (var k = 0; k < at; k++)
        {
            Next[n++] = party[k];
        }
        PutLast(member, party.Count);
    }

    /// <summary><paramref name="member"/> goes to the order's end, the members after it move up one; a member not in the order replaces the last.</summary>
    /// <param name="member">The member just steered.</param>
    /// <param name="count">The party's size (<c>gPartyN</c>).</param>
    // orig: SetPCAOPNextOrder_ (d6spoke.c); as the original behaves; the member not found: D6Debug_ ("newaop not in NextOrder list!"), the last place taken
    public void PutLast(int member, int count)
    {
        var at = 0;
        while (at < count && Next[at] != member)
        {
            at++;
        }
        if (at == count)
        {
            at = count - 1;
        }
        for (; at < count - 1; at++)
        {
            Next[at] = Next[at + 1];
        }
        Next[count - 1] = member;
    }

    /// <summary>
    /// The member the steering passes to: the first in the order that is in play, not dying, neither charmed nor insane, standing or walking (action 0 or 1),
    /// and not <paramref name="steered"/>; -1 when none is.
    /// </summary>
    /// <param name="steered">The steered member (<c>gPCaop</c>).</param>
    /// <param name="count">The party's size (<c>gPartyN</c>).</param>
    /// <param name="creatures">The creature table (the members' records are its first slots).</param>
    /// <param name="local">Whether a member is the local player's (a session's seat steers only its own); null: every member is (single play).</param>
    // orig: NextPCAOPNextOrder_ (d6spoke.c); as the original behaves; its call of SetPCAOP_ on the member found is the caller's
    // C: the member's player must be the local one (pc +0): single play's members are all the local player's; no test of the creature's kind
    public int NextToSteer(int steered, int count, CreatureTable creatures, Func<int, bool>? local = null)
    {
        for (var i = 0; i < count; i++)
        {
            var m = Next[i];
            var c = creatures[m];
            if (c.InUse != 0 && c.DeathState == 0 && c.Afflictions[Affliction.Charmed] == 0 && c.Afflictions[Affliction.Insane] == 0
                && (c.Action is 0 or CreatureAction.Walking) && m != steered && (local?.Invoke(m) ?? true))
            {
                return m;
            }
        }
        return -1;
    }

    /// <summary>
    /// The pass key's turn. A steered member that stands or walks hands the steering to the next member of the order (<paramref name="steer"/>, which
    /// answers the member steered after it); when the steering stays (nobody to take it, or the member is in an action) and the fight ramps, the fight's
    /// clock jumps to the least time a waiting member (in play, not dying) still waits.
    /// </summary>
    /// <param name="steered">The steered member (<c>gPCaop</c>).</param>
    /// <param name="party">The party's members in its order (<c>gPartyI</c>, <c>gPartyN</c>).</param>
    /// <param name="creatures">The creature table.</param>
    /// <param name="ramping">The fight ramps (<c>gMonstersRamping</c>).</param>
    /// <param name="motion">The party's motion state: its jump clock (<c>gAutoJumpClock</c>).</param>
    /// <param name="steer">Steers a member (<c>SetPCAOP_</c>) and answers the member steered then.</param>
    /// <param name="local">Whether a member is the local player's (<see cref="NextToSteer"/>); null: every member is.</param>
    // orig: PassPCTurn_ (d6spoke.c); as the original behaves, single play's path (it clears gPCPassFlag first: the caller's); tests: WW.FunctionTests
    // C: a wait of 0xFFFFFFF0 or more does not count (the search starts there, unsigned)
    public void Pass(int steered, IReadOnlyList<int> party, CreatureTable creatures, bool ramping, PartyMotion motion, Func<int, int> steer, Func<int, bool>? local = null)
    {
        if (creatures[steered].Action is CreatureAction.Ready or CreatureAction.Walking)
        {
            var next = NextToSteer(steered, party.Count, creatures, local);
            if (next >= 0 && steer(next) != steered)
            {
                return;
            }
        }
        if (!ramping)
        {
            return;
        }
        var soonest = LongestWait;
        var found = false;
        foreach (var member in party)
        {
            var c = creatures[member];
            if (c.InUse != 0 && c.DeathState == 0 && c.Action == CreatureAction.Waiting && soonest > c.PhaseClock)
            {
                found = true;
                soonest = c.PhaseClock;
            }
        }
        if (found)
        {
            motion.AutoJumpClock = unchecked((int)soonest);
        }
    }

    private const uint LongestWait = 0xFFFFFFF0;
}

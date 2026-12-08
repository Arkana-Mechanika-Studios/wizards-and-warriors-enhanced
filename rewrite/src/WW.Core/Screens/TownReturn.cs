using WW.Core.Creatures;
using WW.Core.Characters;

namespace WW.Core.Screens;

/// <summary>
/// The party between the world and the town: what the original does to the members' records and the roster when the party leaves a level for a
/// town, enters a level from the town, and when a building of the town is left. The records are the world's (<c>pc</c>) and the town's (<c>_lpc</c>) copies;
/// the roster holds them between games.
/// </summary>
// orig: ReturnParty_, PartyToLocal_, ReSpell_, ResetAffli_, Deep6Spoke_ (d6spoke.c)
// orig: RecordPC_ (pccreate.c)
// orig: SaveLocalParty_, PlayLocalParty_ (deep6.c); as the original behaves (single play: the network's branches are not ported)
// tests: TownReturnTests, NewGameTests (a new game out and back)
public static class TownReturn
{
    /// <summary>The game state a level's event leaves for a town (ENTERTOWN), and the town's hub: the two states whose party is taken to the town.</summary>
    public const int EnterTownState = 14, TownHubState = 2;

    /// <summary>The value <c>RecordPC_</c> is given to leave a slot's value as it is.</summary>
    public const int KeepValue = -1;

    /// <summary>
    /// The party leaves a level for the town (<c>ReturnParty_</c>): each of this player's members, in the party's order, takes the town as its home and is
    /// written to its roster slot, in the party (value 2); the town's party is emptied, then filled with every member, its mana full and its afflictions of
    /// the level cleared (<c>PartyToLocal_</c>). A state other than the town's (the party lost, the graveyard) writes nothing and leaves the town's party empty.
    /// </summary>
    /// <param name="roster">The roster.</param>
    /// <param name="party">The town's party (emptied, then filled).</param>
    /// <param name="members">The world's records of the party, in its order (<c>gPartyI</c>); changed as the original changes <c>pc</c>.</param>
    /// <param name="state">The game state the level is left for (<c>ReturnToTown_</c>'s argument).</param>
    /// <param name="town">The town (<c>gTownNumber</c>).</param>
    /// <param name="player">This machine's player (<c>gLocalPlayer</c>).</param>
    // orig: ReturnParty_ (d6spoke.c); as the original behaves: the record loop first (RecordPC_ with 2 after pc +0x2764 = gTownNumber), gLocalN 0 and gLocalS,
    // gLocalI cleared, then PartyToLocal_(gPartyI[i], gLocalN++) for every member, gPartyN 0; the network's branch (NetMsg_DELPC_) not ported
    public static void ReturnParty(IRoster roster, TownParty party, IReadOnlyList<PartyMember> members, int state, int town, int player)
    {
        var toTown = state is EnterTownState or TownHubState;
        foreach (var member in members)
        {
            if (member.Player == player && toTown)
            {
                member.HomeTown = town;
                Record(roster, member, Inn.InTheParty);
            }
        }
        party.Clear();
        if (!toTown)
        {
            return;
        }
        foreach (var member in members)
        {
            ToTown(member);
            party.Add(member);
        }
    }

    /// <summary>A member's record written to its roster slot, with a value (<see cref="KeepValue"/> keeps the slot's): a slot not in use is given value 0 and no record.</summary>
    // orig: RecordPC_ (pccreate.c); as the original behaves: rosterHead[slot] 0 gives D6Debug_ "RecordPC PCPtr == 0 Error" and the value 0; the header is written
    // only for a value other than -1
    public static void Record(IRoster roster, PartyMember member, int value)
    {
        var slot = member.RosterSlot;
        if (roster.Places[slot] == 0)
        {
            value = 0;
        }
        else
        {
            roster.WriteRecord(slot, member);
        }
        if (value != KeepValue)
        {
            roster.Values[slot] = value;
            roster.WriteHeader();
        }
    }

    /// <summary>A member taken from the level to the town (<c>PartyToLocal_</c>'s rules): its mana full in every school and the level's afflictions cleared.</summary>
    // orig: PartyToLocal_ (d6spoke.c): ReSpell_ (each school's mana, pc +0x1D8, from its most, +0x1E4), ResetAffli_ (the dwords at
    // pc +0x1A0, +0x1A8, +0x1AC and +0x1C0: affliction words asleep, silenced, paralyzed and poison clock)
    public static void ToTown(PartyMember member)
    {
        for (var school = 0; school < member.MaxMana.Length; school++)
        {
            member.Mana[school] = member.MaxMana[school];
        }
        foreach (var word in LevelAfflictions)
        {
            member.StatusWords.Afflictions[word] = 0;
        }
    }

    private static ReadOnlySpan<Affliction> LevelAfflictions => [Affliction.Asleep, Affliction.Silenced, Affliction.Paralyzed, Affliction.PoisonClock];

    /// <summary>
    /// The party enters a level from the town (<c>Deep6Spoke_</c>'s entry): each of this player's members is written to its roster slot, out on an
    /// adventure (value 1). The town's party is then empty (<c>PlayLocalParty_</c> moved it to the world).
    /// </summary>
    // orig: Deep6Spoke_ (d6spoke.c);: RecordPC_(pc[gPartyI[i]], 1) for the local player's members; PlayLocalParty_
    // (deep6.c): gLocalN 0
    public static void LeaveTown(IRoster roster, TownParty party, int player)
    {
        foreach (var member in party.Members)
        {
            if (member.Player == player)
            {
                Record(roster, member, Inn.OutOnAdventure);
            }
        }
        party.Clear();
    }

    /// <summary>
    /// The party wiped out in a level comes to the temple's graveyard, after the game went back to the start of the adventure (the archive restored by the
    /// caller): the town's party is emptied, every roster slot is at the inn, and each member that was out on the adventure is written back dead (life state at
    /// least 3) with no hit points.
    /// </summary>
    /// <param name="roster">The roster, as the archive left it.</param>
    /// <param name="party">The town's party (emptied).</param>
    /// <param name="wereOut">The slots that were out on the adventure before the archive was restored.</param>
    // orig: PartyToTempleGraveyard_ (pccreate.c); as the original behaves: gLocalN 0 and gLocalI cleared, each value 0, each noted record's
    // +0x19C raised to 3 and +0xF6 0, SavePC_ with value 0; the graves' drawing (DrawPCGrave_) is the screen's
    public static void ToGraveyard(IRoster roster, TownParty party, IReadOnlyList<int> wereOut)
    {
        const short Dead = 3;
        party.Clear();
        Array.Clear(roster.Values);
        foreach (var slot in wereOut)
        {
            var member = roster.Read(slot);
            if (member.Petrified < Dead)
            {
                member.Petrified = Dead;
            }
            member.HitPoints = 0;
            roster.Write(slot, member, Inn.AtTheInn);
        }
        roster.WriteHeader();
    }

    /// <summary>A building of the town is left (<c>SaveLocalParty_</c>): every member of the town's party written to its slot, the values kept.</summary>
    // orig: SaveLocalParty_ (deep6.c): RecordPC_(&amp;lpc[gLocalI[i]], -1), then GMData_Write_ (TownGame.SaveGuild writes the two guild words)
    public static void SaveLocalParty(IRoster roster, TownParty party)
    {
        foreach (var member in party.Members)
        {
            Record(roster, member, KeepValue);
        }
    }
}

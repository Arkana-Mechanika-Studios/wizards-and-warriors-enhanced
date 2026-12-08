using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.Text;

namespace WW.Core.PartyMovement;

/// <summary>What switching the party's flight reaches outside the creature table: the members' players and traits, their names, the lines and the animation.</summary>
// new: the outside calls of PCFlyMode_ (d6spoke.c)
public interface IFlightSeams
{
    /// <summary>The party's creature slots in order (<c>gPartyI</c>).</summary>
    IReadOnlyList<int> Party { get; }

    /// <summary>The player a member belongs to (its sheet's byte +0x2758).</summary>
    // orig: _pc (d6glob.c) +0x2758
    int PlayerOf(int member);

    /// <summary>Whether the member has a trait.</summary>
    // orig: HasTrait_ (pcskill.c)
    bool HasTrait(int member, Trait trait);

    /// <summary>The member's name as the lines write it.</summary>
    // orig: MyName_ (combat.c)
    string Name(int member);

    /// <summary>One of the level's strings (<c>spokestr</c>): 103 they fly, 104 they land, 105 one cannot fly.</summary>
    // orig: _spokestr (d6spoke.c)
    string Text(int line);

    /// <summary>The member's ready stance (<c>Anim_Ready_</c> with 0).</summary>
    // orig: Anim_Ready_ (asets.c)
    int ReadyAnimation(int member);

    /// <summary>The member plays a sequence at once, nothing queued after it.</summary>
    // orig: IntrMonsterAnimSet_ (monster.c); with -1, -1 and -1
    void PlayAnimation(int member, int sequence);

    /// <summary>A line for the fight's messages (1,000 ms, colour 15).</summary>
    // orig: QueueCombatMsg_ (textmsg.c)
    void Say(string line);
}

/// <summary>
/// A member switches the flight of its player's members: a flying party lands (each member's flight and lift bits cleared); a party on the ground flies
/// (both bits set) unless another member of that player cannot (no wings, and dead, paralyzed or asleep), which the line says. Either way the
/// member who asked stops what it did and takes its ready stance, and the line goes to the messages unless the call is quiet.
/// </summary>
// orig: PCFlyMode_ (d6spoke.c); as the original behaves; tests: WW.FunctionTests RidingAdapters
public static class PartyFlight
{
    private const int FlyLine = 103, LandLine = 104, CannotLine = 105;
    // +0x270's bits it sets and clears together: the flight (0x20) and a lift bit (0x02, meaning UNCERTAIN: the cruise height's)
    private const MoveFlags Lift = (MoveFlags)0x02;

    /// <summary>Switches the flight of <paramref name="member"/>'s player's members; <paramref name="quiet"/> says no line and lets any action switch it.</summary>
    /// <returns>The line written (<c>zStr</c>), said or not; null where the member's action refused the switch.</returns>
    /// <param name="table">The creatures.</param>
    /// <param name="seams">The party, names, lines and animation.</param>
    /// <param name="member">The member who asks.</param>
    /// <param name="quiet">Non-zero: no line, and the member's action is not checked (a mount's rider).</param>
    // orig: PCFlyMode_ (d6spoke.c); as the original behaves
    // C: the loud call is refused while the member does something other than nothing (action 0) or the walk (1)
    public static string? Toggle(CreatureTable table, IFlightSeams seams, int member, int quiet)
    {
        var c = table[member];
        if (quiet == 0 && c.Action is not 0 and not 1)
        {
            return null;
        }
        var player = seams.PlayerOf(member);
        string line;
        if ((c.Flags & MoveFlags.Hover) != 0)
        {
            foreach (var m in seams.Party.Where(m => seams.PlayerOf(m) == player))
            {
                table[m].SinkTime = 0;
                table[m].Flags &= ~(MoveFlags.Hover | Lift);
            }
            line = CFormat.Sprintf(seams.Text(LandLine), seams.Name(member));
        }
        else
        {
            foreach (var m in seams.Party)
            {
                var o = table[m];
                if (m != member && seams.PlayerOf(m) == player && (o.Flags & MoveFlags.Hover) == 0 && !seams.HasTrait(m, Trait.FaeryWings)
                    && (o.DeathState != 0 || o.Afflictions[(int)Affliction.Paralyzed] != 0 || o.Afflictions[(int)Affliction.Asleep] != 0))
                {
                    // C: the names are asked the other's first (its push comes first); the line takes the asker's first
                    var other = seams.Name(m);
                    var refused = CFormat.Sprintf(seams.Text(CannotLine), seams.Name(member), other);
                    if (quiet == 0)
                    {
                        seams.Say(refused);
                    }
                    return refused;
                }
            }
            foreach (var m in seams.Party.Where(m => seams.PlayerOf(m) == player))
            {
                table[m].Flags |= MoveFlags.Hover | Lift;
                table[m].SinkTime = 0;
            }
            line = CFormat.Sprintf(seams.Text(FlyLine), seams.Name(member));
        }
        c.Action = 0;
        c.ActionArg = 0;
        c.Gait = 0;
        c.PhaseClock = 0;
        seams.PlayAnimation(member, seams.ReadyAnimation(member));
        if (quiet == 0)
        {
            seams.Say(line);
        }
        return line;
    }
}

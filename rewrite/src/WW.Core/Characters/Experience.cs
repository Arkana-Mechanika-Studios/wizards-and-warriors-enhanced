using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Characters;

/// <summary>What the experience rules call that is not theirs.</summary>
// new: the seams of Experience, by the original callee each stands for
public interface IExperienceSeams
{
    /// <summary>The index of a player in the game's player list, or -1.</summary>
    // orig: PlayerIndex_ (deep6.c) seam: the network's players
    int PlayerIndex(int player);

    /// <summary>Whether this machine's player is in the game world (its index and <c>gPlayerLoc</c>).</summary>
    // orig: ProcMsgAWARDEXP_ (network.c) seam: PlayerIndex_ of gLocalPlayer and gPlayerLoc
    bool LocalPlayerInWorld();

    /// <summary>The award is sent to the member's own machine (a member of another player).</summary>
    // orig: Network_Send_ (network.c) seam: the network (multiplayer)
    void SendAward(int member, int amount);

    /// <summary>The award's line (the member's name and the amount).</summary>
    // orig: sprintf_, QueueCombatMsg_ (combat.c) seam: messages
    void AwardLine(int member, int amount);
}

/// <summary>
/// Experience outside the kill's share (the fight's <c>Damage.ShareExperience</c>): a box's or a deed's experience shared among the members in play, and the
/// owed experience given once a frame. The owed amounts and the panels' redraw flags are the fight's <see cref="KillBook"/>, one copy.
/// </summary>
// orig: TreasureDivvyExp_ (combat.c), AwardExp_ (monster.c), NetMsg_AWARDEXP_, ProcMsgAWARDEXP_ (network.c)
// as the original behaves
// tests: WW.FunctionTests CharacterAdapters
public sealed class Experience(CreatureTable table, Party party, KillBook book, IExperienceSeams seams)
{
    /// <summary>
    /// An amount of experience is owed to each member in play (in use, not dying) whose player is known: to all of them when <paramref name="everyone"/>,
    /// else only to those of the giver's player.
    /// </summary>
    // orig: TreasureDivvyExp_ (combat.c)
    // as the original behaves; C: the giver's player is asked first; a member whose player is not found is passed over (a debug line)
    public void Share(int amount, int giver, bool everyone)
    {
        var givers = seams.PlayerIndex(party[giver]!.Player);
        for (var n = 0; n < Party.Size; n++)
        {
            var c = table[n];
            if (c.InUse == 0 || c.DeathState != 0)
            {
                continue;
            }
            var index = seams.PlayerIndex(party[n]!.Player);
            if (index != -1 && (everyone || index == givers))
            {
                book.ExperienceOwed[n] += amount;
            }
        }
    }

    /// <summary>The owed experience is given: a member in play gains it (and is told); the owed amount is cleared either way.</summary>
    // orig: AwardExp_ (monster.c); as the original behaves
    public void Award()
    {
        for (var n = 0; n < Party.Size; n++)
        {
            Award(n);
        }
    }

    /// <summary>Settle one member's share, including when a player leaves before the next frame.</summary>
    public void Award(int member)
    {
        var owed = book.ExperienceOwed[member];
        if (owed == 0)
        {
            return;
        }
        book.ExperienceOwed[member] = 0;
        if (table[member] is { InUse: not 0, DeathState: DeathStates.Alive })
        {
            party[member]!.Experience += owed;
            book.PanelStale[member] = true;
            Tell(member, owed);
        }
    }

    // orig: NetMsg_AWARDEXP_, ProcMsgAWARDEXP_ (network.c); as the original behaves: the message carries the experience, the amount and the record's
    // 16 bytes of kill counters at +0x2784 (repne movsd, F2 A5: the listing drops the prefix); this machine's member takes them back at once (the same values,
    // so only the redraw and the line change anything)
    internal void Tell(int member, int amount)
    {
        if (party[member]!.Player != book.LocalPlayer)
        {
            seams.SendAward(member, amount);
            return;
        }
        if (!seams.LocalPlayerInWorld())
        {
            return;
        }
        book.PanelStale[member] = true;
        seams.AwardLine(member, amount);
    }
}

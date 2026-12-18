using WW.Core.Creatures;
using WW.Core.Items;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the NPCs' reach (<see cref="NpcReach"/>: <c>NpcRadiusMove_</c>, <c>CheckNpcBye_</c>): single play, so every member is player 0's; a greeting
/// is <c>NPCGreet_</c>'s C# (<see cref="Scripts.NpcConversation.Greet"/>), a reply given up <c>AbortReply_</c>'s; a goodbye queues the NPC's act for a member who left. The members of <see cref="ICreatureAiSeams"/> the reach does not call
/// are not reached in the walk (the members' upkeep and a creature leaving play are composed elsewhere or not at all): they do nothing.
/// </summary>
// new: the composition of ICreatureAiSeams for NpcReach over the walk
public sealed class WalkNpcReachSeams(CreatureTable table, Func<WalkNpcTalk> talk) : ICreatureAiSeams
{
    private const short LeftAct = 1, ReplyAct = 8, ResumeAct = 10, AllGoneAct = 11;
    private const int MostActs = 16;

    /// <inheritdoc/>
    /// <remarks>Single play: every member is the local player's (0); a session: the place of the member's player (<see cref="SessionPlayers"/>).</remarks>
    public int PlayerIndex(int member) => Players?.IndexOfMember(member) ?? 0;

    /// <summary>A multiplayer session's players, set when the session starts; null in single play.</summary>
    public SessionPlayers? Players { get; set; }

    /// <inheritdoc/>
    // orig: NPCGreet_ (npc.c) seam; STAND-IN(NPCGreet_): this greeting delegates to the walk's NPC conversation.
    public void Greet(int npc, int member) => talk().Conversation.Greet(npc, member);

    /// <inheritdoc/>
    // orig: AbortReply_ (npc.c); C# (NpcMessages.AbortReply)
    public void AbortReply(int member) => talk().Messages.AbortReply(member);

    /// <inheritdoc/>
    /// <remarks><c>NetMsg_NPCBYE_</c>'s local handler: a member the NPC greeted and is not already leaving is marked as leaving (busy), and the NPC gets the act
    /// of a member leaving (1), whose handler runs or says adieu (<c>ProcMsgNPCADIOS_</c>, which unlinks it) when the NPC's acts are run. The greeting stays
    /// until then: a reply the member gives up on the way (<c>AbortReply_</c>) still finds every member in the talk.</remarks>
    // orig: ProcMsgNPCBYE_ (network.c); as the original behaves: the NPC record's +0xC4 (greeted) and +0xCA (busy) of the member; with 16 acts queued the
    // last one that is not 1, 0xB, 0xA or 8 is dropped (its text freed) to make room, none such: nothing; the new entry writes only its member (+0), its act
    // (+2) and its text (+0xA): the words between keep what the slot held
    public void SayGoodbye(int npc, int member)
    {
        var c = table[npc];
        if (c.NpcGreeted[member] == 0 || c.NpcBusyFor[member] != 0)
        {
            return;
        }
        if (c.NpcActionCount >= MostActs)
        {
            var drop = Enumerable.Range(0, c.NpcActionCount).Reverse().FirstOrDefault(i => c.NpcActions[i].Act is not (LeftAct or AllGoneAct or ResumeAct or ReplyAct), -1);
            if (drop < 0)
            {
                return;
            }
            for (var i = drop; i < c.NpcActionCount - 1; i++)
            {
                c.NpcActions[i] = c.NpcActions[i + 1];
            }
            c.NpcActionCount--;
        }
        c.NpcBusyFor[member] = 1;
        c.NpcActions[c.NpcActionCount] = c.NpcActions[c.NpcActionCount] with { By = (short)member, Act = LeftAct, Talk = null };
        c.NpcActionCount++;
    }

    /// <inheritdoc/>
    public void NetState(int mon)
    {
    }

    /// <inheritdoc/>
    public void NetCharges(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>The fight's spell rules, set by WalkWorld (Deeds.Spells); the default answers none.</remarks>
    // orig: ItemSpell_ (combat.c); C# (SpellRules.ItemSpell)
    public IItemSpellIndex ItemSpells { get; init; } = NoItemSpells.Instance;

    /// <inheritdoc/>
    public void ForgetAttacks(int mon)
    {
    }

    /// <inheritdoc/>
    public void FreeAttachments(int mon)
    {
    }

    /// <inheritdoc/>
    public void LeaveInterior(WorldObject obj)
    {
    }

    /// <inheritdoc/>
    public void LeaveTile(WorldObject obj)
    {
    }

    /// <inheritdoc/>
    public void ClearPickedTarget()
    {
    }

    /// <inheritdoc/>
    public void NetVanish(int mon)
    {
    }
}

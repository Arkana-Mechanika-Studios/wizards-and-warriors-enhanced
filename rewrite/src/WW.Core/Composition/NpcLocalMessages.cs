using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>
/// What the NPCs' network messages do on this machine (in single play every message is applied here): a member's reply locked to a question, a member's
/// answer and a spoken message's end queued as acts for the NPC's script, an NPC's goodbye, and an NPC's line put in the message queue with the id its
/// script waits for.
/// </summary>
// orig: ProcMsgRLOCK_, ProcMsgREPLY_, ProcMsgNPCMDR_, ProcMsgNPCADIOS_ (network.c); as the original behaves
// orig: DisplayLocalMsg_, DisplayResponse_ (npc.c); as the original behaves; tests: WW.FunctionTests Window11Adapters
public sealed class NpcLocalMessages(NpcTalk npc, NpcMessages messages)
{
    /// <summary>How many messages the queue holds at most, less one (<c>npcMsgIDX</c> is tested against 0x7F).</summary>
    public const int MostQueued = 0x7F;

    private const short Greeting = 1, Leaving = 0xB, Resumed = 0xA, Replied = 8;
    private const int MostActs = 16, MsPerSecond = 1000, Nobody = -1;
    private const int TalkHoldMs = 60000;                      // 0xEA60: gNpcStopTime

    /// <summary>The last message id given (<c>gMsgMDRID</c>): ids run from 1 and wrap to 1.</summary>
    // orig: _gMsgMDRID (npc.c)
    public int LastId { get => messages.Tables.Ids.Last; set => messages.Tables.Ids.Last = value; }

    /// <summary>Whether this machine's player is in the level (<c>gPlayerLoc</c> of its index is 1): single play always.</summary>
    // orig: ProcMsgNPCMDR_ (network.c); PlayerIndex_ of gLocalPlayer and _gPlayerLoc
    public bool LocalPlayerHere { get; set; } = true;

    /// <summary>The member's lexicon requests are cleared when its reply is locked (<c>ClearPCLexiReq_</c>, the lexicon's buttons): the walk's hook, or nothing.</summary>
    // orig: ClearPCLexiReq_ (d6spoke.c) seam: the lexicon's buttons
    public Action<int>? LexiconCleared { get; set; }

    /// <summary>A member's reply is locked to a question: the NPC, the answers offered, where the script resumes (kept as the reply's extra word) and the response.</summary>
    // orig: ProcMsgRLOCK_ (network.c); as the original behaves: the message's words +4 NPC, +8 member, +0xC resume, +0x10 answers, +0x14 response
    public void Lock(int npcSlot, int member, int resume, int answers, int response)
    {
        var reply = messages.Replies[member];
        reply.Waiting = 1;
        reply.Npc = unchecked((short)npcSlot);
        reply.Extra = unchecked((short)resume);
        reply.Answers = unchecked((short)answers);
        reply.Response = unchecked((short)response);
        LexiconCleared?.Invoke(member);
    }

    /// <summary>A member's answer becomes a reply act (8) for the NPC: the extra word is where the script resumes, then the answer and the response.</summary>
    // orig: ProcMsgREPLY_ (network.c); as the original behaves (its D6Err_ for a machine that does not run the rules is not reached in single play)
    public void Reply(int npcSlot, int member, int extra, int answer, int response) =>
        QueueAct(npc.Creatures[npcSlot], new NpcAction(unchecked((short)member), Replied, unchecked((short)answer))
        {
            Resume = unchecked((short)extra), Extra = unchecked((short)response),
        });

    /// <summary>
    /// A spoken message is done: when this machine's player is in the level and the message's id was awaited, a living NPC that has its record gets a resume
    /// act (10) for the member at the script's resume point.
    /// </summary>
    // orig: ProcMsgNPCMDR_ (network.c); as the original behaves: the message's words +4 NPC, +8 member, +0xC resume, +0x10 the id
    public void MessageDone(int npcSlot, int member, int resume, int id)
    {
        if (!LocalPlayerHere || !messages.ValidId(id))
        {
            return;
        }
        var c = npc.Creatures[npcSlot];
        if (c.InUse == 0 || c.DeathState >= DeathStates.Dead || c.Mind is null)
        {
            return;
        }
        QueueAct(c, new NpcAction(unchecked((short)member), Resumed, 0) { Resume = unchecked((short)resume) });
    }

    // an act goes to the end of the NPC's queue; with 16 queued, the last one that is not a greeting, a member leaving, a resume or a reply makes room (its text
    // freed), and with none such the act is lost
    // orig: ProcMsgNPCMDR_, ProcMsgREPLY_ (network.c): the same search inline twice
    private static void QueueAct(Creature c, NpcAction act)
    {
        if (c.NpcActionCount >= MostActs)
        {
            var i = c.NpcActionCount - 1;
            while (i >= 0 && c.NpcActions[i].Act is Greeting or Leaving or Resumed or Replied)
            {
                i--;
            }
            if (i < 0)
            {
                return;
            }
            c.NpcActionCount--;
            for (var j = i; j < c.NpcActionCount; j++)
            {
                c.NpcActions[j] = c.NpcActions[j + 1];
            }
        }
        c.NpcActions[c.NpcActionCount++] = act;
    }

    /// <summary>
    /// An NPC says goodbye to a member: a reply the member owes it is released, the member waits the NPC's idle time before the next greeting, it is no longer
    /// linked, and the NPC's target, when it is that member, is cleared unless the NPC is talking to it.
    /// </summary>
    // orig: ProcMsgNPCADIOS_ (network.c); as the original behaves: the message's words +4 NPC, +8 member; the record's +0xF0, +0xD0, +0xCA, +0xC4 and +0x65;
    // the creature's target (+0xF0, not +0xE8)
    public void Adios(int npcSlot, int member)
    {
        var reply = messages.Replies[member];
        if (reply.Waiting != 0 && reply.Npc == npcSlot)
        {
            messages.ReleaseReplyLock(npcSlot, member, reply.Response);
        }
        var c = npc.Creatures[npcSlot];
        var mind = c.Mind ?? throw new ScriptFault($"creature {npcSlot} says goodbye without an NPC record");
        c.NpcWait[member] = unchecked(mind.IdleSeconds * MsPerSecond);
        c.NpcBusyFor[member] = 0;
        c.NpcGreeted[member] = 0;
        if (c.Target == member && (c.Npc?.TalkingTo ?? 0) != member)
        {
            c.Target = Nobody;
        }
    }

    /// <summary>An NPC's line joins the message queue (a copy of its text) unless 127 wait already.</summary>
    // orig: DisplayLocalMsg_ (npc.c); as the original behaves: eax the text, edx the NPC, ebx the member, ecx the resume; on the stack the answers, the
    // recorded line, the id and the response
    public void Display(byte[] text, int npcSlot, int member, int resume, int answers, int line, int id, int response)
    {
        if (messages.Queue.Count >= MostQueued)
        {
            return;
        }
        messages.Queue.Add(new NpcMessage
        {
            Text = [.. text], Npc = npcSlot, Member = member, Resume = resume, Answers = answers, Line = line, Id = id, Response = response,
        });
    }

    /// <summary>
    /// One line of the running NPC's response is sent: a line the script resumes after gets a new id, which is awaited; a question is said to the steered
    /// member, a statement to the member the script talks to; the line goes to every member it concerns (in single play, once: <see cref="Display"/>); and
    /// an NPC that talks to nobody holds the game a minute (<c>gNpcStopTime</c>).
    /// </summary>
    // orig: DisplayResponse_ (npc.c); as the original behaves: eax the text, edx the NPC, ebx the resume, ecx the answers; on the stack the recorded line and
    // the response
    // orig: NetMsg_NPCMSG_ (network.c); in single play the message is applied once when the member is in the party or the NPC is linked
    // to one of its members (the loop over gPartyI and its sendFlag)
    public void Response(byte[] text, int npcSlot, int resume, int answers, int line, int response)
    {
        var id = messages.Tables.Ids.Allocate(resume, npcSlot);
        // DIVERGENCE (a session only): the original says a question to the controller's steered member (gPCaop), a branch no game ran; a session says it to
        // the member the script talks to, whose player answers it
        var member = answers > 0 && ToOwner is null ? messages.Steered : npc.Dialogue.Member;
        if (ToOwner is { } toOwner)
        {
            // A listener hears the question but cannot answer it. Leaving a second reply in that
            // window would keep it queued until someone else took the talker's slot.
            ToEachPlayer(npcSlot, member, slot => toOwner(slot, () =>
            {
                if (answers > 0 && slot != member)
                {
                    Display(text, npcSlot, member, 0, 0, line, 0, response);
                }
                else
                {
                    Display(text, npcSlot, member, resume, answers, line, id, response);
                }
            }));
        }
        else if (Concerns(npcSlot, npc.Npc, member))
        {
            Display(text, npcSlot, member, resume, answers, line, id, response);
        }
        if (npc.Npc != Nobody && npc.Creatures[npc.Npc].Mind is not null && (npc.Creatures[npc.Npc].Npc?.TalkingTo ?? 0) == Nobody)
        {
            npc.StopTime = TalkHoldMs;
        }
    }

    /// <summary>
    /// A multiplayer session runs a message at a member's owner's machine (<see cref="WalkWorld.AtOwner"/>: that player's front in place); null in single
    /// play, where every message is applied here.
    /// </summary>
    public Action<int, Action>? ToOwner { get; set; }

    // NetMsg_NPCMSG_'s loop in a network game: each member of the party that is the one addressed or (the speaker given) is linked to the running NPC; the
    // message goes once to each such member's player (sendFlag by PlayerIndex_), applied by that player's machine (ProcMsgNPCMSG_ -> DisplayLocalMsg_)
    // orig: NetMsg_NPCMSG_ (network.c); its loop over gPartyI
    private void ToEachPlayer(int npcSlot, int member, Action<int> deliver)
    {
        var sent = new HashSet<int>();
        foreach (var slot in npc.PartyOrder)
        {
            var linked = npcSlot != Nobody && npc.Creatures[npc.Npc] is { InUse: not 0, Mind: not null } c && c.NpcGreeted[slot] != 0;
            if ((slot == member || linked) && sent.Add(npc.Record(slot).Player))
            {
                deliver(slot);
            }
        }
    }

    // NetMsg_NPCMSG_'s test in single play: some member of the party is the one addressed, or (the speaker given) is linked to the running NPC
    // C: the -1 test reads the NPC argument, the creature tested is the running NPC's (_NPCI); ResponseMsg_ passes the same
    private bool Concerns(int npcSlot, int running, int member)
    {
        foreach (var slot in npc.PartyOrder)
        {
            if (slot == member)
            {
                return true;
            }
            if (npcSlot != Nobody && npc.Creatures[running] is { InUse: not 0, Mind: not null } c && c.NpcGreeted[slot] != 0)
            {
                return true;
            }
        }
        return false;
    }
}

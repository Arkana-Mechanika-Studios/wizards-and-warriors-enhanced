using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.Scripts;

/// <summary>One message an NPC's script has queued for the dialog window.</summary>
// orig: _npcMsg, _npcMsgNPCIDX, _npcMsgNPCMDR, _npcMsgPCNUM, _npcMsgNPCQA (npc.c)
// orig: _npcMsgMSGNUM, _npcMsgRSPNUM, _npcMsgMSGID (npc.c); eight arrays the original keeps side by side
public sealed class NpcMessage
{
    /// <summary>The text (<c>npcMsg</c>), freed when the message goes.</summary>
    public byte[]? Text;
    /// <summary>The speaking NPC's creature slot (<c>npcMsgNPCIDX</c>), -1 none: a member's own line.</summary>
    public int Npc = -1;
    /// <summary>Where the NPC's script resumes when the message is done (<c>npcMsgNPCMDR</c>), 0 nowhere.</summary>
    public int Resume;
    /// <summary>The member it is said to (<c>npcMsgPCNUM</c>), -1 none.</summary>
    public int Member = -1;
    /// <summary>How many answers it offers (<c>npcMsgNPCQA</c>), 0 a statement.</summary>
    public int Answers;
    /// <summary>The recorded line (<c>npcMsgMSGNUM</c>), -1 none.</summary>
    public int Line = -1;
    /// <summary>The response it belongs to (<c>npcMsgRSPNUM</c>).</summary>
    public int Response;
    /// <summary>Its id among the messages awaited (<c>npcMsgMSGID</c>), 0 none.</summary>
    public int Id;
    /// <summary>
    /// The byte after the text's zero in its block (strlen + 2 bytes, which the save writes whole): a line queued never sets it (0 here), a line read from a
    /// segment has the file's.
    /// </summary>
    // orig: DisplayLocalMsg_ (npc.c), SegRead_NPCMSGQueue_ (segwrite.c); D6malloc_ of strlen + 2
    public byte TextTail;

    /// <summary>The message takes another's values (its text the same bytes).</summary>
    // orig: MoveNPCMSG_ (npc.c); the eight tables' entries copied
    public void CopyFrom(NpcMessage other)
    {
        Text = other.Text;
        TextTail = other.TextTail;
        Npc = other.Npc;
        Resume = other.Resume;
        Member = other.Member;
        Answers = other.Answers;
        Line = other.Line;
        Response = other.Response;
        Id = other.Id;
    }

    /// <summary>A copy of the message.</summary>
    public NpcMessage Copy()
    {
        var copy = new NpcMessage();
        copy.CopyFrom(this);
        return copy;
    }
}

/// <summary>
/// A member's pending reply to an NPC (12 bytes a member). Its first two words are the fight's too (<see cref="Fight.KillBook.ReplyOpen"/>,
/// <see cref="Fight.KillBook.ReplyFrom"/>: an NPC that leaves everyone clears them), so they are views of the arrays the lock is given: one state.
/// </summary>
// orig: _PCReply (d6glob.c); the words at +0, +2, +4, +6 and +8
// the recording test's alias check found the two copies of +0 and +2 (the NPC lock beside KillBook)
public sealed class ReplyLock(short[] waiting, short[] npc, int member)
{
    /// <summary>A lock with words of its own (a test's).</summary>
    public ReplyLock() : this(new short[1], new short[1], 0)
    {
    }

    /// <summary>A reply is awaited (+0).</summary>
    public short Waiting { get => waiting[member]; set => waiting[member] = value; }
    /// <summary>The NPC that asked (+2).</summary>
    public short Npc { get => npc[member]; set => npc[member] = value; }
    /// <summary>How many answers were offered (+4).</summary>
    public short Answers;
    /// <summary>The word sent with the reply (+6; meaning UNCERTAIN).</summary>
    public short Extra;
    /// <summary>The response asked (+8).</summary>
    public short Response;
}

/// <summary>
/// The NPCs' messages on their way to the dialog window: the queue (the first is the one being spoken), which message may be spoken now, what starting and
/// ending one does, the reply a question locks a member into, and the ids of the messages a script waits for.
/// </summary>
// orig: NpcMsgTime_, MoveNPCMSG_, PopNPCMSG_, PurgeNpcMsgQueue_, CheckNpcMsgQueue_ (npc.c)
// orig: NpcMsgStartDialog_, NpcMsgTerminate_, NpcMsgTalker_, NpcOKToTalk_ (npc.c)
// orig: AddMSGID_, ValidMSGID_, PurgeMSGID_, ReleaseReplyLock_, NPCOpReply_
// orig: AbortReply_ (npc.c)
// as the original behaves; tests: WW.FunctionTests Scripts2AdaptersN
public sealed partial class NpcMessages(NpcTalk npc, INpcTalkSeams seams, short[]? replyWaiting = null, short[]? replyNpc = null)
{
    /// <summary>How many message ids can be awaited at once.</summary>
    public const int IdCount = 256;

    /// <summary>The dialog window's timer while it waits for a reply, and the value that ends its message.</summary>
    public const int WaitsForReply = 10000000, EndNow = -1;

    private const int MsPerLetter = 50, MsLeast = 1000;
    private const int Nobody = -1;
    private const ushort Talking = 8, Answering = 9;
    private const float DangerReach = 5120f;                           // 0x45A00000
    private const int NotAThreat = CreatureFlags.Pacifist | CreatureFlags.Gone | CreatureFlags.Fleeing | CreatureFlags.Untargetable | CreatureFlags.VanishStarted;

    /// <summary>The message globals this machine uses: the program's one set, shared with the guildmasters' talk and the levels before.</summary>
    public MessageTables Tables { get; set; } = new();

    /// <summary>The queue (<c>npcMsg</c> and its seven companions, <c>npcMsgIDX</c> entries).</summary>
    // orig: _npcMsgIDX (npc.c)
    public NpcMessageQueue Queue => Tables.Queue;

    /// <summary>The first message is being spoken (<c>gNpcMsgDialogFlag</c>).</summary>
    // orig: _gNpcMsgDialogFlag (npc.c)
    public bool Speaking { get; set; }

    /// <summary>The ids of the messages awaited (<c>gMsgID</c>), 0 a free place, and each one's NPC (<c>gMsgIDNPC</c>).</summary>
    // orig: _gMsgID, _gMsgIDNPC (npc.c)
    public int[] Ids => Tables.Ids.Ids;

    /// <inheritdoc cref="Ids"/>
    public int[] IdNpcs => Tables.Ids.Speakers;

    /// <summary>
    /// Each member's pending reply (<c>PCReply</c>); its first two words are the constructor's replyWaiting and replyNpc when given (the
    /// fight's <see cref="Fight.KillBook.ReplyOpen"/> and <see cref="Fight.KillBook.ReplyFrom"/>), else words of its own.
    /// </summary>
    public ReplyLock[] Replies { get; } = Locks(replyWaiting ?? new short[Party.Size], replyNpc ?? new short[Party.Size]);

    private static ReplyLock[] Locks(short[] waiting, short[] npc) => [.. Enumerable.Range(0, Party.Size).Select(m => new ReplyLock(waiting, npc, m))];

    /// <summary>The member the player steers (<c>gPCaop</c>).</summary>
    // orig: _gPCaop (d6glob.c), _gLocalPlayer (globals.c)
    public int Steered { get; set; }

    /// <summary>This machine's player (<c>gLocalPlayer</c>).</summary>
    public int LocalPlayer { get; set; }

    /// <summary>How long a text stays in the dialog window: 50 ms a letter and a second.</summary>
    // orig: NpcMsgTime_ (npc.c); as the original behaves
    public static int Time(byte[]? text) => (text?.Length ?? 0) * MsPerLetter + MsLeast;

    /// <summary>Message <paramref name="index"/> leaves the queue; the ones after it move up.</summary>
    // orig: PopNPCMSG_, MoveNPCMSG_ (npc.c); as the original behaves
    // C: the count is lowered even when it is 0 (NpcMsgTerminate_ then sets it back to 0): here an empty queue stays empty
    public void Pop(int index)
    {
        if (index < Queue.Count)
        {
            Queue.RemoveAt(index);
        }
    }

    /// <summary>
    /// The NPC's messages to a member (-1: to anyone) are dropped, and the members' replies locked to that NPC released. The message being spoken is not
    /// dropped: it loses its resume point and the dialog window is told to end it.
    /// </summary>
    // orig: PurgeNpcMsgQueue_ (npc.c); as the original behaves
    public void Purge(int npcSlot, int member)
    {
        if (member == Nobody)
        {
            foreach (var slot in npc.PartyOrder)
            {
                ReleaseIfLockedTo(npcSlot, slot);
            }
        }
        else
        {
            ReleaseIfLockedTo(npcSlot, member);
        }
        for (var i = 0; i < Queue.Count;)
        {
            var m = Queue[i];
            if (m.Npc != npcSlot || (member != Nobody && m.Member != member))
            {
                i++;
                continue;
            }
            if (m.Resume != 0 && m.Id != 0)
            {
                ValidId(m.Id);
            }
            if (i == 0 && Speaking)
            {
                m.Resume = 0;
                seams.DialogTimer = EndNow;
                i++;
            }
            else
            {
                Pop(i);
            }
        }
    }

    private void ReleaseIfLockedTo(int npcSlot, int member)
    {
        var reply = Replies[member];
        if (reply.Waiting != 0 && reply.Npc == npcSlot)
        {
            ReleaseReplyLock(npcSlot, member, reply.Response);
        }
    }

    /// <summary>
    /// When nothing is being spoken, the first queued message that may be spoken now moves to the front and goes to the dialog window. A message of an NPC
    /// without a record is dropped; one that must wait is passed over.
    /// </summary>
    // orig: CheckNpcMsgQueue_ (npc.c); as the original behaves
    // C: a message may be spoken when it has no NPC; or when the steered member is linked to the NPC and the message is no question, or is the one it is
    // said to, and then, for an NPC that checks its surroundings (+0xE bit 8), when NpcOKToTalk_ agrees
    public void Check()
    {
        if (Queue.Count <= 0 || Speaking)
        {
            return;
        }
        for (var i = 0; i < Queue.Count;)
        {
            var m = Queue[i];
            if (m.Npc != Nobody && npc.Creatures[m.Npc].Mind is null)
            {
                Pop(i);
                continue;
            }
            if (m.Npc != Nobody && !MayBeSpoken(m))
            {
                i++;
                continue;
            }
            Queue.MoveToFront(i);
            seams.Speak(m.Text);
            Speaking = true;
            return;
        }
    }

    private bool MayBeSpoken(NpcMessage m)
    {
        var c = npc.Creatures[m.Npc];
        var forSteered = (c.NpcGreeted[Steered] != 0 && m.Answers == 0) || Steered == m.Member;
        return forSteered && ((c.AiFlags & CreatureFlags.ChecksSurroundings) == 0 || OkToTalk(m.Npc, m.Member));
    }

    /// <summary>
    /// Whether an NPC may talk to a member now: some living member it talks to (that member, or one linked to it) must be there, none of them doing anything
    /// but standing or walking, and no creature that acts against one of them within 5,120 units and in view.
    /// </summary>
    // orig: NpcOKToTalk_ (npc.c); as the original behaves
    // C: the distance is compared as the float's bits (signed: a negative length is near); the threats are the creatures beyond the party that are in play,
    // alive, not frozen, gone, fleeing, vanishing or untargetable, attending someone if they are NPCs, and busy with a member (not held, talking or idle)
    public bool OkToTalk(int npcSlot, int member)
    {
        if (npc.Creatures[npcSlot].Mind is null)
        {
            return false;
        }
        var linked = npc.Creatures[npcSlot].NpcGreeted;
        var anyone = false;
        foreach (var slot in npc.PartyOrder)
        {
            var p = npc.Creatures[slot];
            if (p.InUse == 0 || p.DeathState != 0 || (slot != member && linked[slot] == 0))
            {
                continue;
            }
            if (p.Action is not (CreatureAction.Walking or CreatureAction.Ready))
            {
                return false;
            }
            anyone = true;
        }
        if (!anyone)
        {
            return false;
        }
        for (var slot = Party.Size; slot < npc.Creatures.Count; slot++)
        {
            var c = npc.Creatures[slot];
            if (c.InUse == 0 || c.DeathState != 0 || (c.AiFlags & NotAThreat) != 0 || (c.Mind is not null && (c.Npc?.TalkingTo ?? 0) == Nobody))
            {
                continue;
            }
            if (c.Action is CreatureAction.Held or Talking or Answering or 0xFFFF || (c.Action == CreatureAction.Ready && c.PhaseClock == 0))
            {
                continue;
            }
            var target = c.Target;
            if (target is < 0 or >= Party.Size || npc.Creatures[target].InUse == 0 || (target != member && linked[target] == 0))
            {
                continue;
            }
            if (!X87.BitsBelow(PartyOrders.Distance(c.Position, npc.Creatures[target].Position), DangerReach))
            {
                continue;
            }
            if (!seams.ViewBlocked(slot, target))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Who speaks the first message: the member, when it has no NPC or no recorded line and a member; else the NPC.</summary>
    // orig: NpcMsgTalker_ (npc.c); as the original behaves; an index other than 0 is fatal (D6Err_ "NpcMsgTalker Message INDEX != 0")
    public int Talker(int index)
    {
        var m = First(index, "NpcMsgTalker Message INDEX != 0");
        return (m.Npc < 0 || m.Line == -1) && m.Member is >= 0 and < Party.Size ? m.Member : m.Npc;
    }

    /// <summary>
    /// The dialog window starts the first message: its line plays or is timed, its keywords are added, the NPC's talking animation starts, the journal takes
    /// it, and a question locks the member's reply. The answer is how long it is shown: the text's time, 10,000,000 for a question, -1 for a member's own
    /// line or a message whose NPC is gone.
    /// </summary>
    // orig: NpcMsgStartDialog_ (npc.c); as the original behaves; an index other than 0 is fatal
    public int StartDialog(int index)
    {
        var m = First(index, "NpcMsgStartDialog Message INDEX != 0");
        var speaker = m.Npc;
        if (speaker != Nobody && (npc.Creatures[speaker].InUse == 0 || npc.Creatures[speaker].Mind is null))
        {
            return -1;
        }
        Speaking = true;
        if (speaker != Nobody && m.Line != -1)
        {
            seams.PlayLine(speaker, m.Line);
        }
        else if (m.Member is >= 0 and < Party.Size)
        {
            seams.TimeMemberLine(m.Member);
        }
        seams.AddKeys(m.Text, speaker, m.Member);
        var time = speaker != Nobody || m.Member == Nobody ? Time(m.Text) : -1;
        if (speaker != Nobody && m.Line != -1)
        {
            seams.TalkAnimation(speaker, true);
        }
        if (speaker != Nobody && m.Member != Nobody)
        {
            seams.JournalEntry(speaker, m.Member, m.Line, m.Text);
        }
        if (speaker != Nobody && m.Answers != 0)
        {
            seams.LockReply(speaker, m.Member, m.Resume, m.Answers, m.Response);
            time = WaitsForReply;
            if (m.Resume != 0 && m.Id != 0)
            {
                ValidId(m.Id);
            }
            m.Resume = 0;
        }
        return time;
    }

    /// <summary>
    /// The dialog window ends the first message: the talking animation ends, a statement with a resume point resumes the NPC's script (for the member it was
    /// said to when that is this machine's, else for a linked member of this machine's), and the message leaves the queue.
    /// </summary>
    // orig: NpcMsgTerminate_ (npc.c); as the original behaves; an index other than 0 is fatal
    public void Terminate(int index)
    {
        if (index != 0)
        {
            throw new ScriptFault("NpcMsgTerminate Message INDEX != 0");
        }
        Speaking = false;
        if (Queue.Count <= 0)
        {
            return;
        }
        var m = Queue[0];
        if (m.Npc != Nobody && npc.Creatures[m.Npc] is { InUse: not 0, Mind: not null } speaker)
        {
            if (m.Line != -1)
            {
                seams.TalkAnimation(m.Npc, false);
            }
            if (m.Resume != 0 && m.Answers == 0)
            {
                var member = npc.Record(m.Member).Player == LocalPlayer || TalkerStays(speaker, m.Member) ? m.Member : LocalListener(speaker);   // DIVERGENCE: D48
                if (member != Nobody)
                {
                    seams.MessageDone(m.Npc, member, m.Resume, m.Id);
                }
            }
        }
        Pop(0);
    }

    // the first member of the party's order that is this machine's and linked to the NPC, -1 none
    private int LocalListener(Physics.Creature speaker)
    {
        foreach (var slot in npc.PartyOrder)
        {
            if (npc.Record(slot).Player == LocalPlayer && speaker.NpcGreeted[slot] != 0)
            {
                return slot;
            }
        }
        return Nobody;
    }

    private NpcMessage First(int index, string fault) => index != 0 ? throw new ScriptFault(fault) : Queue[0];

    /// <summary>A message id is awaited for an NPC: it takes the first free place; with none free it is not kept.</summary>
    // orig: AddMSGID_ (npc.c); as the original behaves
    public void AddId(int id, int npcSlot) => Tables.Ids.Add(id, npcSlot);

    /// <summary>Whether a message id is awaited; it is no longer awaited afterwards. Id 0 never is.</summary>
    // orig: ValidMSGID_ (npc.c); as the original behaves
    public bool ValidId(int id) => Tables.Ids.Take(id);

    /// <summary>No message id is awaited any more.</summary>
    // orig: PurgeMSGID_ (npc.c); as the original behaves
    public void PurgeIds() => Array.Clear(Ids);

    /// <summary>
    /// A member's reply is no longer awaited. For a member of this machine's the lexicon is drawn again, and the dialog window, when it is waiting on exactly
    /// this question (the NPC, the member and the response of the message being spoken), is told to end it.
    /// </summary>
    // orig: ReleaseReplyLock_ (npc.c); as the original behaves
    public void ReleaseReplyLock(int npcSlot, int member, int response)
    {
        Replies[member].Waiting = 0;
        if (npc.Record(member).Player != LocalPlayer)
        {
            return;
        }
        seams.LexiconChanged();
        if (Speaking && seams.DialogTimer == WaitsForReply && Queue.Count > 0 && Queue[0] is { Answers: not 0 } m && m.Npc == npcSlot && m.Member == member
            && m.Response == response)
        {
            seams.DialogTimer = EndNow;
        }
    }

    /// <summary>A member answers an NPC's question: the answer (the last one for an answer out of range) is sent while the reply is awaited, and the lock released.</summary>
    // orig: NPCOpReply_ (npc.c); as the original behaves
    public void OpReply(int npcSlot, int member, int extra, int answer, int response)
    {
        var reply = Replies[member];
        if (reply.Waiting != 0)
        {
            if (answer < 0 || answer >= reply.Answers)
            {
                answer = reply.Answers - 1;
            }
            seams.Reply(npcSlot, member, extra, answer, response);
        }
        ReleaseReplyLock(npcSlot, member, response);
    }

    /// <summary>A member's pending reply is given up: answered with the last answer.</summary>
    // orig: AbortReply_ (npc.c); as the original behaves
    public void AbortReply(int member)
    {
        var reply = Replies[member];
        OpReply(reply.Npc, member, reply.Extra, reply.Answers - 1, reply.Response);
    }
}

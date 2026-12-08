namespace WW.Core.Scripts;

/// <summary>
/// What the NPCs' talk reaches outside its rules: the dialog window and its timer, speech and the talking animation, the journal, the view between two
/// creatures, and the network's sends.
/// </summary>
// new: the outside calls of npc.c's message queue, reply locks, ProcessNPCTalk_, NPCTalkFromPC_, NPCGreet_, NpcOKToTalk_ and NpcUpdate_
public interface INpcTalkSeams
{
    // ---- the dialog window ----

    /// <summary>The dialog window's time left for its first message: 10,000,000 while it waits for a reply, -1 to end it now.</summary>
    // orig: _gDialogQueueTimer (dialog.c); C# (DialogQueue.Timer, the walk's)
    int DialogTimer { get; set; }

    /// <summary>The first queued message goes to the dialog window.</summary>
    // orig: QueueDialogMsgNPC_ (dialog.c) seam: the dialog window (called with the text and 0)
    void Speak(byte[]? text);

    /// <summary>The member's line as the dialog window shows it: the text follows the member's name.</summary>
    // orig: DisplayResponse_ (npc.c), SetDialogStringColor_ (dialog.c), MyName_ (combat.c) seam: the dialog window
    void MemberSays(int npc, int member, byte[] text);

    /// <summary>The lexicon's buttons are drawn again.</summary>
    // orig: _gLexiClear (d6spoke.c) set to 1
    void LexiconChanged();

    // ---- speech, animation, the journal ----

    /// <summary>The NPC's recorded line plays.</summary>
    // orig: PlayPCTalk_ (soundefx.c) seam: speech (called with volume 0x43)
    void PlayLine(int npc, int line);

    /// <summary>A member's line has no recording: its talk bit is set to "time it" (0xFF).</summary>
    // orig: _gTalkBit (soundefx.c)
    void TimeMemberLine(int member);

    /// <summary>The keywords in a message's text are added to the member's lexicon.</summary>
    // orig: NpcMsgAddKeys_ (npc.c) seam: the lexicon's buttons (called with -1 as its last argument)
    void AddKeys(byte[]? text, int npc, int member);

    /// <summary>The NPC's talking animation starts or ends.</summary>
    // orig: NpcTalkAnim_, NpcTalkAnimEnd_ (npc.c) seams: animation
    void TalkAnimation(int npc, bool start);

    /// <summary>The message being spoken is written into the journal: the NPC's creature slot, the member, the line's number (-1 none), the text.</summary>
    // orig: MakeNPCJournalEntry_ (npc.c) seam: the journal (it reads npcMsgNPCIDX, npcMsgPCNUM, npcMsgMSGNUM, npcMsg)
    void JournalEntry(int npc, int member, int line, byte[]? text);

    // ---- the world ----

    /// <summary>Whether something stands in the view between two creatures' collision bases.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit); the answer's bits 0xC
    bool ViewBlocked(int from, int to);

    /// <summary>Sets a creature's target.</summary>
    // orig: Monster_SetTarget_ (monster.c); C# (CreatureDecisions)
    void SetTarget(int creature, int target);

    /// <summary>An NPC leaves every member: its messages are dropped, each member that waited on it or was linked to it is told goodbye, and it is alone.</summary>
    // orig: NpcLeaveAll_ (npc.c); C# (KillBookkeeping.NpcLeavesAll)
    void LeaveAll(int npc);

    /// <summary>The creature starts to vanish.</summary>
    // orig: MonsterVanish_ (monster.c); C# (CreatureTurn.Vanish)
    void Vanish(int creature);

    // ---- the network ----

    /// <summary>A reply is asked of a member: the other players are told the lock.</summary>
    // orig: NetMsg_RLOCK_ (network.c) seam (eax NPC, edx member, ebx resume, ecx answers, a stack word: the response)
    void LockReply(int npc, int member, int resume, int answers, int response);

    /// <summary>A member's reply is sent.</summary>
    // orig: NetMsg_REPLY_ (network.c) seam (eax NPC, edx member, ebx the lock's extra word, ecx the answer, a stack word: the response)
    void Reply(int npc, int member, int extra, int answer, int response);

    /// <summary>A spoken message is done: the NPC's script resumes for the member.</summary>
    // orig: NetMsg_NPCMDR_ (network.c) seam (eax NPC, edx member, ebx resume, ecx the message's id)
    void MessageDone(int npc, int member, int resume, int id);

    /// <summary>A keyword the member said is told to the others.</summary>
    // orig: _addKey (npc.c), NetMsg_ADDKEY_ (network.c) seam (eax NPC, edx member, ebx 1)
    void TellKey(int npc, int member, int key);

    /// <summary>The other players are told a member's quest flag.</summary>
    // orig: NetMsg_PCQFLAG_ (network.c) seam
    void TellQuestFlag(int member, int flag);

    /// <summary>The NPC says goodbye to a member.</summary>
    // orig: NetMsg_NPCADIOS_ (network.c) seam: the talk
    void Adios(int npc, int member);
}

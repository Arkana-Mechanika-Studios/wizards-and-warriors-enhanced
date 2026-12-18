using WW.Core.Creatures;
using WW.Core.Scripts;
using WW.Core.Speech;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to what the NPCs' talk reaches outside its rules: the NPCs' lines go to the dialog window's queue as NPC messages
/// (<c>QueueDialogMsgNPC_</c>), whose timer is the queue's; the network's messages are applied here as single play does (<see cref="NpcLocalMessages"/>); the
/// view between two creatures is the level's straight line; a lonely NPC's leaving is the fight's <c>NpcLeaveAll_</c>; speech is the speech queue's and the
/// talking gestures are the ported ones; a message's keywords go to the lexicon, and its entry to the journal.
/// </summary>
// new: the composition of INpcTalkSeams over the walk
public sealed class WalkNpcTalkSeams(WalkNpcTalk talk) : INpcTalkSeams
{
    // orig: NpcOKToTalk_ (npc.c); its test of CameraHit_'s answer
    private const int ViewFlags = 0xC;

    /// <summary>The dialog window (the walk's messages), or null where the game's texts are missing: then nothing is shown and a line is done at once.</summary>
    public WalkMessages? Dialog { get; set; }

    /// <summary>The speech queue (the talk bits), or null: no line is spoken.</summary>
    public SpeechQueue? Speech { get; set; }

    /// <summary>The NPCs' talking gestures, or null: none.</summary>
    public TalkGestures? Gestures { get; set; }

    /// <summary>Sets a creature's target (<c>Monster_SetTarget_</c>'s C#: CreatureDecisions.SetTarget).</summary>
    public Action<int, int, int>? Target { get; set; }

    /// <summary>The straight line between two creatures' collision bases: its flags (<c>CameraHit_</c>'s C#).</summary>
    public Func<int, int, int>? ViewLine { get; set; }

    /// <summary>An NPC leaves every member (<c>NpcLeaveAll_</c>'s C#: KillBookkeeping.NpcLeavesAll, through the walk).</summary>
    public Action<int>? LeaveAllRule { get; set; }

    /// <summary>The creature starts to vanish, or the callback is null. The rule is set by WalkWorld (CreatureTurn.Vanish runs the fade).</summary>
    public Action<int>? VanishRule { get; set; }

    // ---- the dialog window ----

    /// <inheritdoc/>
    // orig: _gDialogQueueTimer (dialog.c); C# (DialogQueue.Timer)
    public int DialogTimer
    {
        get => Dialog?.Queue.Timer ?? 0;
        set
        {
            if (Dialog is { } d)
            {
                d.Queue.Timer = value;
            }
        }
    }

    /// <inheritdoc/>
    // orig: QueueDialogMsgNPC_ (dialog.c); with the number 0, C# (DialogQueue.QueueNpc). Without the dialog window the message ends at once
    // (STAND-IN(-): immediate completion), so its script resumes
    public void Speak(byte[]? text)
    {
        talk.Said++;
        talk.Lines.Add(text is null ? "" : Latin1(text));
        if (Dialog is { } d)
        {
            d.NpcLine(text);
            return;
        }
        talk.Messages.StartDialog(0);
        talk.Messages.Terminate(0);
    }

    /// <inheritdoc/>
    /// <remarks>The line, its name in the member's colour, is the running NPC's response with no answers, as the NPC's own lines are.</remarks>
    // orig: NPCTalkFromPC_ (npc.c): DisplayResponse_(line, _NPCI, 0, 0, -1, 0); C# (NpcLocalMessages.Response)
    public void MemberSays(int npc, int member, byte[] text)
    {
        talk.Lines.Add($"{talk.Name(member)}: {Latin1(text)}");
        talk.Local.Response(NpcReplyText.Said(System.Text.Encoding.Latin1.GetBytes(talk.Name(member)), text), npc, 0, 0, NoLine, 0);
    }

    private const int NoLine = -1;

    /// <inheritdoc/>
    /// <remarks>The interface rebuilds the lexicon buttons when asked (WorldInterface.ProcessLexicon_).</remarks>
    public void LexiconChanged()
    {
    }

    // ---- speech, animation, the journal ----

    /// <inheritdoc/>
    // orig: PlayPCTalk_ (soundefx.c); C# (SpeechQueue.Queue), an NPC's line (kind 'C')
    public void PlayLine(int npc, int line) => Speech?.Queue(npc, (short)line, SpeechQueue.Npc);

    /// <inheritdoc/>
    // orig: _gTalkBit (soundefx.c); 0xFF, time it; C# (SpeechQueue.TimeIt)
    public void TimeMemberLine(int member) => Speech?.TimeIt(member);

    /// <summary>The lexicon's rule for the keywords a message teaches (MemberLexicon.AddKeys); null leaves them untaught.</summary>
    public Action<byte[]?, int, int>? KeysHeard { get; set; }

    /// <inheritdoc/>
    // orig: NpcMsgAddKeys_ (npc.c); C# (MemberLexicon.AddKeys)
    public void AddKeys(byte[]? text, int npc, int member) => KeysHeard?.Invoke(text, npc, member);

    /// <inheritdoc/>
    // orig: NpcTalkAnim_, NpcTalkAnimEnd_ (npc.c); C# (TalkGestures), the start's with its argument 1
    public void TalkAnimation(int npc, bool start)
    {
        if (start)
        {
            Gestures?.Talk(npc, start: true);
        }
        else
        {
            Gestures?.End(npc);
        }
    }

    /// <summary>The journal's entry of an NPC's message (<c>MakeNPCJournalEntry_</c>'s C#, through the walk), or null: none.</summary>
    public Action<int, int, int, byte[]?>? Journal { get; set; }

    /// <inheritdoc/>
    // orig: MakeNPCJournalEntry_ (npc.c); C# (JournalEntries.NpcEntry, through the walk)
    public void JournalEntry(int npc, int member, int line, byte[]? text) => Journal?.Invoke(npc, member, line, text);

    // ---- the world ----

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit through WalkCreatureSeams.LevelLine), its bits 0xC. UNCERTAIN: the call's slide flag and hull
    // are taken as the missiles' (sliding, hull 0); without the line nothing blocks the view
    public bool ViewBlocked(int from, int to) => ViewLine is { } line && (line(from, to) & ViewFlags) != 0;

    /// <inheritdoc/>
    // orig: Monster_SetTarget_ (monster.c); C# (CreatureDecisions.SetTarget). UNCERTAIN: the flag is ebx, 1 as SetNPCMode_'s call before leaves it
    public void SetTarget(int creature, int target) => Target?.Invoke(creature, target, 1);

    /// <inheritdoc/>
    // orig: NpcLeaveAll_ (npc.c); C# (KillBookkeeping.NpcLeavesAll)
    public void LeaveAll(int npc) => LeaveAllRule?.Invoke(npc);

    /// <inheritdoc/>
    /// <remarks><c>MonsterVanish_</c> when the walk gives none: the caller's vanishing flag stands.</remarks>
    public void Vanish(int creature) => VanishRule?.Invoke(creature);

    // ---- the network: single play applies each message here ----

    /// <inheritdoc/>
    // orig: NetMsg_RLOCK_ (network.c): ProcMsgRLOCK_'s C# (NpcLocalMessages.Lock); the interface draws the reply buttons (ClassicInterface.cs:78).
    // Their string numbers are the REPLY words before the resume point, starting with the response.
    public void LockReply(int npc, int member, int resume, int answers, int response)
    {
        talk.Local.Lock(npc, member, resume, answers, response);
        var mind = talk.Npc.Creatures[npc].Mind;
        var code = mind?.Script.Code ?? [];
        var texts = new string[answers > 0 ? answers : 0];
        for (var i = 0; i < texts.Length; i++)
        {
            var at = resume - 2 * (answers - i);
            var number = at >= 0 && at + 1 < code.Length ? (short)(code[at] | code[at + 1] << 8) : response + i;
            texts[i] = mind is not null && number >= 0 && number < mind.Script.Strings.Count ? Latin1(mind.Script.Strings[number]) : $"(answer {i + 1})";
        }
        talk.Asked[member] = new NpcReplies(npc, member, resume, response, texts);
    }

    /// <inheritdoc/>
    // orig: NetMsg_REPLY_ (network.c): ProcMsgREPLY_'s C# (NpcLocalMessages.Reply)
    public void Reply(int npc, int member, int extra, int answer, int response) => talk.Local.Reply(npc, member, extra, answer, response);

    /// <inheritdoc/>
    // orig: NetMsg_NPCMDR_ (network.c): ProcMsgNPCMDR_'s C# (NpcLocalMessages.MessageDone)
    public void MessageDone(int npc, int member, int resume, int id) => talk.Local.MessageDone(npc, member, resume, id);

    /// <inheritdoc/>
    /// <remarks>Single play: nobody to tell.</remarks>
    public void TellKey(int npc, int member, int key)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: nobody to tell.</remarks>
    public void TellQuestFlag(int member, int flag)
    {
    }

    /// <inheritdoc/>
    // orig: NetMsg_NPCADIOS_ (network.c): ProcMsgNPCADIOS_'s C# (NpcLocalMessages.Adios)
    // C: applied here, then sent to the member's player when it is another's; on one host the owner's machine applies it once (the reply's release
    // C: and its dialog window's end are that machine's)
    public void Adios(int npc, int member) => (talk.Local.ToOwner ?? ((_, act) => act()))(member, () => talk.Local.Adios(npc, member));

    internal static string Latin1(byte[] text)
    {
        var end = Array.IndexOf(text, (byte)0);
        return System.Text.Encoding.Latin1.GetString(text, 0, end < 0 ? text.Length : end);
    }
}

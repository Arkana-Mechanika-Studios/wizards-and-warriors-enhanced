using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Scripts;

/// <summary>The lexicon: the keywords a member can say to any NPC, each with a type byte.</summary>
// orig: _keyBuff, _gLexiconKeyX (npc.c); LoadLexiKeys_ reads it from NPCDATA.PAK's first slot (a count, then 5 bytes a
// key: the text's offset and a type)
public sealed class Lexicon(IReadOnlyList<byte[]> keys, IReadOnlyList<byte> types)
{
    /// <summary>No keywords.</summary>
    public static Lexicon Empty { get; } = new([], []);

    /// <summary>How many keywords there are (<c>gLexiconKeyX</c>).</summary>
    public int Count => keys.Count;

    /// <summary>A keyword's text, without its terminating zero.</summary>
    public byte[] Key(int index) => keys[index];

    /// <summary>A keyword's type.</summary>
    // orig: KeyType_ (npc.c); as the original behaves
    public byte Type(int index) => types[index];

    /// <summary>The keyword a text is, case aside, or -1.</summary>
    // orig: FindKey_ (npc.c); as the original behaves; _stricmp_ compares with the letters A to Z lowered
    // orig: GMFindKey_ (guild.c); the same search over the guild pak
    public int Find(ReadOnlySpan<byte> text)
    {
        for (var i = 0; i < keys.Count; i++)
        {
            if (SameIgnoringCase(keys[i], text))
            {
                return i;
            }
        }
        return -1;
    }

    private static bool SameIgnoringCase(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (var i = 0; i < a.Length; i++)
        {
            if (Lower(a[i]) != Lower(b[i]))
            {
                return false;
            }
        }
        return true;
    }

    private static byte Lower(byte c) => c is >= (byte)'A' and <= (byte)'Z' ? (byte)(c + 0x20) : c;
}

/// <summary>
/// The talk around the NPCs' machine: a member's talk act answered by the script's talk handler, the greeting that queues a script's first run and links
/// the member's group, the waits a leaving member drops or hands on, and the frame's run of every NPC in play with what follows it (members seen off, an
/// NPC left alone, one that leaves and vanishes).
/// </summary>
// orig: ProcessNPCTalk_, NPCTalkFromPC_, NPCPriorTalk_, NPCGreet_, SetPCLinks_ (npc.c)
// orig: KillLocalQEvents_, PurgeNpcLocQ_, NpcUpdate_ (npc.c); as the original behaves; tests: WW.FunctionTests Scripts2AdaptersN
// C: the original keeps the running NPC twice, as its creature slot (_NPCI) and as its record (_gNpc); NPCGreet_ and CheckNpcMsgQueue_ set the record alone.
// Here the record is always the slot's (NpcTalk.Mind)
public sealed class NpcConversation(NpcTalk npc, NpcMachine machine, NpcActs acts, Lexicon lexicon, INpcTalkSeams seams)
{
    private const short Shopkeeper = 0x41, QuestGiver = 0x55;
    private const int TalkHandler = 9, TalkAct = 9;
    private const int QuestFlag = 0x1D;
    private const byte QuestOffered = 1, QuestTaken = 2;
    private const short GreetingWait = 1, TimedWait = 0;
    private const int NoKey = -1;
    private const sbyte Leaves = 2;

    private static ReadOnlySpan<byte> Blank => "$BLANK$"u8;

    private static ReadOnlySpan<byte> Trailing => "..."u8;

    /// <summary>
    /// A talk act of the running NPC is answered: the member's line is shown (the typed text, or the keyword when nothing was typed), then the script's talk
    /// handler runs with the keyword; when nothing in it answered, it runs again with the keyword "$BLANK$". The act's text is freed.
    /// </summary>
    // orig: ProcessNPCTalk_ (npc.c); as the original behaves
    // C: a shopkeeper (species 0x41) first goes ready and takes the member as its target; a keyword's own spelling replaces what was typed; the handler's
    // address is read again for the second run; _gTalkCode (the act's argument) is written and never read
    public void ProcessTalk(int actIndex)
    {
        var self = npc.Self;
        if (self.Species == Shopkeeper)
        {
            acts.SetMode(npc.Npc, 0, 0);
            seams.SetTarget(npc.Npc, npc.Dialogue.Member);
        }
        var act = self.NpcActions[actIndex];
        var typed = act.Talk ?? throw new ScriptFault("a talk act without a text");
        npc.Answering = 1;
        int key = act.Extra;
        if (key == NoKey)
        {
            key = lexicon.Find(typed);
        }
        var word = key != NoKey ? lexicon.Key(key) : typed;
        self.NpcActions[actIndex] = act with { Talk = null };
        SayFromMember(key, [.. (typed.Length == 0 ? word : typed)]);
        if (npc.Mind.Handlers[TalkHandler] == -1)
        {
            return;
        }
        npc.TalkKey = key;
        npc.TalkString = word;
        RunTalkHandler();
        if (npc.Answering != 0)
        {
            npc.TalkKey = lexicon.Find(Blank);
            npc.TalkString = npc.TalkKey != NoKey ? lexicon.Key(npc.TalkKey) : Blank.ToArray();
            RunTalkHandler();
        }
    }

    private void RunTalkHandler()
    {
        npc.Dialogue.Cursor.Pc = npc.Mind.Handlers[TalkHandler];
        machine.Run();
    }

    /// <summary>
    /// The member's line goes to the dialog window: its first letter made a capital (in the text given), and "..." added unless the line ends in a question
    /// mark, a full stop or an exclamation mark; a keyword is told to the other players. The text as shown.
    /// </summary>
    // orig: NPCTalkFromPC_ (npc.c); as the original behaves (its first argument, the talk's code, is never read)
    // C: the end is tested on the whole line, which starts with the member's name and ": ": an empty text ends in a space and gets the dots
    public byte[] SayFromMember(int key, byte[] text)
    {
        if (text.Length > 0 && text[0] is >= (byte)'a' and <= (byte)'z')
        {
            text[0] -= 0x20;
        }
        var ends = text.Length > 0 && text[^1] is (byte)'?' or (byte)'.' or (byte)'!';
        byte[] shown = ends ? text : [.. text, .. Trailing];
        seams.MemberSays(npc.Npc, npc.Dialogue.Member, shown);
        if (key != NoKey)
        {
            seams.TellKey(npc.Npc, npc.Dialogue.Member, key);
        }
        return shown;
    }

    /// <summary>Whether a talk act by a member is among the first <paramref name="count"/> acts queued on an NPC.</summary>
    // orig: NPCPriorTalk_ (npc.c); as the original behaves
    public bool PriorTalk(int npcSlot, int member, int count)
    {
        var c = npc.Creatures[npcSlot];
        if (c.Mind is null)
        {
            return false;
        }
        for (var i = 0; i < count; i++)
        {
            if (c.NpcActions[i].Act == TalkAct && c.NpcActions[i].By == member)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// An NPC greets a member: the member and its group are linked to it and a greeting is queued for its script, unless 16 runs wait already. The quest
    /// giver (species 0x55) also moves every member's quest from offered to taken.
    /// </summary>
    // orig: NPCGreet_ (npc.c); as the original behaves
    public void Greet(int npcSlot, int member)
    {
        var c = npc.Creatures[npcSlot];
        var mind = c.Mind ?? throw new ScriptFault($"creature {npcSlot} greets without an NPC record");
        if (mind.Waits.Count >= NpcMind.QueueSize)
        {
            return;
        }
        Link(c, member);
        mind.Waits.Add(new ScriptWait { Member = unchecked((short)member), Kind = GreetingWait, Resume = 0, MsLeft = 0 });
        if (c.Species != QuestGiver)
        {
            return;
        }
        foreach (var slot in npc.PartyOrder)
        {
            var m = npc.Record(slot);
            if (m.QuestFlags[QuestFlag] != QuestOffered)
            {
                continue;
            }
            m.QuestFlags[QuestFlag] = QuestTaken;
            if (npc.MultiPlayer && npc.Controller)
            {
                seams.TellQuestFlag(slot, QuestFlag);
            }
        }
    }

    /// <summary>
    /// An NPC links to a member and to every member of its group: each is greeted, may be spoken to, and has no wait before the next greeting; the NPC is
    /// no longer busy.
    /// </summary>
    // orig: SetPCLinks_ (npc.c); as the original behaves (the record's bytes +0xC4 and +0xCA, dwords +0xD0, and +0xC0; the group is pc +0x2758)
    public void Link(Creature c, int member)
    {
        LinkOne(c, member);
        c.Npc = (c.Npc ?? default) with { BusyTime = 0 };
        var group = npc.Record(member).Group;
        foreach (var slot in npc.PartyOrder)
        {
            if (npc.Record(slot).Group == group)
            {
                LinkOne(c, slot);
            }
        }
    }

    private static void LinkOne(Creature c, int member)
    {
        c.NpcGreeted[member] = 1;
        c.NpcBusyFor[member] = 0;
        c.NpcWait[member] = 0;
    }

    /// <summary>Of the waiting runs for the member the script talks to, only the first greeting stays.</summary>
    // orig: KillLocalQEvents_ (npc.c); as the original behaves
    public void DropWaits(NpcMind mind)
    {
        var member = npc.Dialogue.Member;
        var keptGreeting = false;
        for (var i = 0; i < mind.Waits.Count;)
        {
            var wait = mind.Waits[i];
            if (wait.Member != member)
            {
                i++;
            }
            else if (wait.Kind == GreetingWait && !keptGreeting)
            {
                keptGreeting = true;
                i++;
            }
            else
            {
                mind.Waits.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// A member leaves an NPC: its waiting runs are dropped, but a timed one is handed to another member linked to the NPC (the first such member of the
    /// party's order) when there is one.
    /// </summary>
    // orig: PurgeNpcLocQ_ (npc.c); as the original behaves
    public void PurgeWaits(int npcSlot, int member)
    {
        var c = npc.Creatures[npcSlot];
        if (c.Mind is not { } mind)
        {
            return;
        }
        for (var i = 0; i < mind.Waits.Count;)
        {
            var wait = mind.Waits[i];
            // A gift is still the giver's if the NPC ends the conversation.
            if (wait.Member != member || wait.Gift != 0)
            {
                i++;
                continue;
            }
            var heir = wait.Kind == TimedWait ? npc.PartyOrder.FindIndex(slot => slot != member && c.NpcGreeted[slot] != 0) : -1;
            if (heir < 0)
            {
                mind.Waits.RemoveAt(i);
                continue;
            }
            wait.Member = unchecked((short)npc.PartyOrder[heir]);
            i++;
        }
    }

    /// <summary>
    /// The frame's run of the NPCs in play, on the machine that runs the rules: the time an act may hold the game runs down, then each NPC's script runs
    /// (its acts and its first waiting run), the members it sees off leave its group, and by its run state it is left alone when no linked member is fit to
    /// listen (a petrified one is told goodbye), or leaves everyone; an NPC that leaves vanishes.
    /// </summary>
    // orig: NpcUpdate_ (npc.c); as the original behaves (its first loop, the clocks, is NpcTimers)
    // C: the run state is read before the members are seen off and again after: a script that left (2) and whose state the leaving cleared still vanishes
    public void RunFrame(IReadOnlyList<int> active, int frameMs)
    {
        if (npc.MultiPlayer && !npc.Controller)
        {
            return;
        }
        npc.StopTime = npc.StopTime > frameMs ? npc.StopTime - frameMs : 0;
        foreach (var slot in active)
        {
            RunOne(slot, frameMs);
        }
    }

    // new: respect the order of earlier actions without advancing a timer or another NPC.
    internal void SettleGift(int slot, ScriptWait? wait)
    {
        SelectSpeaker(slot);
        if (wait is null)
        {
            machine.RunActs(npc.Self, handIn: npc.Self.NpcActionCount - 1);
        }
        else if (npc.Mind.Waits.Remove(wait))
        {
            machine.ResumeTimer(wait);
        }
    }

    private void SelectSpeaker(int slot)
    {
        npc.TalkString = null;
        npc.Npc = slot;
        npc.NpcNumber = npc.Self.Species;
        npc.Dialogue.Cursor.Code = npc.Mind.Script.Code;
    }

    private void RunOne(int slot, int frameMs)
    {
        SelectSpeaker(slot);
        var c = npc.Self;
        var mind = npc.Mind;
        machine.Frame(frameMs);
        var stateBefore = unchecked((sbyte)mind.RunState);
        for (var i = 0; i < mind.Leaving.Count; i++)
        {
            acts.LeaveGroup(slot, mind.Leaving[i]);
        }
        mind.Leaving.Clear();
        // C: the state is read once, after the groups are left; the leaving below may clear it, the vanish still follows the state read
        var state = unchecked((sbyte)mind.RunState);
        if (state != 0)
        {
            seams.LeaveAll(slot);
            if (state == Leaves)
            {
                Vanish(slot, c);
            }
            mind.Present = 0;
            return;
        }
        var present = false;
        foreach (var member in npc.PartyOrder)
        {
            if (c.NpcGreeted[member] == 0)
            {
                continue;
            }
            if (npc.Record(member).Petrified != 0)
            {
                seams.Adios(slot, member);
            }
            else
            {
                present = true;
            }
        }
        if (mind.Present != 0 && !present)
        {
            acts.Alone(slot);
        }
        mind.Present = present ? 1 : 0;
        if (stateBefore == Leaves)
        {
            Vanish(slot, c);
        }
    }

    // an NPC that leaves starts to vanish, unless it is out of play already
    private void Vanish(int slot, Creature c)
    {
        if ((c.AiFlags & CreatureFlags.Gone) == 0)
        {
            seams.Vanish(slot);
            c.AiFlags |= CreatureFlags.VanishStarted;
        }
    }
}

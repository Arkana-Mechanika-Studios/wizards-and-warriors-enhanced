using WW.Core.Creatures;

namespace WW.Core.Text;

/// <summary>What the dialog queue calls and does not own: the NPCs' and shopkeepers' talk, speech and the talking animation.</summary>
// new: the boundary of CheckDialogQueue_ (dialog.c); each call stands where the original makes it
public interface IDialogSeams
{
    /// <summary>Who speaks the NPC's message.</summary>
    // orig: NpcMsgTalker_ (npc.c) seam
    int NpcTalker(int message);

    /// <summary>The NPC's message ends.</summary>
    // orig: NpcMsgTerminate_ (npc.c) seam
    void NpcTerminate(int message);

    /// <summary>The NPC's message starts: how long it is shown.</summary>
    // orig: NpcMsgStartDialog_ (npc.c) seam
    int NpcStartDialog(int message);

    /// <summary>Who speaks the shopkeeper's message.</summary>
    // orig: ShopMsgTalker_ (shop.c) seam
    int ShopTalker(int message);

    /// <summary>The shopkeeper's message ends.</summary>
    // orig: ShopMsgTerminate_ (shop.c) seam
    void ShopTerminate(int message);

    /// <summary>The shopkeeper's message starts: how long it is shown.</summary>
    // orig: ShopMsgStartDialog_ (shop.c) seam
    int ShopStartDialog(int message);

    /// <summary>The creature's talking animation.</summary>
    // orig: NpcTalkAnim_ (npc.c) seam
    void NpcTalkAnim(int mon, int argument);

    /// <summary>The creature's talking animation ends.</summary>
    // orig: NpcTalkAnimEnd_ (npc.c) seam
    void NpcTalkAnimEnd(int mon);

    /// <summary>Speech of message <paramref name="message"/> by <paramref name="who"/> (240: the narrator) is queued, of <paramref name="kind"/> (78: the narrator's).</summary>
    // orig: PlayPCTalk_ (soundefx.c) seam
    void PlayTalk(int who, int message, int kind);

    /// <summary><c>gTalkBit[who]</c>: 0 silent, -1 no speech (time it), else speaking.</summary>
    // orig: _gTalkBit (soundefx.c) seam: speech's state
    sbyte TalkBit(int who);

    /// <summary><c>gNarratorPageSeg</c>: the narrator's speech has reached this page.</summary>
    // orig: _gNarratorPageSeg (soundefx.c) seam
    int NarratorPage { get; }

    /// <summary>The creature's species word (+0x114), 0 for none.</summary>
    // orig: gMonster[m] +0x114 (monster.h) seam: the creature table
    int Species(int mon);

    /// <summary>The creature's AI flags (+0xC).</summary>
    // orig: gMonster[m] +0xC (monster.h) seam: the creature table
    int Flags(int mon);
}

/// <summary>
/// The dialog window's message queue: the fight's lines (kind 2, <c>QueueCombatMsg_</c>), the narration and event texts (kind 4, <c>QueueTextMsg_</c>), the NPCs'
/// (3) and shopkeepers' (5) talk. Each frame the first message is timed out and the next is broken into the window's lines (<see cref="DialogLines"/>): a fight
/// line at once, a narration page after its speech or 50 ms a character and 2 s.
/// </summary>
// orig: _gDialogQueueMsg (dialog.c), _gDialogQueueNum (dialog.c), _gDialogQueueType (dialog.c), _gDialogQueueN (dialog.c), _gDialogQueueTimer (dialog.c)
// orig: _gDialogQueuePage (dialog.c), _gDialogMsgCurr (dialog.c), _gDialogMsgNext (dialog.c)
// orig: _gNewInfoReady (d6glob.c); tests: WW.FunctionTests Window6Adapters
public sealed class DialogQueue(DialogLines lines, IDialogSeams seams, Func<int, string> textMessage)
{
    /// <summary>The queue's places (<c>gDialogQueueN &lt; 127</c> takes another).</summary>
    public const int Capacity = 128;
    /// <summary>A plain line (the fight's).</summary>
    public const int KindLine = 2;
    /// <summary>An NPC's talk.</summary>
    public const int KindNpc = 3;
    /// <summary>A narration or event text.</summary>
    public const int KindText = 4;
    /// <summary>A shopkeeper's talk.</summary>
    public const int KindShop = 5;

    private const int MostQueued = 127, Narrator = 240, NarratorKind = 78, Waiting = 10000000, NpcSlots = 6;
    private const int MsPerChar = 50, MsLeast = 2000;

    /// <summary><c>gDialogQueueMsg</c>: the queued texts (null: none).</summary>
    public byte[]?[] Messages { get; } = new byte[]?[Capacity];
    /// <summary><c>gDialogQueueNum</c>: each one's message number.</summary>
    public int[] Numbers { get; } = new int[Capacity];
    /// <summary><c>gDialogQueueType</c>: each one's kind.</summary>
    public int[] Kinds { get; } = new int[Capacity];
    /// <summary><c>gDialogQueueN</c>.</summary>
    public int Count { get; set; }
    /// <summary><c>gDialogQueueTimer</c>: the first message's time left, -1 when it is done, 0 before it starts.</summary>
    public int Timer { get; set; }
    /// <summary><c>gDialogQueuePage</c>: the narrator's page reached.</summary>
    public int Page { get; set; }
    /// <summary><c>gDialogMsgCurr</c>: where the first message's shown part starts.</summary>
    public int Current { get; set; }
    /// <summary><c>gDialogMsgNext</c>: where its next part starts, 0 for none.</summary>
    public int Next { get; set; }
    /// <summary><c>gNewInfoReady</c>: the window has new lines to draw.</summary>
    public bool NewInfo { get; set; }

    /// <summary>Queues a copy of a line (the fight's: kind 2); an empty line or a full queue is dropped.</summary>
    // orig: QueueDialogMsgString_ (dialog.c); reached by NetMsg_COMBMSG_ (network.c) -> QueueCombatMsg_ (textmsg.c) in single play
    public void QueueLine(string text)
    {
        if (Count < MostQueued && text.Length > 0)
        {
            Messages[Count] = DialogLines.Bytes(text);
            Numbers[Count] = 0;
            Kinds[Count] = KindLine;
            Count++;
        }
    }

    /// <summary>Queues the game's message <paramref name="number"/> (narration: kind 4); -1 or a full queue is dropped.</summary>
    // orig: QueueDialogMsgText_ (dialog.c); reached by NetMsg_TEXTMSG_ (network.c) -> QueueTextMsg_ (textmsg.c) in single play
    public void QueueText(int number)
    {
        if (Count < MostQueued && number != -1)
        {
            Messages[Count] = DialogLines.Bytes(textMessage(number));
            Numbers[Count] = number;
            Kinds[Count] = KindText;
            Count++;
        }
    }

    /// <summary>Queues a copy of an NPC's message text, up to its first zero (kind 3) with a number; a missing or empty text or a full queue is dropped.</summary>
    // orig: QueueDialogMsgNPC_ (dialog.c); reached by CheckNpcMsgQueue_ (npc.c) with the number 0
    // as the original behaves; tests: WW.FunctionTests Window11Adapters
    public void QueueNpc(byte[]? text, int number)
    {
        if (Count < MostQueued && text is { Length: > 0 } && text[0] != 0)
        {
            Messages[Count] = [.. text[..DialogLines.CLength(text, 0)], 0];
            Numbers[Count] = number;
            Kinds[Count] = KindNpc;
            Count++;
        }
    }

    /// <summary>Drops the first message and moves the others up.</summary>
    // orig: PopDialogQueueMsg_ (dialog.c); an empty queue is the original's D6Err_ stop
    public void Pop()
    {
        if (Count <= 0)
        {
            throw new InvalidOperationException("DEEP6: POP DIALOGQUEUE ON EMPTY QUEUE!");
        }
        if (Messages[0] is not null)
        {
            Messages[0] = null;
            Numbers[0] = 0;
            Kinds[0] = 0;
        }
        Count--;
        for (var i = 0; i < Count; i++)
        {
            Messages[i] = Messages[i + 1];
            Numbers[i] = Numbers[i + 1];
            Kinds[i] = Kinds[i + 1];
        }
        Page = 0;
        Current = 0;
        Next = 0;
        Timer = 0;
    }

    /// <summary>How long (ms) the text from <paramref name="start"/> to <paramref name="end"/> (0: its end) stays: 50 ms a character and 2 s.</summary>
    // orig: GetDialogTextTime_ (dialog.c)
    public static int TextTime(byte[] text, int start, int end) => MsPerChar * (end != 0 ? end - start : DialogLines.CLength(text, start)) + MsLeast;

    /// <summary>Runs the first message for a frame of <paramref name="frameMs"/>: times it out, ends it, starts the next and writes its lines.</summary>
    // orig: CheckDialogQueue_ (dialog.c); as the original behaves, checked by the function test; an empty message is dropped (the D6Debug_ line is not kept)
    public void Check(int frameMs)
    {
        if (Count <= 0)
        {
            return;
        }
        if (Messages[0] is null)
        {
            Pop();
            return;
        }
        if (Timer > 0)
        {
            switch (Kinds[0])
            {
                case 0:
                case 1:
                case KindLine:
                    Timer = -1;
                    break;
                case KindNpc:
                    NpcWaits(frameMs);
                    return;
                case KindShop:
                    if (Timer != Waiting)
                    {
                        var talker = seams.ShopTalker(Numbers[0]);
                        if (talker < 0 || seams.TalkBit(talker) == -1)
                        {
                            CountDown(frameMs);
                        }
                        else if (seams.TalkBit(talker) == 0)
                        {
                            Timer = -1;
                        }
                    }
                    return;
                case KindText:
                    var bit = seams.TalkBit(Narrator);
                    if (bit == -1)
                    {
                        CountDown(frameMs);
                        return;
                    }
                    if (bit == 0)
                    {
                        Timer = -1;
                        return;
                    }
                    if (seams.NarratorPage <= Page)
                    {
                        return;
                    }
                    Page = seams.NarratorPage;
                    Timer = -1;
                    break;
            }
        }
        if (Timer != 0)
        {
            Timer = 0;
            switch (Kinds[0])
            {
                case 0:
                case 1:
                case KindLine:
                    Pop();
                    break;
                case KindNpc:
                    seams.NpcTerminate(Numbers[0]);
                    Pop();
                    break;
                case KindText:
                    if (Next > 0)
                    {
                        Current = Next;
                        Next = 0;
                    }
                    else
                    {
                        Pop();
                    }
                    break;
                case KindShop:
                    seams.ShopTerminate(Numbers[0]);
                    Pop();
                    break;
            }
            if (Count <= 0)
            {
                return;
            }
        }
        Start();
    }

    // the first message's next part goes into the window's lines and its time starts
    private void Start()
    {
        var text = Messages[0]!;
        Next = lines.Format(text, Current);
        switch (Kinds[0])
        {
            case 0:
            case 1:
            case KindLine:
                Timer = -1;
                NewInfo = true;
                return;
            case KindNpc:
                Timer = seams.NpcStartDialog(Numbers[0]);
                break;
            case KindText:
                if (Page == 0)
                {
                    seams.PlayTalk(Narrator, Numbers[0], NarratorKind);
                }
                Timer = MsPerChar * (Next != 0 ? Next - Current : DialogLines.CLength(text, Current)) + MsLeast;
                break;
            case KindShop:
                Timer = seams.ShopStartDialog(Numbers[0]);
                break;
        }
        NewInfo = true;
    }

    // C: the timer counts down and is done at 1 ms or less
    private void CountDown(int frameMs)
    {
        if (Timer <= frameMs || Timer - frameMs < 1)
        {
            Timer = -1;
        }
        else
        {
            Timer -= frameMs;
        }
    }

    // an NPC's talk waits for its speech; its talking animation runs and ends with it
    private void NpcWaits(int frameMs)
    {
        var talker = seams.NpcTalker(Numbers[0]);
        if (Timer == Waiting)
        {
            if (talker > NpcSlots && seams.TalkBit(talker) == 0 && seams.Species(talker) != 0 && (seams.Flags(talker) & CreatureFlags.Gesturing) != 0)
            {
                seams.NpcTalkAnimEnd(talker);
            }
        }
        else if (talker < 0 || seams.TalkBit(talker) == -1)
        {
            CountDown(frameMs);
        }
        else if (seams.TalkBit(talker) != 0)
        {
            if (talker > NpcSlots && seams.Species(talker) != 0)
            {
                seams.NpcTalkAnim(talker, 0);
            }
        }
        else
        {
            Timer = -1;
        }
    }
}

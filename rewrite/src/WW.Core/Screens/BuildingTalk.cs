using System.Text;
using WW.Core.Characters;
using WW.Core.Composition;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Scripts;
using WW.Core.Speech;

namespace WW.Core.Screens;

/// <summary>A member's answer list from the guildmaster (<c>_PCReply</c>, twelve bytes a member): locked to a question, its answers, where the script resumes.</summary>
/// <param name="Count">The answers offered (word 2).</param>
/// <param name="Resume">Where the script resumes (word 3, the message's mdr).</param>
/// <param name="First">The first answer's string (word 4, the response).</param>
// orig: _PCReply (npc.c); words 0 (the lock), 2, 3, 4 and 5 (the first answer shown: 0 in a building)
public sealed record GuildReply(int Count, int Resume, int First);

/// <summary>What a guildmaster's script asks of the building outside the talk: the rules it calls and the screens it changes.</summary>
// new: the building's half of IGuildScriptSeams (the talk's half is BuildingTalk's own)
public interface IBuildingSeams
{
    /// <summary>The script's EXIT: the party leaves the building (<c>gGameState = 2</c>).</summary>
    void Leave();

    /// <summary>A rule the talk calls that is not ported, by name (a labelled stand-in).</summary>
    void Asked(string what);
}

/// <summary>
/// The guildmaster of a town building: its script run by the ported machine (<see cref="GuildMachine"/>) over the town's party, its lines said
/// in the dialog, a member's answer list and its click, the greeting of each member steered and the 500 ms the talk blocks input. Every building's balls
/// talk through it (<c>GMProcessButton_</c>); only its script's EXIT leaves the building.
/// </summary>
// orig: GMInitGM_, LoadGM_, GMGreet_, GMUpdate_, GMProcessButton_, GMProcessReply_
// orig: GMOpReply_ (guild.c)
// orig: GMResponseMsg_, GMPCReplyMsg_, GMReplyReq_, GMSetReplyButts_ (guild.c)
// orig: CheckBlockInput_ (townsmit.c)
// as the original behaves
//; the dialog window's drawing and timing are the host's
// the message queue as the original times it, with the speech queue's files when the game has them for the guildmaster and without them as the oracle's
// run (no sound) did; the dialog window's lines and the talking animation are the host's (STAND-IN(AnimRandSeq_): AnimRandSeq_'s draws: the replay sets the generator)
// tests: TavernTests (a tavern visit), the tour's replay
public sealed class BuildingTalk : IGuildScriptSeams
{
    /// <summary>How long input is blocked after the guildmaster acts (ms).</summary>
    public const int BlockMs = 500;

    private const int MostWaits = 16, MostEvents = 16, ButtonEvent = 6, ReplyEvent = 3, ResumeEvent = 5, GreetWait = 1;
    private readonly TownParty _party;
    private readonly Lexicon _keywords;
    private readonly GuildmasterRecord _gm;
    private readonly GuildMachine _machine;
    private readonly DialogueTalk _talk;
    private readonly Inventory _inventory;
    private readonly RestrictedItems _restricted;
    private readonly Levels _levels;
    private readonly IReadOnlyList<SpellPlace> _spells;
    private readonly IBuildingSeams _seams;
    private readonly Journal.IJournalEntries? _journal;

    /// <summary>The shops' lists a script's ADDSHOPITEM adds to (<c>gSmitInfo</c>), or null: none kept.</summary>
    public ShopStock? Stock { get; init; }

    /// <summary>The guildmaster <paramref name="number"/> of a building, its script loaded and run from its start (it registers its handlers).</summary>
    /// <param name="number">The guildmaster's number (<c>GMNUM</c>).</param>
    /// <param name="name">Its name (<c>gGMaster</c>), the speaker of its lines.</param>
    /// <param name="script">Its script (<c>GMDATA.PAK</c>).</param>
    /// <param name="party">The town's party.</param>
    /// <param name="states">The world states the script reads and writes.</param>
    /// <param name="npcStatus">The NPCs' status words.</param>
    /// <param name="inventory">The items and gold rules.</param>
    /// <param name="levels">The spell and trait rules.</param>
    /// <param name="spells">The spell table's places (a spell learnt).</param>
    /// <param name="restricted">Takes off a new role's forbidden gear.</param>
    /// <param name="random">The game's generator.</param>
    /// <param name="seams">The building.</param>
    /// <param name="keywords">The guildmaster keyword table from GMDATA.PAK.</param>
    /// <param name="messages">The program's message globals the NPCs' talk shares (the ids and the queue), or null: a set of its own.</param>
    /// <param name="journal">The town's journal entries (the local members' journals open), or null: none written.</param>
    // orig: GMInitGM_, LoadGM_, GMExecuteCode_ (guild.c); GMNUM and PCNUM set, the script run from its start
    // orig: InitGM_, GMInitSpoke_ (guild.c); each visit starts fresh queues, IDs, replies, input and journal flags
    public BuildingTalk(int number, string name, DialogueScript script, TownParty party, WorldStates states, short[] npcStatus, Inventory inventory, Levels levels,
        IReadOnlyList<SpellPlace> spells, RestrictedItems restricted, GameRandom random, IBuildingSeams seams, Journal.IJournalEntries? journal = null, Lexicon? keywords = null,
        MessageTables? messages = null)
    {
        _messages = messages ?? new();
        _messages.ClearForGuildmaster();
        _combat = new GuildCombatLines(Lines);
        _keywords = keywords ?? Lexicon.Empty;
        _restricted = restricted;
        _journal = journal;
        Number = number;
        Name = name;
        _party = party;
        _inventory = inventory;
        _levels = levels;
        _spells = spells;
        _seams = seams;
        var members = new Party();
        foreach (var slot in party.Order)
        {
            members[slot] = party.Records[slot];
        }
        _talk = new DialogueTalk(members, states, npcStatus, party.Guild);
        // the script's party-wide tests and takes (LOCALQFLAG, LOCALHASITEM, LOCALQUANTITY, the local takes) read gLocalI and gLocalN: the town's party
        _talk.Local.AddRange(party.Order);
        _gm =new GuildmasterRecord { Id = number, Script = script };
        _talk.Cursor.Code = script.Code;
        _machine = new GuildMachine(_talk, _gm, random, this);
        _machine.Run();
    }

    /// <summary>The guildmaster's number.</summary>
    public int Number { get; }

    /// <summary>The guildmaster's name.</summary>
    public string Name { get; }

    /// <summary>The lines said so far, in order (the dialog's: the guildmaster's and the members' answers).</summary>
    public List<string> Lines { get; } = [];

    /// <summary>Each member's answer list (by slot), null when none is locked.</summary>
    public GuildReply?[] Replies { get; } = new GuildReply?[TownParty.Size];

    /// <summary>The script's waiting runs (kind and time left), oldest first.</summary>
    public IReadOnlyList<(int Kind, int MsLeft)> Waiting => [.. _gm.Waits.Select(w => ((int)w.Kind, w.MsLeft))];

    /// <summary>Input is blocked for this long (<c>gBlockInput</c>).</summary>
    public int Blocked { get; set; }

    /// <summary>
    /// The speech queue a line's voice goes to, or null: every line is timed. With one, a guildmaster's line with a string is spoken and shown while its voice
    /// plays; a line without a voice file is timed (the installed game has voice files for the guide only).
    /// </summary>
    // orig: ShopMsgStartDialog_ (guild.c), CheckDialogQueue_ (dialog.c)
    // the start queues PlayPCTalk_(NPCIDX + 6, MSGNUM, 'K') for a line with a string, or sets the member's gTalkBit to -1; the queue's case 5 waits on the
    // talker's gTalkBit (ShopMsgTalker_)
    public SpeechQueue? Speech { get; init; }

    /// <summary>The sound driver of <see cref="Speech"/>: the frame's time passes for the files it plays.</summary>
    public WalkSpeechDriver? Voice { get; init; }

    /// <summary>The frame's time passes for the voice playing.</summary>
    public void Hear(int frameMs) => Voice?.Advance(frameMs);

    /// <summary>The answers' texts of a member's list, in order.</summary>
    public IReadOnlyList<string> Answers(int member) => Replies[member] is { } r
        ? [.. Enumerable.Range(0, r.Count).Select(k => Decode(r.First + k, member))]
        : [];

    /// <summary>A member is greeted: the script runs from its start at the next frame (a waiting run of kind 1).</summary>
    // orig: GMGreet_ (guild.c); as the original behaves: gBlockInput 500, the wait {member, 1, 0, 0}, a 16th entry kept at 15
    public void Greet(int member)
    {
        Blocked = BlockMs;
        _gm.Waits.Add(new ScriptWait { Member = (short)member, Kind = GreetWait, Resume = 0, MsLeft = 0 });
        if (_gm.Waits.Count >= MostWaits)
        {
            _gm.Waits.RemoveAt(_gm.Waits.Count - 1);
        }
    }

    /// <summary>A building's ball talks to the guildmaster: event 6 with the button's number.</summary>
    // orig: GMProcessButton_ (guild.c); as the original behaves: D6Err_ at 16 events queued, then the entry {member, 6, 0, button, 0}
    public void Button(int member, int button) => ItemButton(member, button, 0);

    /// <summary>A shop's item button talks to the guildmaster: event 6 with the button's number and the item's kind (an item bought: 700).</summary>
    // orig: GMProcessItemButton_ (guild.c); GMProcessButton_'s entry with the item's kind at +8
    public void ItemButton(int member, int button, int item)
    {
        if (_gm.Events.Count >= MostEvents)
        {
            throw new ScriptFault("GM ActQueue Size exceeded");
        }
        _gm.Events.Add(new GuildEvent((short)member, ButtonEvent, 0, (short)button, (short)item));
    }

    /// <summary>The guildmaster's frame: queued events run, then the first waiting run resumes (<c>GMUpdate_</c>).</summary>
    // orig: GMUpdate_ (guild.c): GMCodeLoop_; C#: GuildMachine.Frame
    public void Frame(int frameMs) => _machine.Frame(frameMs);

    // ---- the message queue: the lines said wait their turn in the dialog window ----

    private const int MostQueued = 127, WaitsForAnswer = 10000000, MsPerChar = 25, MsLeast = 500;
    private const char NameColour = '\u0007', MemberColour = '\u000A', TextColour = '\u0001';
    // the queue and the ids: the NPCs' (npcMsg and its tables, gMsgID); a line's npcMsgNPCIDX is the guildmaster's number, its npcMsgRSPNUM the first answer's string
    private readonly MessageTables _messages;
    private NpcMessageQueue Queue => _messages.Queue;
    // the dialog window holds the first line (gShopMsgDialogFlag, the dialog queue's shop message) and its time (gDialogQueueTimer: 0 not started, -1 done)
    private bool _showing;
    private int _timer;
    private readonly GuildCombatLines _combat;

    /// <summary>Lines wait in the message queue (<c>npcMsgIDX</c> above 0).</summary>
    public bool Queued => Queue.Count > 0;

    /// <summary>The voice slot for the message on screen, or -1 when the dialog is idle.</summary>
    public int Speaker => Showing is null ? -1 : VoiceSlot(Number, Queue[0].Member, Queue[0].Line);

    /// <summary>The local member or guildmaster voice that owns the first message.</summary>
    // orig: ShopMsgTalker_ (guild.c)
    public static int VoiceSlot(int keeper, int member, int line) =>
        (keeper < 0 || line == -1) && (uint)member < TownParty.Size ? member : keeper + TownParty.Size;

    /// <summary>The line the dialog window shows now, or null.</summary>
    public string? Showing => _showing && _timer != 0 && Queue.Count > 0 ? Encoding.Latin1.GetString(Queue[0].Text ?? []) : null;

    /// <summary>
    /// The end of a building's turn for the message queue: the line shown is timed (25 ms a character and 500), ended (the script resumes after it) or
    /// started (its answers locked, then it waits for them); then the next line waiting goes to the dialog window.
    /// </summary>
    // orig: CheckDialogQueue_ (dialog.c), ShopMsgStartDialog_, GMMsgTime_ (guild.c); the shop branch (C#: DialogQueue's order)
    // orig: ShopMsgTerminate_, CheckShopMsgQueue_ (guild.c)
    // from the original. The talker has no speech (the oracle's: no sound): the time counts down
    public void QueueTurn(int frameMs)
    {
        if (_combat.Ahead)
        {
            _combat.Turn();
            if (_combat.ShopAhead && _showing && _timer == 0)
            {
                Start();
            }
        }
        else if (_showing)
        {
            if (_timer > 0)
            {
                if (_timer != WaitsForAnswer)
                {
                    // the talker's bit: -1 (or no talker, or no speech queue) the time counts down, 0 its voice ended, else its voice plays on
                    var talker = VoiceSlot(Number, Queue[0].Member, Queue[0].Line);
                    var bit = talker < 0 || Speech is null ? SpeechQueue.NoFile : Speech.TalkBit(talker);
                    if (bit == SpeechQueue.NoFile)
                    {
                        _timer = _timer <= frameMs || _timer - frameMs < 1 ? -1 : _timer - frameMs;
                    }
                    else if (bit == SpeechQueue.Silent)
                    {
                        _timer = -1;
                    }
                }
            }
            else
            {
                if (_timer == -1)
                {
                    Terminate();
                    _combat.ShopDone();
                    _combat.Start();
                }
                else
                {
                    Start();
                }
            }
        }
        // CheckShopMsgQueue_: the first message waiting goes to the dialog queue when none of the guildmaster's is there
        if (Queue.Count > 0 && !_showing)
        {
            _showing = true;
            _timer = 0;
            _combat.ShopQueued();
        }
        // CheckSFXQueue_ follows the dialog queue's check in every building's loop
        Speech?.Check();
    }

    // orig: ShopMsgStartDialog_ (guild.c): the time by the text's length; the journal's entry (MakeGMJournalEntry_ while the script has it on);
    // a line with answers locks the member's reply and waits
    private void Start()
    {
        var m = Queue[0];
        if (m.Line != -1)
        {
            Speech?.Queue(Number + TownParty.Size, (short)m.Line, SpeechQueue.Guildmaster);
        }
        else if ((uint)m.Member < TownParty.Size)
        {
            Speech?.TimeIt(m.Member);
        }
        _timer = MsPerChar * (m.Text?.Length ?? 0) + MsLeast;
        if (m.Member != -1 && _talk.Journal)
        {
            _journal?.GuildmasterEntry(_talk.Journal, _talk.JournalAll != 0, Number, m.Member, m.Line, m.Text ?? [], _party.Order);
        }
        if (m.Answers > 0)
        {
            Replies[m.Member] = new GuildReply(m.Answers, m.Resume, m.Response);
            _messages.Ids.Take(m.Id);
            m.Resume = 0;
            _timer = WaitsForAnswer;
        }
    }

    // orig: ShopMsgTerminate_ (guild.c); a line with a resume and no answers resumes the script once for its call (event 5), and it is dropped
    private void Terminate()
    {
        _showing = false;
        _timer = 0;
        var m = Queue[0];
        if (m.Resume != 0 && m.Answers == 0 && _messages.Ids.Take(m.Id))
        {
            if (_gm.Events.Count >= MostEvents)
            {
                throw new ScriptFault("GM ActQueue Size exceeded");
            }
            _gm.Events.Add(new GuildEvent((short)m.Member, ResumeEvent, (short)m.Resume, 0, 0));
        }
        Queue.RemoveAt(0);
    }

    /// <summary>A member clicks an answer of its list (its value, from 0): the choice queued as event 3, the lock released, input blocked.</summary>
    // orig: GMProcessReply_, GMOpReply_ (guild.c); as the original behaves: the choice clamped to the last answer
    public void Answer(int member, int value)
    {
        if (Replies[member] is not { } reply)
        {
            return;
        }
        Blocked = BlockMs;
        var choice = value < 0 || value >= reply.Count ? reply.Count - 1 : value;
        if (_gm.Events.Count >= MostEvents)
        {
            throw new ScriptFault("GM ActQueue Size exceeded");
        }
        _gm.Events.Add(new GuildEvent((short)member, ReplyEvent, (short)reply.Resume, (short)choice, (short)reply.First));
        Replies[member] = null;
        // the question shown waits no more (npcMsgTimer -1, gDialogQueueTimer -1 while it waits)
        if (_showing && _timer == WaitsForAnswer && Queue.Count > 0 && Queue[0].Answers > 0)
        {
            _timer = -1;
        }
    }

    /// <summary>The turn's input blocked or not: answered by the time left (0 lets it through); counts the time down.</summary>
    /// <param name="answerField">The pointer is on an answer of the member's list.</param>
    /// <param name="member">The member steered.</param>
    /// <param name="queued">Lines wait in the message queue (<c>npcMsgIDX</c>).</param>
    /// <param name="frameMs">The frame's milliseconds.</param>
    // orig: CheckBlockInput_ (townsmit.c); from the spec of the original
    public int CheckBlock(bool answerField, int member, bool queued, int frameMs) =>
        Blocked = CheckBlock(Blocked, Replies[member] is not null, answerField, queued, frameMs);

    /// <summary><c>CheckBlockInput_</c> over its inputs: the time left (<c>gBlockInput</c>), the member's reply locked, the pointer on one of its answers, lines
    /// queued, the frame's milliseconds; the time left after the turn.</summary>
    // orig: CheckBlockInput_ (townsmit.c); tests: WW.FunctionTests Screens5Adapters
    public static int CheckBlock(int blocked, bool replyLocked, bool answerField, bool queued, int frameMs)
    {
        if (replyLocked)
        {
            return answerField ? 0 : BlockMs;
        }
        if (queued)
        {
            return blocked;
        }
        return blocked > frameMs ? blocked - frameMs : 0;
    }

    // a string of the script, its $N the member's name
    // orig: DecodeString_ (npc.c) over the guildmaster's strings
    private string Decode(int text, int member)
    {
        var strings = _gm.Script.Strings;
        if ((uint)text >= (uint)strings.Count)
        {
            return "";
        }
        var raw = Encoding.Latin1.GetString(strings[text]).Split('\0')[0];
        return raw.Replace("$N", _party.Records[member]?.NameText ?? "", StringComparison.Ordinal);
    }

    // ---- IGuildScriptSeams: the talk ----

    /// <summary>The keyword numbers found in this response, in encounter order.</summary>
    public List<int> ResponseKeys { get; } = [];

    /// <inheritdoc/>
    // orig: GMResponseMsg_ (guild.c)
    public void Say(int text, int resume, int replies, int firstAnswer)
    {
        var member = _talk.Member;
        var strings = _gm.Script.Strings;
        if ((uint)text >= (uint)strings.Count)
        {
            return;
        }
        ResponseKeys.Clear();
        GuildReplyText.Response(strings[text], _party.Records[member]?.NameText ?? "", _keywords, line =>
        {
            _combat.Said($"{Name}: {line}");
            Display($"{NameColour}{Name}: {TextColour}{line}", member, resume, replies, firstAnswer, text);
        }, ResponseKeys.Add);
    }

    /// <summary>
    /// A line the guildmaster says outside its script (the rites' news): its name and the text, queued behind the lines waiting and shown when it reaches the
    /// window, as the combat messages' queue does.
    /// </summary>
    // orig: GMMessage_ (guild.c): QueueCombatMsg_ (textmsg.c) of the guildmaster's name and the text
    public void Notice(string text) => _combat.Queue($"{Name}: {text}");

    /// <inheritdoc/>
    // orig: GMPCReplyMsg_ (guild.c); the member's name raised, its answer and "...", queued without a resume
    public void EchoReply(int member, int answer)
    {
        var name = _party.Records[member]?.NameText ?? "";
        var text = $"{name}: {Decode(answer, member)}...";
        _combat.Said(text);
        Display($"{MemberColour}{name}: {TextColour}{Decode(answer, member)}...", member, 0, 0, 0);
    }

    // orig: GMDisplayResponse_ (guild.c); one ID per displayed line, even when the local queue is full; then DisplayLocalMsg_ (npc.c)
    // as the original behaves: the NPC is GMNUM, the member PCNUM, the response the first answer's string
    private void Display(string text, int member, int resume, int answers, int first, int line = -1)
    {
        var id = _messages.Ids.Allocate(resume, Number);
        if (Queue.Count < MostQueued)
        {
            Queue.Add(new NpcMessage
            {
                Text = Encoding.Latin1.GetBytes(text), Npc = Number, Member = member, Resume = resume, Answers = answers, Line = line, Response = first, Id = id,
            });
        }
    }

    /// <summary>The visit ends: the queue and the ids start afresh, as a visit's start leaves them.</summary>
    // orig: DoneGM_ (guild.c)
    public void Close() => _messages.ClearForGuildmaster();

    /// <inheritdoc/>
    // orig: GMPurgeMsgQueue_ (guild.c); from the original: the line shown loses its resume and is ended, every other line is dropped one by one
    public void PurgeMessages()
    {
        foreach (var member in _party.Order)
        {
            Replies[member] = null;
        }
        var kept = 0;
        if (_showing)
        {
            if (Queue[0].Resume != 0)
            {
                _messages.Ids.Take(Queue[0].Id);
            }
            Queue[0].Resume = 0;
            _timer = -1;
            kept = 1;
        }
        while (Queue.Count > kept)
        {
            if (Queue[kept].Resume != 0)
            {
                _messages.Ids.Take(Queue[kept].Id);
            }
            Queue.RemoveAt(kept);
        }
    }

    /// <inheritdoc/>
    public void PurgeWaits(int gm, int member)
    {
    }

    /// <inheritdoc/>
    public void Talk(int eventIndex)
    {
    }

    /// <inheritdoc/>
    public bool KeyMatches(int text) => false;

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); L_0054E4AF: PCJournalEntry_ (jentry.c) with the member as both, no line, the script's string as it is
    public void Journal(int member, int key, int text)
    {
        var strings = _gm.Script.Strings;
        if ((uint)text < (uint)strings.Count)
        {
            _journal?.Entry(member, member, key, -1, [.. strings[text].TakeWhile(b => b != 0)]);
        }
    }

    /// <inheritdoc/>
    public void ExperienceLine(int member, int amount)
    {
    }

    /// <inheritdoc/>
    public void LeaveBuilding() => _seams.Leave();

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); ADDSHOPITEM a, b (case 50)
    // gSmitInfo[a]'s entry of kind b gains one, else the first free entry (id <= 0) takes it with count 1
    // C: a list outside the four (never scripted) is ignored where the original would index past the table
    public void AddShopItem(int shop, int item)
    {
        if (Stock is null || (uint)shop >= ShopStock.Lists)
        {
            return;
        }
        var list = Stock.List[shop];
        var entry = Array.FindIndex(list.Ids, id => id == item);
        if (entry < 0)
        {
            entry = Array.FindIndex(list.Ids, id => id <= 0);
            if (entry < 0)
            {
                return;
            }
            list.Counts[entry] = 0;
            list.Ids[entry] = (short)item;
        }
        list.Counts[entry]++;
    }

    // ---- IGuildScriptSeams: the rules ----

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); GIVEITEM: GiveItemToPC_(&lpc[PCNUM], -1, item, 1, 0, &slot): made whole (it was a handed instance)
    public void GiveItem(PartyMember member, int item) => _inventory.Give(member, Inventory.None, item, ItemSource.Whole, null, out _);

    /// <inheritdoc/>
    public void TakeItem(PartyMember member, int item) => _inventory.Take(member, Inventory.None, item);

    /// <inheritdoc/>
    // orig: TakeQTYFromPC_ (townsmit.c); C# ItemQuantities
    public void TakeQuantity(PartyMember member, int item, int count) => ItemQuantities.Take(member, _inventory.Maker.Kinds, item, count, _inventory.Load);

    /// <inheritdoc/>
    public void GiveGold(PartyMember member, int gold) => _inventory.GiveGold(member, Inventory.None, gold);

    /// <inheritdoc/>
    public void TakeGold(PartyMember member, int gold) => _inventory.TakeGold(member, Inventory.None, gold);

    /// <inheritdoc/>
    public int ItemSlot(PartyMember member, int item) => Inventory.Find(member, item);

    /// <inheritdoc/>
    // orig: PCHaveQTY_ (townsmit.c); C# ItemQuantities
    public int Quantity(PartyMember member, int item) => ItemQuantities.Count(member, _inventory.Maker.Kinds, item);

    /// <inheritdoc/>
    public bool HasTrait(PartyMember member, int trait) => member.HasTrait((Trait)trait);

    /// <inheritdoc/>
    // orig: GivePCTrait_ (pcskill.c); C# (PartyTraits.Give)
    public void GiveTrait(PartyMember member, int trait) => Composition.PartyTraits.Give(member, trait);

    /// <inheritdoc/>
    public void TakeTrait(PartyMember member, int trait) => Levels.TakeTrait(member, trait);

    /// <inheritdoc/>
    public bool HasSpell(PartyMember member, int spell) => _levels.Knows(member, spell);

    /// <inheritdoc/>
    public void LearnSpell(PartyMember member, int spell) => ItemUse.LearnSpell(member, _spells, spell);

    /// <inheritdoc/>
    public void ForgetSpell(PartyMember member, int spell) => _levels.Forget(member, spell);

    /// <inheritdoc/>
    public int SkillLevel(PartyMember member, int skill) => member.SkillLevel((Skill)skill);

    /// <inheritdoc/>
    public int RoleTrait(PartyMember member) => Levels.RoleTrait(member);

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); its CurrentPCLevel_ call with 1 (capped at the member's own level); C# (Levels.ReachedLevel)
    public void Relevel(PartyMember member) => _levels.ReachedLevel(member, true);

    /// <inheritdoc/>
    // orig: RemoveAllRestrictedItems_ (townsmit.c); C# RestrictedItems; each item's line queued as the combat messages are (QueueCombatMsg_)
    public void DropRestricted(PartyMember member, int slot)
    {
        foreach (var line in _restricted.RemoveAll(member))
        {
            _combat.Said(line);
            Display($"{TextColour}{line}", slot, 0, 0, 0);
        }
    }
}

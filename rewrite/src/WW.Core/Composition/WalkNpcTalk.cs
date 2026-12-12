using WW.Core.Collision;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Scripts;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>An NPC's offered answers, waiting for the player's pick (the host lists them and picks one with a number key).</summary>
/// <param name="Npc">The NPC's creature slot.</param>
/// <param name="Member">The member whose reply is locked.</param>
/// <param name="Resume">Where its script resumes with the answer (the lock's extra word).</param>
/// <param name="First">The first answer's string number (the lock's response).</param>
/// <param name="Answers">The answers' texts, in order.</param>
// new: the walk's view of ProcMsgRLOCK_'s lock (_PCReply) with the answers' texts; the interface draws the original's reply buttons (SetReplyButts_, ClassicInterface.cs:78) from it
public sealed record NpcReplies(int Npc, int Member, int Resume, int First, IReadOnlyList<string> Answers);

/// <summary>One of the NPCs' D6NPC.DAT records: its purse, the two treasure records its stock is rolled from, and its percents.</summary>
/// <param name="Gold">The purse (+0x18 of the file's record, NPC record +0x20).</param>
/// <param name="StockRecord">The first treasure record (+0x1C, NPC record +0x68).</param>
/// <param name="SellPercent">Its selling percent (+0x1E, NPC record +0xAC).</param>
/// <param name="BuyPercent">Its buying percent (+0x20, NPC record +0xAE).</param>
/// <param name="ReservedRecord">The second treasure record (+0x22, NPC record +0x6A).</param>
// orig: LoadNPC_ (npc.c); the 36-byte record it reads at 36 * number and the words it copies (as the original behaves)
public readonly record struct StartingNpcRecord(int Gold, short StockRecord, short SellPercent, short BuyPercent, short ReservedRecord);

/// <summary>What the host's numbered list is: the answers to a question, the trade's offers, or the keywords a member can say.</summary>
// new: the walk's lists of the reply buttons
public enum NpcChoiceKind
{
    /// <summary>Nothing to pick.</summary>
    None,
    /// <summary>The answers of a question (the reply buttons).</summary>
    Answers,
}

/// <summary>
/// The NPCs' talk in the walk: every creature of the level with an NPC number and a script gets its record (<c>LoadNPC_</c>: the D6NPC.DAT
/// record, the stock rolled through <see cref="NpcTrade"/>), and each frame runs <c>NpcUpdate_</c>'s C# (<see cref="NpcConversation.RunFrame"/> over the script
/// machine). The talk is the scripts' C#: a greeting (<c>NPCGreet_</c>), a keyword said (<c>ProcessNPCTalk_</c>, <c>NPCTalkFromPC_</c>, the lexicon's
/// <c>FindKey_</c>), the NPC's lines through its message queue (<see cref="NpcMessages"/>) into the dialog window, a question's reply lock and the answer
/// (<c>NPCOpReply_</c>) and the local network handlers (<see cref="NpcLocalMessages"/>). The interface uses <see cref="Choices"/>
/// for the original's reply and lexicon buttons, and the trade is the original's shop mode (<see cref="WalkTradeList"/>).
/// </summary>
// new: the composition of WW.Core.Scripts' NPC talk over the started world
// orig: NpcUpdate_, LoadNPC_ (npc.c); their walk halves
public sealed class WalkNpcTalk
{
    // orig: LoadNPC_ (npc.c); the farewell reach it writes at record +0xEC (10,240)
    private const int LoadedByeRange = 10240, LoadedGreetRange = 4096;
    private const sbyte Nobody = -1;
    private const int TalkAct = 9, MostActs = 16, MostChoices = 9, MostBuys = 4, MostSells = 3;

    private readonly CreatureTable _table;
    private readonly ObjectWorld _world;
    private readonly List<int> _active = [];
    private readonly Func<int> _steered;
    private readonly IReadOnlyList<ItemKind> _kinds;
    private readonly Func<int, string> _name;
    private readonly StartingGame _start;
    private readonly List<(string Text, Action Pick)> _choices = [];
    private NpcChoiceKind _kind;

    /// <summary>The talk over the walk's creatures, party and world states, its callees answered by the walk's seams.</summary>
    // orig: NpcInitSpoke_ (npc.c); a new level starts with fresh dialogue IDs, messages, reply locks, timers and selection
    public WalkNpcTalk(StartingGame start, GameState state, WorldStates states, WalkNpcSeams seams, TargetSearch targets, Func<int> steered, KillBook book,
        WalkInventory inventory, IItemSpellIndex itemSpells, Func<int, string> name)
    {
        var (table, world, party, random) = (state.Creatures, state.World, state.Party, state.Random);
        _world = world;
        _table = table;
        _start = start;
        _steered = steered;
        _kinds = inventory.Kinds;
        _name = name;
        // the NPCs' reach (NpcReach: NpcRadiusMove_, CheckNPCSight_, CheckNpcBye_) decides who is greeted and seen off
        ReachSeams = new WalkNpcReachSeams(table, () => this) { ItemSpells = itemSpells };
        Reach = new NpcReach(table, world, targets, ReachSeams);
        // one state where the original has one memory: the NPCs' life states (gNpcStatus) and the experience owed (gPCExpAcc) are the fight's
        Dialogue = new DialogueTalk(party, states, book.NpcStatus) { GameRules = start.GameRules };
        Npc = new NpcTalk(Dialogue, table, world, party, book.ExperienceOwed);
        Npc.PartyOrder.AddRange(start.PartySlots);
        TradeList = new WalkTradeList(table, Npc, inventory.Kinds);
        Seams = seams;
        Lexicon = start.Lexicon;
        Acts = new NpcActs(Npc, seams);
        Machine = new NpcMachine(Npc, Acts, random, seams);
        TalkSeams = new WalkNpcTalkSeams(this);
        Messages = new NpcMessages(Npc, TalkSeams);
        Local = new NpcLocalMessages(Npc, Messages);
        Conversation = new NpcConversation(Npc, Machine, Acts, Lexicon, TalkSeams);
        TradeSeams = new WalkNpcTradeSeams(this, inventory, party);
        Trade = new NpcTrade(Npc, inventory.Kinds, new TreasureRules(start.TreasureLists, inventory.Maker, random), random, TradeSeams) { GameRules = start.GameRules, Pack = inventory.Inventory };
        seams.Talk = this;
        // the save's mind bits (RestoreCurrentGame_ reads gNpcMBits before the level's load runs the NPCs' scripts)
        // orig: RestoreCurrentGame_ (segwrite.c); the 640 bytes after gNpcStatus
        for (var i = 0; i < start.NpcMindBits.Count && i < Npc.MindBits.Length; i++)
        {
            Npc.MindBits[i] = start.NpcMindBits[i];
        }
        // and the hold an NPC's act left (gNpcStopTime, the dword after gWorldClockTime), read before the level's load too
        // orig: RestoreCurrentGame_ (segwrite.c)
        Npc.StopTime = start.NpcStopTime;
        // the level's load on the message globals: NpcInitSpoke_'s start, then the segment's ids and queue (SegRead_NPCMSGQueue_ reads them after it)
        StartingMessageIds.EnterLevel(Messages.Tables, start.MessageIds);
        Load(start, world);
    }

    /// <summary>The dialogue machines' shared state.</summary>
    public DialogueTalk Dialogue { get; }

    /// <summary>The NPC machine's own state.</summary>
    public NpcTalk Npc { get; }

    /// <summary>The trade's list while a member is in the shop mode.</summary>
    public WalkTradeList TradeList { get; }

    /// <summary>The NPC machine.</summary>
    public NpcMachine Machine { get; }

    /// <summary>The NPC acts.</summary>
    public NpcActs Acts { get; }

    /// <summary>The machine's callees.</summary>
    public WalkNpcSeams Seams { get; }

    /// <summary>The talk's callees.</summary>
    public WalkNpcTalkSeams TalkSeams { get; }

    /// <summary>The trade's callees.</summary>
    public WalkNpcTradeSeams TradeSeams { get; }

    /// <summary>The lexicon (<c>NPCDATA.PAK</c> slot 0).</summary>
    public Lexicon Lexicon { get; }

    /// <summary>The NPCs' message queue, the reply locks and the awaited ids.</summary>
    public NpcMessages Messages { get; }

    /// <summary>The single-play halves of the talk's network messages.</summary>
    public NpcLocalMessages Local { get; }

    /// <summary>The talk around the machine.</summary>
    public NpcConversation Conversation { get; }

    /// <summary>The NPCs' trade.</summary>
    public NpcTrade Trade { get; }

    /// <summary>The NPCs' greeting and farewell reaches and their sight (<c>NpcRadiusMove_</c>, <c>CheckNpcBye_</c>, <c>CheckNPCSight_</c>).</summary>
    public NpcReach Reach { get; }

    /// <summary>The seams of the NPCs' reach, which the members' upkeep shares (the players' table, the network, the item spells).</summary>
    public WalkNpcReachSeams ReachSeams { get; }

    /// <summary>A member's turn ended: the NPCs in play greet it when it is the steered member and within their greeting reach.</summary>
    // orig: MonsterUpdatePC_ (monster.c); its call of NpcRadiusMove_; C# (NpcReach.Greetings), single play: the steered member is player 0's
    public void MemberMoved(int member) => Reach.Greetings(member, _active, [_steered()], authority: true);

    /// <summary>The frame's end: the NPCs say goodbye to the members who walked beyond their farewell reach; a reply owed to such an NPC is given up.</summary>
    // orig: MonsterUpdate_ (monster.c); its call of CheckNpcBye_
    // C# (NpcReach.Farewells) with _PCReply's words +0 and +2 (NpcMessages.Replies)
    public void Farewells()
    {
        var open = Messages.Replies.Select(r => r.Waiting).ToArray();
        var from = Messages.Replies.Select(r => r.Npc).ToArray();
        Reach.Farewells(Npc.PartyOrder, _active, open, from);
    }

    /// <summary>The creature slots of the NPCs that run a script, in slot order (<c>ActiveNpc</c>).</summary>
    public IReadOnlyList<int> Active => _active;

    /// <summary>The same list, for the clearing of a creature, which takes its entries out (<c>MonsterClear_</c>).</summary>
    public List<int> ActiveList => _active;

    /// <summary>The NPCs a script fault stopped (the original stops the game with <c>D6Err_</c>), with the fault's text.</summary>
    public List<(int Npc, string Fault)> Faults { get; } = [];

    /// <summary>Every line the NPCs said and the members answered, in order (for the hosts' reports and tests).</summary>
    public List<string> Lines { get; } = [];

    /// <summary>How many lines the NPCs said (a count for the hosts' reports).</summary>
    public int Said { get; internal set; }

    /// <summary>The NPC whose trade is open and the member trading (the TRADE instruction's <c>OpenTrade</c>), or null; the shop
    /// mode's list is <see cref="TradeList"/>.</summary>
    public (int Npc, int Member)? Trading { get; internal set; }

    /// <summary>The question waiting for an answer, null none (its lock is <see cref="NpcMessages.Replies"/>).</summary>
    public NpcReplies? Replies => Asked is { } a && Messages.Replies[a.Member].Waiting != 0 && Messages.Replies[a.Member].Npc == a.Npc ? a : null;

    // the last question locked, with its answers' texts (WalkNpcTalkSeams.LockReply)
    internal NpcReplies? Asked { get; set; }

    /// <summary>The trades done (bought, sold, given), for the hosts' reports.</summary>
    public int Trades { get; internal set; }

    // The level's active NPCs: with the save's list, each one as SegRead_NPCData_ makes it, NpcInitNPC_ (LoadNPC_, then one run of its script
    // from the start for member 0) and the saved script half read over the record; without one (a save from before), every creature with an NPC number whose
    // script has code gets LoadNPC_'s record alone
    // orig: SegRead_NPCData_ (segwrite.c), NpcInitNPC_ (npc.c)
    // DIVERGENCE: a ScriptFault in the start's run (D6Err_, fatal in the original) leaves that NPC out of the active list (listed in Faults)
    private void Load(StartingGame start, ObjectWorld world)
    {
        var scripts = start.NpcScripts;
        if (start.NpcStates.Count == 0)
        {
            foreach (var slot in world.CreatureObjects.Keys.Order())
            {
                if (slot >= CreatureTable.PartySlots && HasScript(scripts, _table[slot].Species))
                {
                    LoadNpc(start, slot);
                    _active.Add(slot);
                }
            }
            return;
        }
        foreach (var saved in start.NpcStates.OrderBy(n => n.ActiveSlot))
        {
            var c = _table[saved.Creature];
            if (c.Species != saved.Number || !HasScript(scripts, c.Species))
            {
                // C: the original reports a creature that is not that NPC (D6Debug_ "SEGREAD:NPC MONSTER != NPC!") and goes on; an NPC with no script cannot run
                continue;
            }
            // the dialogue facts the creature was restored with are the record's (+0x65, +0xC0, +0xC4, +0xCA, +0xD0, +0xE8): LoadNPC_ zeroes the record (its talker
            // -1, its greeting reach 4,096) and SegRead_NPCData_ reads them back after the start's run
            var facts = (c.Npc, Greeted: c.NpcGreeted.ToArray(), BusyFor: c.NpcBusyFor.ToArray(), Wait: c.NpcWait.ToArray(), c.NpcGreetRange);
            var motion = start.GameRules.IsOn(RuleSets.RuleSwitches.NpcScriptsResumeAfterLoad) ? SavedMotion.Of(c) : null;
            LoadNpc(start, saved.Creature);
            try
            {
                RunFromTheStart(saved.Creature);
            }
            catch (ScriptFault fault)
            {
                Faults.Add((saved.Creature, fault.Message));
                continue;
            }
            finally
            {
                c.Npc = facts.Npc;
                facts.Greeted.CopyTo(c.NpcGreeted, 0);
                facts.BusyFor.CopyTo(c.NpcBusyFor, 0);
                facts.Wait.CopyTo(c.NpcWait, 0);
                c.NpcGreetRange = facts.NpcGreetRange;
                motion?.Restore(c);
            }
            saved.Restore(c, c.Mind!);
            _active.Add(saved.Creature);
        }
    }

    // BUG: with switch 1.5.3 on (Fixed) an NPC's motion is as it was saved: the start's run (SetNPCMode_, mode 0 or -1) set an NPC saved walking (action 1)
    // to stand or idle, with its ready set queued, so a load stopped every walking NPC and a save made right after differed from the one loaded
    // the creature's action, its argument, gait, animation, phase and queued sets, and the idle bit SetNPCMode_ writes
    // new: a creature's motion kept across the start's run (switch 1.5.3)
    private sealed record SavedMotion(ushort Action, short ActionArg, short Gait, short Animation, uint Phase, short Back, short[] Later, int IdleBit)
    {
        public static SavedMotion Of(Creature c) => new(c.Action, c.ActionArg, c.Gait, c.ActionAnimation, c.PhaseClock, c.AnimSeqBack, [.. c.LaterSequences],
            c.AiFlags & CreatureFlags.IdleWhenFreed);

        public void Restore(Creature c)
        {
            (c.Action, c.ActionArg, c.Gait, c.ActionAnimation, c.PhaseClock, c.AnimSeqBack) = (Action, ActionArg, Gait, Animation, Phase, Back);
            Later.CopyTo(c.LaterSequences, 0);
            c.AiFlags = (c.AiFlags & ~CreatureFlags.IdleWhenFreed) | IdleBit;
        }
    }

    /// <summary>
    /// A creature made with an NPC number (an encounter's, a summons') joins the active NPCs as the level's own did: its record (<c>LoadNPC_</c>: the purse, the stock
    /// rolled, the script) and one run of its script from the start for member 0.
    /// </summary>
    // orig: NpcInitNPC_ (npc.c); MonsterEntry_
    // as the original behaves: ActiveNpc[numActiveNpc] = the creature, LoadNPC_, then ExecuteCode_ from the start
    // (monster.c) calls it for a made creature whose NPC number (+0x114) is not 0, after numActiveNpc grew (its D6Err_ at 128 is not reached: the list has no limit here)
    // C: an NPC number with no script has no code to run (the original runs its record's empty code): the record and the stock are made, the run is skipped
    // DIVERGENCE: a ScriptFault in the run (D6Err_, fatal in the original) is listed in Faults and the NPC stays out of the active list, as at the level's load
    public void EnterMade(int slot)
    {
        LoadNpc(_start, slot);
        if (!HasScript(_start.NpcScripts, _table[slot].Species))
        {
            _active.Add(slot);
            return;
        }
        try
        {
            RunFromTheStart(slot);
        }
        catch (ScriptFault fault)
        {
            Faults.Add((slot, fault.Message));
            return;
        }
        _active.Add(slot);
    }

    private static bool HasScript(IReadOnlyList<DialogueScript> scripts, int number) => number > 0 && number < scripts.Count && scripts[number].Code.Length > 0;

    // LoadNPC_'s record: the dialogue facts zeroed (its talker -1, no member greeted, busy or waiting, its greeting reach 4,096), the D6NPC.DAT record's purse, stock
    // records and percents, the creature's four loot words cleared (an NPC's treasure is its stock), the stock rolled (LoadNPCInventory_'s C#), the script, the
    // farewell reach
    // orig: LoadNPC_ (npc.c); its record (number, purse, lists, percents, handlers -1, idle 30 s) and NPCLoadCode_'s script
    // the facts were zeroed by the level's load only, so an NPC an encounter made had none and fought as a monster instead of greeting
    private void LoadNpc(StartingGame start, int slot)
    {
        var c = _table[slot];
        c.Npc = new NpcFacts(Nobody, 0);
        Array.Clear(c.NpcGreeted);
        Array.Clear(c.NpcBusyFor);
        Array.Clear(c.NpcWait);
        c.NpcGreetRange = LoadedGreetRange;
        var record = c.Species < start.NpcRecords.Count ? start.NpcRecords[c.Species] : default;
        c.Mind = new NpcMind
        {
            Number = c.Species, Script = c.Species < start.NpcScripts.Count ? NpcScriptFixes.For(c.Species, start.NpcScripts[c.Species], start.GameRules) : new DialogueScript([], ScriptStrings.Empty, ScriptStrings.Empty), Purse = record.Gold, StockRecord = record.StockRecord, ReservedRecord = record.ReservedRecord,
            SellPercent = record.SellPercent, BuyPercent = record.BuyPercent,
        };
        // orig: LoadNPC_ (npc.c); its loop: the words at +0x130 to +0x136, before LoadNPCInventory_
        Array.Clear(c.Loot);
        if (record.StockRecord > 0 || record.ReservedRecord > 0)
        {
            Trade.LoadStock(c, TreasureRecord(start, record.StockRecord), TreasureRecord(start, record.ReservedRecord));
        }
        c.NpcByeRange = LoadedByeRange;
    }

    // NpcInitNPC_'s run: the NPC is the running one, no talk string, member 0, its script from the start (ExecuteCode_'s C#)
    // orig: NpcInitNPC_ (npc.c); as the original behaves: _NPCI, _gTalkString 0, _NPCNUM, _codex 0, _PCNUM 0, _code, then ExecuteCode_
    private void RunFromTheStart(int slot)
    {
        Npc.Npc = slot;
        Npc.NpcNumber = _table[slot].Species;
        Npc.TalkString = null;
        Dialogue.Member = 0;
        Dialogue.Cursor.Code = _table[slot].Mind!.Script.Code;
        Dialogue.Cursor.Pc = 0;
        Machine.Run();
    }

    // a treasure record of D6TREAS.DAT, null for 0 or less (LoadNPCInventory_ skips it)
    private static IReadOnlyList<TreasureEntry>? TreasureRecord(StartingGame start, int record) =>
        record > 0 && record < start.TreasureRecords.Count ? start.TreasureRecords[record] : null;

    /// <summary>
    /// The frame's run of the NPCs (<c>NpcUpdate_</c> from its second loop: <see cref="NpcConversation.RunFrame"/>). The members' clocks (its
    /// first loop) are <see cref="NpcTimers"/>, run by the frame before; the message queue (<c>CheckNpcMsgQueue_</c>, <see cref="NpcMessages.Check"/>) runs at
    /// the frame's end (it ran here, so a message started one frame early).
    /// </summary>
    // orig: NpcUpdate_ (npc.c); called by D6ProcessSystem_
    // DIVERGENCE: a ScriptFault (D6Err_, fatal in the original) stops the NPC it came from (listed in Faults); the NPCs after it run in the next frame
    public void Frame(int frameMs)
    {
        var steered = _steered();
        Messages.Steered = steered;
        Messages.LocalPlayer = Npc.Record(steered).Player;
        try
        {
            Conversation.RunFrame(_active, frameMs);
        }
        catch (ScriptFault fault)
        {
            Faults.Add((Npc.Npc, fault.Message));
            _active.Remove(Npc.Npc);
        }
    }

    /// <summary>
    /// A member says what it typed, or the word it picked: to the nearest NPC that talks with it (within 16,384 units), else to the nearest that
    /// could (within 6,144); a living NPC hears it as a talk act (9) with the word and the text, else the member's own line goes to the dialog window. The text
    /// typed and the word picked are cleared, the panel drawn again. A click on an NPC in the talk mode names it: it is the one spoken to, at any distance.
    /// </summary>
    // orig: SendTalk_ (d6spoke.c); InputKeyStr_ names no NPC (-1), ProcessAction_ the one clicked
    // orig: NetMsg_NPCTLK_, ProcMsgNPCTLK_ (network.c)
    // orig: PCLocalMsg_ (npc.c), UpperCaseName_ (langutil.c); as the original behaves
    // An NPC's state word (+0x20A) 0 or 2 can be talked to; one of 3 or more does not hear it. PCChatMsg_ is the network's
    public void SendTalk(int member, Screens.MemberLexicon lexicon, int named = NoNpc)
    {
        var selected = lexicon.Selected[member];
        if (selected == Screens.MemberLexicon.None && lexicon.Typed.Count == 0)
        {
            return;
        }
        var npc = named != NoNpc ? named : NearestToTalk(member);
        var word = lexicon.Typed.Count > 0 ? lexicon.FindTyped(npc, lexicon.Typed) : selected;
        if (npc != NoNpc && _table[npc].Species != 0 && _table[npc].DeathState < DeathStates.Dead)
        {
            Heard(npc, member, word, [.. lexicon.Typed]);
        }
        else
        {
            SayLocally(member, word, lexicon);
        }
        lexicon.Said(member);
    }

    private const int NoNpc = -1, MostTalkActs = 15;
    private const float TalkingRange = 16384f, NearRange = 6144f;

    // the NPC nearest the member that talks with it (within 16,384), else the nearest of the others (within 6,144)
    private int NearestToTalk(int member)
    {
        int talking = NoNpc, near = NoNpc;
        float talkingBest = TalkingRange, nearBest = NearRange;
        foreach (var npc in _active)
        {
            var c = _table[npc];
            if (c.DeathState is not (0 or 2))
            {
                continue;
            }
            var d = VectorMath.Delta(_world.CreatureObjects[member].CollisionBase, _world.CreatureObjects[npc].CollisionBase);
            var distance = (float)X87.Sqrt(VectorMath.Dot(d, d));
            if (c.NpcGreeted[member] != 0)
            {
                if (distance < talkingBest)
                {
                    talkingBest = distance;
                    talking = npc;
                }
            }
            else if (distance < nearBest)
            {
                nearBest = distance;
                near = npc;
            }
        }
        return talking != NoNpc ? talking : near;
    }

    // ProcMsgNPCTLK_: a talk act (9) while fewer than 15 wait: the member, -1, the word, a copy of the text
    private void Heard(int npc, int member, int word, byte[] text)
    {
        var c = _table[npc];
        if (c.NpcActionCount >= MostTalkActs)
        {
            return;
        }
        c.NpcActions[c.NpcActionCount++] = new NpcAction(unchecked((short)member), TalkAct, -1) { Extra = unchecked((short)word), Talk = text };
    }

    // PCLocalMsg_: "name: Text" with the dialog's colours (10 for the name, 1 for the text), the text's words capitalised where it lies (a keyword's own text
    // keeps its capitals), "..." unless the line ends in a full stop, a question mark or an exclamation mark; it joins the message queue
    private void SayLocally(int member, int word, Screens.MemberLexicon lexicon)
    {
        var text = word == Screens.MemberLexicon.None ? lexicon.Typed.ToArray() : lexicon.Keys.Key(word);
        Capitalise(text);
        if (word == Screens.MemberLexicon.None)
        {
            lexicon.Typed.Clear();
            lexicon.Typed.AddRange(text);
        }
        MemberSpeaks(member, text);
    }

    /// <summary>
    /// A member's own line goes to the dialog window: "name: " in the member's colour (10) with its words' first letters capitals, the text in colour 1,
    /// "..." unless the text ends in a full stop, a question mark or an exclamation mark.
    /// </summary>
    // orig: PCLocalMsg_ (npc.c); as the original behaves: SetDialogStringColor_ 10, MyName_, ": ", SetDialogStringColor_ 1, UpperCaseName_ of that, the text,
    // then DisplayLocalMsg_(line, -1, member, 0, 0, -1, 0, 0)
    public void MemberSpeaks(int member, byte[] text)
    {
        var prefix = new List<byte> { NameColour };
        prefix.AddRange(System.Text.Encoding.Latin1.GetBytes(_name(member)));
        prefix.AddRange(": "u8.ToArray());
        prefix.Add(TextColour);
        var named = prefix.ToArray();
        Capitalise(named);
        byte[] line = [.. named, .. text];
        if (line.Length > 0 && line[^1] is not ((byte)'.' or (byte)'?' or (byte)'!'))
        {
            line = [.. line, .. "..."u8];
        }
        Local.Display(line, NoNpc, member, 0, 0, -1, 0, 0);
    }

    private const byte NameColour = 10, TextColour = 1;

    /// <summary>The first letter of each word made a capital, in place: a word starts after any character but a letter or an apostrophe.</summary>
    // orig: UpperCaseName_ (langutil.c); C# (NpcReplyText.UpperCaseName: one rule for the member's said line and its answer)
    public static void Capitalise(byte[] text) => NpcReplyText.UpperCaseName(text);

    /// <summary>
    /// What the answer lines list, and what kind of list it is: the answers of the steered member's question; the trade is the shop mode's
    /// (<see cref="TradeList"/>), the talk's keywords are the talk's own.
    /// </summary>
    public (NpcChoiceKind Kind, IReadOnlyList<string> Texts) Choices()
    {
        Build();
        return (_kind, _choices.Select(c => c.Text).ToArray());
    }

    /// <summary>The player picks entry <paramref name="index"/> (0 the first) of <see cref="Choices"/>. False when there is no such entry.</summary>
    public bool Pick(int index)
    {
        Build();
        if (index < 0 || index >= _choices.Count)
        {
            return false;
        }
        _choices[index].Pick();
        return true;
    }

    /// <summary>The player picks answer <paramref name="index"/> (0 the first) of the waiting question: <c>NPCOpReply_</c>'s C#. False with none waiting.</summary>
    // orig: NPCOpReply_ (npc.c), ProcessLexicon_ (d6spoke.c); the interface's reply button calls this (ClassicInterface).
    public bool Choose(int index)
    {
        if (Replies is not { } r || index < 0 || index >= r.Answers.Count)
        {
            return false;
        }
        var reply = Messages.Replies[r.Member];
        Messages.OpReply(r.Npc, r.Member, reply.Extra, index, reply.Response);
        return true;
    }

    // the list of the moment, each entry with what picking it does
    private void Build()
    {
        _choices.Clear();
        var steered = _steered();
        if (Replies is { } r && r.Member == steered)
        {
            _kind = NpcChoiceKind.Answers;
            for (var i = 0; i < r.Answers.Count && i < MostChoices; i++)
            {
                var answer = i;
                _choices.Add((r.Answers[i], () => Choose(answer)));
            }
            return;
        }
        _kind = NpcChoiceKind.None;
    }

    /// <summary>
    /// A member's click on the NPC in the shop mode: a member idle or walking, at an NPC in use with its record, buys the entry shown (list 0) or sells it
    /// (list 1); a deal plays the member's giving set (0x2F) as its action 15. The list is made again.
    /// </summary>
    // orig: OpBuySellItem_ (combat.c), ScrollShopOption_ (d6spoke.c); as the original behaves: Anim_Ready_(member, 0x2F) before the deal,
    // NPCSellItem_ for the sell byte, else NPCBuyItem_; a deal sets +0x108 and +0x10A to 15, +0x10C to +0xF8, +0x10E to the set, then IntrMonsterAnimSet_
    // with Anim_Ready_ again; the list is then scrolled by 0
    public void TradeEntry(int member, int npc, int tradeByte, int item)
    {
        if (item < 0)
        {
            return;
        }
        if (member >= 0 && npc != NoNpc && _table[npc].InUse != 0 && _table[member].Action is CreatureAction.Ready or CreatureAction.Walking
            && _table[npc].Npc is not null)
        {
            var set = Animations?.ReadyAnimation(member, DealSequence) ?? 0;
            var dealt = tradeByte != 0 ? Trade.Sell(npc, member, item) : Trade.Buy(npc, member, item);
            Done(dealt);
            if (dealt && Animations is { } sets)
            {
                var c = _table[member];
                (c.Action, c.ActionArg, c.Gait, c.ActionAnimation) = (DealAction, (short)DealAction, (short)c.CurrentItem, (short)set);
                sets.PlayAnimation(member, set, sets.ReadyAnimation(member, DealSequence), -1, -1);
            }
        }
        TradeList.Scroll(member, 0);
    }

    private const int DealSequence = 0x2F;
    private const ushort DealAction = 15;

    /// <summary>The creatures' animation sets (the deal's), set by the walk; null plays none.</summary>
    public Creatures.IAnimationSets? Animations { get; set; }

    private void Done(bool traded)
    {
        if (traded)
        {
            Trades++;
        }
    }

    // an item kind's name, up to its first zero
    /// <summary>An item kind's name, up to its first zero (the trade's offers and lines).</summary>
    public string KindName(int kind)
    {
        if (kind <= 0 || kind >= _kinds.Count)
        {
            return $"item {kind}";
        }
        var name = _kinds[kind].Name;
        var end = Array.IndexOf(name, (byte)0);
        return System.Text.Encoding.Latin1.GetString(name, 0, end < 0 ? name.Length : end);
    }

    internal string Name(int slot) => _name(slot);
}

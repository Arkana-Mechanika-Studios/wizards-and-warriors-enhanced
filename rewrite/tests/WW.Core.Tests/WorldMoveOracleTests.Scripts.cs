using WW.Content.Events;
using WW.Content.Scripts;
using WW.Content.Tests;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>
/// Stream version 20: the script machines of the NPCs and the events are composed in the recording test. The frame's <c>CheckEvents_</c> runs
/// <see cref="EventChecks"/> with the 51 instructions' table (<see cref="EventInstructions"/>), its <c>CheckNpcMsgQueue_</c> runs <see cref="NpcMessages"/>,
/// and <c>NpcUpdate_</c>'s second half runs <see cref="NpcConversation.RunFrame"/> over <see cref="NpcMachine"/>; each call they make to code that is not C#
/// is the original's recorded callee (FightCallees.g.cs, a study tool's SCRIPTS), and what is C# elsewhere (the fight, the creatures' decisions) is
/// that C#. Their state is mapped to the original's memory field by field (<see cref="MemField"/>, the fight's mechanism): the globals of npc.c and
/// events.c and their heap records (the NPC records, the event tables' records, the talk texts) come as memory words in the change lists
/// (turnoracle.c, mregions and diff_script_blocks), are taken when code that is not C# wrote them, and are compared at each frame's end. The state another
/// part of the game owns (the party's order, the steered member, the frame's milliseconds) is given to the scripts before each call, as the game's
/// composition would.
/// </summary>
// new: the recording test's composition of WW.Core.Scripts, WW.Core.Events and Items.NpcTrade
public sealed partial class WorldMoveOracleTests
{
    private const uint NpcRecordBase = 0x118;
    private const int NpcRecordBytes = 0x40C, TalkBytes = 64;

    /// <summary>The composed script machines.</summary>
    private sealed class ScriptParts
    {
        public required DialogueTalk Dialogue;
        public required NpcTalk Npc;
        public required NpcActs Acts;
        public required NpcMachine Machine;
        public required NpcConversation Conversation;
        public required NpcMessages Messages;
        public required NpcTrade Trade;
        public required Lexicon Lexicon;
        public required EventWorld Events;
        public required EventDeedState Deeds;
        public required EventMachine EventMachine;
        public required EventChecks Checks;
        public required IReadOnlyList<DialogueScript> Scripts;
        public readonly Dictionary<int[], uint> DataAddress = new(ReferenceEqualityComparer.Instance);
        public readonly Dictionary<uint, int[]> DataAt = [];
        public required int[] BspFirst;     // the object numbers' arrays EventWorld.Ids reads (gBspObjFirst, gOBJTag)
        public required int[] Tags;
    }

    private sealed partial class Replay
    {
        private ScriptParts? _scripts;
        private readonly Dictionary<Creature, uint> _npcRecordAt = new(ReferenceEqualityComparer.Instance);
        // the NPC records' fields as bound: a record the game frees and allocates again elsewhere is bound again at the next composed call
        private readonly Dictionary<Creature, (uint At, List<MemField> Fields)> _mindBound = new(ReferenceEqualityComparer.Instance);
        public long ScriptCalls, ScriptFieldCount, MindFieldCount;
        public readonly SortedDictionary<string, long> ScriptReached = new(StringComparer.Ordinal);

        /// <summary>Stream version 20 has the script machines' brackets.</summary>
        private bool ScriptsComposed => _in.Version >= 20;

        private ScriptParts Scripts => _scripts ??= MakeScripts();

        private static readonly Lazy<IReadOnlyList<byte[]>> NpcPak = new(() =>
        {
            var path = GameFiles.Directory is { } dir && File.Exists(Path.Combine(dir, DialoguePak.NpcFile)) ? Path.Combine(dir, DialoguePak.NpcFile) : throw new Mismatch("harness: no NPCDATA.PAK in the game copy");
            return DialoguePak.Slots(File.ReadAllBytes(path), DialoguePak.NpcSlots, DialoguePak.NpcFile);
        });

        private static readonly Lazy<ushort[]> EventCodeFile = new(() =>
        {
            var path = GameFiles.Directory is { } dir && File.Exists(Path.Combine(dir, "EVENTS.COD")) ? Path.Combine(dir, "EVENTS.COD") : throw new Mismatch("harness: no EVENTS.COD in the game copy");
            return EventCodeWords.Read(File.ReadAllBytes(path));
        });

        /// <summary>Notes where a creature's NPC record is (the slot field Ref.Npc): the scripts map its words there.</summary>
        private void NoteNpcRecord(Creature c, uint at)
        {
            if (at == 0)
            {
                _npcRecordAt.Remove(c);
            }
            else
            {
                _npcRecordAt[c] = at;
            }
        }

        private ScriptParts MakeScripts()
        {
            var fight = Fight;
            var deeds = Deeds;
            var spoke = (int)_fmem.Read(0x5D27DC, 4);
            var states = new WorldStates(_worldStates, spoke);
            // one state where the original has one memory: the NPCs' life states and the experience owed are the fight's (KillBook)
            var dialogue = new DialogueTalk(_partyRecords, states, fight.Book.NpcStatus);
            var npc = new NpcTalk(dialogue, _table, _world, _partyRecords, fight.Book.ExperienceOwed);
            var slots = NpcPak.Value;
            var scripts = Enumerable.Range(0, DialoguePak.Npcs).Select(n => DialoguePak.Npc(slots, n)).ToArray();
            var lexicon = LexiconReader.Read(slots[0], DialoguePak.NpcFile);
            var acts = new NpcActs(npc, this);
            var machine = new NpcMachine(npc, acts, _walkRandom, this);
            var conversation = new NpcConversation(npc, machine, acts, lexicon, this);
            var messages = new NpcMessages(npc, this, fight.Book.ReplyOpen, fight.Book.ReplyFrom);   // one state: PCReply's first two words are the fight's
            var trade = new NpcTrade(npc, ItemKinds.Value, null!, _walkRandom, this);
            var bspFirst = new int[16];
            var tags = new int[0x5000 / 4];
            var events = MakeEventWorld(states, bspFirst, tags);
            var eventDeeds = new EventDeedState { PanelDirty = _motion.PanelDirty };
            var instructions = new EventInstructions(events, eventDeeds, _partyRecords, new LevelObjects(), ItemKinds.Value, _walkRandom, this, this);
            var eventMachine = new EventMachine(events, null, instructions);
            var parts = new ScriptParts
            {
                Dialogue = dialogue, Npc = npc, Acts = acts, Machine = machine, Conversation = conversation, Messages = messages, Trade = trade, Lexicon = lexicon,
                Events = events, Deeds = eventDeeds, EventMachine = eventMachine, Checks = new EventChecks(events, eventMachine, new EventQueueRunner(events, eventMachine)),
                Scripts = scripts, BspFirst = bspFirst, Tags = tags,
            };
            _scripts = parts;
            var fields = BuildScriptFields(parts);
            foreach (var f in fields)
            {
                f.Set(_fmem.Read(f.At, f.Size));
                IndexField(f);
            }
            _fightFields!.AddRange(fields);
            ScriptFieldCount = fields.Count;
            BindMinds(parts);
            return parts;
        }

        /// <summary>The NPC records' script half (NpcMind) and the acts' words beyond the table's fields, bound where each record is now.</summary>
        private void BindMinds(ScriptParts p)
        {
            foreach (var (c, (at, fields)) in _mindBound.ToArray())
            {
                if (_npcRecordAt.GetValueOrDefault(c) == at)
                {
                    continue;
                }
                foreach (var f in fields)
                {
                    _fightFields!.Remove(f);
                    for (var w = f.At & ~3u; w < f.At + (uint)f.Size; w += 4)
                    {
                        _fieldsByWord.GetValueOrDefault(w)?.Remove(f);
                    }
                }
                _mindBound.Remove(c);
                c.Mind = null;
                Reached("an NPC record bound again (moved or freed)");
            }
            foreach (var (c, at) in _npcRecordAt)
            {
                if (_mindBound.ContainsKey(c))
                {
                    continue;
                }
                var fields = new List<MemField>();
                c.Mind = null;
                AddMindFields(fields, p, c, at);
                foreach (var f in fields)
                {
                    f.Set(_fmem.Read(f.At, f.Size));
                    IndexField(f);
                }
                _fightFields!.AddRange(fields);
                _mindBound[c] = (at, fields);
                MindFieldCount += fields.Count;
            }
        }

        private EventWorld MakeEventWorld(WorldStates states, int[] first, int[] tags)
        {
            var w = new EventWorld(new EventCode(EventCodeFile.Value), states, _table, _world, new ObjectIds(first, tags), this);
            int Count(uint at) => Math.Max(0, (int)_fmem.Read(at, 4)) + 1;
            w.Triggers = [.. Enumerable.Range(0, Count(0x96AB58)).Select(_ => new EventTrigger())];
            w.BoundAreas = [.. Enumerable.Range(0, Count(0x96AB54)).Select(_ => new BoundArea())];
            w.Specials = [.. Enumerable.Range(0, Count(0x96AB5C)).Select(_ => new EventSpecial())];
            var switches = 0;
            for (var i = 0; i < 300; i++)
            {
                switches = _fmem.Read(0x96A6A0 + 4 * (uint)i, 4) != 0 ? i + 1 : switches;
            }
            w.Switches = [.. Enumerable.Range(0, Math.Max(1, switches)).Select(_ => new EventSwitch())];
            return w;
        }

        // ---- the scripts' fields in the original's memory ----

        private List<MemField> BuildScriptFields(ScriptParts p)
        {
            var list = new List<MemField>();
            void Add(string name, uint at, int size, Func<uint> get, Action<uint> set) => list.Add(new MemField("scripts: " + name, at, size, get, set));
            void S16(string name, uint at, Func<short> get, Action<short> set) => Add(name, at, 2, () => U(get()), v => set((short)v));
            void I32(string name, uint at, Func<int> get, Action<int> set) => Add(name, at, 4, () => (uint)get(), v => set((int)v));
            // a list's entry: beyond the C#'s count the original's bytes are stale, so the entry reads as the original and a write there is kept by the count's
            void Entry(string name, uint at, int size, Func<bool> live, Func<uint> get, Action<uint> set) => Add(name, at, size, () => live() ? get() : _fmem.Read(at, size), v =>
            {
                if (live())
                {
                    set(v);
                }
            });

            // npc.c: the running NPC and its talk (NpcTalk)
            var n = p.Npc;
            I32("NPCI", 0x908038, () => n.Npc, v => n.Npc = v);
            I32("NPCNUM", 0x908030, () => n.NpcNumber, v => n.NpcNumber = v);
            I32("gTalkKey", 0x908028, () => n.TalkKey, v => n.TalkKey = v);
            I32("genResponseFlag", 0x908270, () => n.Answering, v => n.Answering = v);
            I32("gNpcStopTime", 0x5D9134, () => n.StopTime, v => n.StopTime = v);
            Add("gTalkString", 0x908020, 4, () => TextWord(n.TalkString, 0x908020), v => n.TalkString = Text(v));
            for (var i = 0; i < NpcTalk.NpcCount; i++)
            {
                var k = i;
                Add($"gNpcMBits[{k}]", 0x907D60 + 4 * (uint)k, 4, () => n.MindBits[k], v => n.MindBits[k] = v);
            }
            // the dialogue's shared state (DialogueTalk)
            var d = p.Dialogue;
            I32("codex", 0x90803C, () => d.Cursor.Pc, v => d.Cursor.Pc = v);
            I32("PCNUM", 0x908048, () => d.Member, v => d.Member = v);
            I32("ACTITEM", 0x908024, () => d.ActItem, v => d.ActItem = v);
            I32("ACTGOLD", 0x908034, () => d.ActGold, v => d.ActGold = v);
            I32("gCodeReply", 0x90804C, () => d.Reply, v => d.Reply = v);
            I32("replyx", 0x90825C, () => d.ReplyCount, v => d.ReplyCount = v);
            for (var i = 0; i < DialogueTalk.Branches; i++)
            {
                var k = i;
                S16($"Branch[{k}]", 0x906618 + 2 * (uint)k, () => d.Branch[k], v => d.Branch[k] = v);
            }
            // the message queue (NpcMessages): its count, the eight arrays side by side, the awaited ids, the members' replies
            var m = p.Messages;
            I32("npcMsgIDX", 0x5D9288, () => m.Queue.Count, v => Resize(m.Queue, (uint)v, 129, k => MessageFrom(k)));
            I32("gDialogQueueTimer", 0x5F0C60, () => _dialogTimer, v => _dialogTimer = v);
            I32("gNpcMsgDialogFlag", 0x5D9290, () => m.Speaking ? 1 : 0, v => m.Speaking = v != 0);
            for (var i = 0; i < 129; i++)
            {
                var k = i;
                bool Live() => k < m.Queue.Count;
                Entry($"npcMsg[{k}]", 0x908A88 + 4 * (uint)k, 4, Live, () => TextWord(m.Queue[k].Text, 0x908A88 + 4 * (uint)k), v => m.Queue[k].Text = Text(v));
                Entry($"npcMsgNPCIDX[{k}]", 0x908C8C + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Npc, v => m.Queue[k].Npc = (int)v);
                Entry($"npcMsgNPCMDR[{k}]", 0x908884 + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Resume, v => m.Queue[k].Resume = (int)v);
                Entry($"npcMsgPCNUM[{k}]", 0x908680 + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Member, v => m.Queue[k].Member = (int)v);
                Entry($"npcMsgNPCQA[{k}]", 0x908E90 + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Answers, v => m.Queue[k].Answers = (int)v);
                Entry($"npcMsgMSGNUM[{k}]", 0x90847C + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Line, v => m.Queue[k].Line = (int)v);
                Entry($"npcMsgRSPNUM[{k}]", 0x908058 + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Response, v => m.Queue[k].Response = (int)v);
                Entry($"npcMsgMSGID[{k}]", 0x908274 + 4 * (uint)k, 4, Live, () => (uint)m.Queue[k].Id, v => m.Queue[k].Id = (int)v);
            }
            for (var i = 0; i < NpcMessages.IdCount; i++)
            {
                var k = i;
                I32($"gMsgID[{k}]", 0x907560 + 4 * (uint)k, () => m.Ids[k], v => m.Ids[k] = v);
                I32($"gMsgIDNPC[{k}]", 0x907960 + 4 * (uint)k, () => m.IdNpcs[k], v => m.IdNpcs[k] = v);
            }
            for (var i = 0; i < Party.Size; i++)
            {
                var r = m.Replies[i];
                var at = 0x6B38B8 + 12 * (uint)i;
                S16($"PCReply[{i}].Waiting", at, () => r.Waiting, v => r.Waiting = v);
                S16($"PCReply[{i}].Npc", at + 2, () => r.Npc, v => r.Npc = v);
                S16($"PCReply[{i}].Answers", at + 4, () => r.Answers, v => r.Answers = v);
                S16($"PCReply[{i}].Extra", at + 6, () => r.Extra, v => r.Extra = v);
                S16($"PCReply[{i}].Response", at + 8, () => r.Response, v => r.Response = v);
            }
            AddEventFields(list, p);
            return list;
        }

        private void AddMindFields(List<MemField> list, ScriptParts p, Creature c, uint r)
        {
            var mind = c.Mind ??= new NpcMind();
            mind.Number = (int)_fmem.Read(r + 0x1C, 4);
            mind.Script = mind.Number >= 0 && mind.Number < p.Scripts.Count ? p.Scripts[mind.Number] : mind.Script;
            var who = $"scripts: npc record of slot {Enumerable.Range(0, CreatureTable.Slots).First(i => ReferenceEquals(_table[i], c))} ";
            void Add(string name, uint at, int size, Func<uint> get, Action<uint> set) => list.Add(new MemField(who + name, r + at, size, get, set));
            void S16(string name, uint at, Func<short> get, Action<short> set) => Add(name, at, 2, () => U(get()), v => set((short)v));
            void I32(string name, uint at, Func<int> get, Action<int> set) => Add(name, at, 4, () => (uint)get(), v => set((int)v));
            void B8(string name, uint at, Func<byte> get, Action<byte> set) => Add(name, at, 1, () => get(), v => set((byte)v));
            I32("Number", 0x1C, () => mind.Number, v => mind.Number = v);
            I32("Purse", 0x20, () => mind.Purse, v => mind.Purse = v);
            for (var i = 0; i < NpcMind.FlagCount; i++)
            {
                var k = i;
                S16($"Flags[{k}]", 0x24 + 2 * (uint)k, () => mind.Flags[k], v => mind.Flags[k] = v);
            }
            B8("RunState", 0x64, () => mind.RunState, v => mind.RunState = v);
            B8("Trade", 0x66, () => mind.Trade, v => mind.Trade = v);
            S16("StockRecord", 0x68, () => mind.StockRecord, v => mind.StockRecord = v);
            S16("ReservedRecord", 0x6A, () => mind.ReservedRecord, v => mind.ReservedRecord = v);
            for (var i = 0; i < NpcMind.SellCount; i++)
            {
                var k = i;
                S16($"SellList[{k}]", 0x9C + 2 * (uint)k, () => mind.SellList[k], v => mind.SellList[k] = v);
            }
            S16("SellPercent", 0xAC, () => mind.SellPercent, v => mind.SellPercent = v);
            S16("BuyPercent", 0xAE, () => mind.BuyPercent, v => mind.BuyPercent = v);
            I32("Present", 0xBC, () => mind.Present, v => mind.Present = v);
            I32("IdleSeconds", 0xF0, () => mind.IdleSeconds, v => mind.IdleSeconds = v);
            I32("Leaving.Count", 0xF4, () => mind.Leaving.Count, v => Resize(mind.Leaving, (uint)v, 6, k => (byte)_fmem.Read(r + 0xF8 + (uint)k, 1)));
            for (var i = 0; i < 6; i++)
            {
                var k = i;
                Add($"Leaving[{k}]", 0xF8 + (uint)k, 1, () => k < mind.Leaving.Count ? mind.Leaving[k] : _fmem.Read(r + 0xF8 + (uint)k, 1), v =>
                {
                    if (k < mind.Leaving.Count)
                    {
                        mind.Leaving[k] = (byte)v;
                    }
                });
            }
            for (var i = 0; i < mind.Handlers.Length; i++)
            {
                var k = i;
                S16($"Handlers[{k}]", 0xFE + 2 * (uint)k, () => mind.Handlers[k], v => mind.Handlers[k] = v);
            }
            I32("YieldMark", 0x120, () => mind.YieldMark, v => mind.YieldMark = v);
            I32("Waits.Count", 0x2E8, () => mind.Waits.Count, v => Resize(mind.Waits, (uint)v, NpcMind.QueueSize, k => WaitFrom(r + 0x2EC + 0x12 * (uint)k)));
            for (var i = 0; i < NpcMind.QueueSize; i++)
            {
                var k = i;
                var e = 0x2EC + 0x12 * (uint)k;
                bool Live() => k < mind.Waits.Count;
                uint Orig(uint at, int size) => _fmem.Read(r + at, size);
                Add($"Waits[{k}].Member", e, 2, () => Live() ? U(mind.Waits[k].Member) : Orig(e, 2), v => { if (Live()) { mind.Waits[k].Member = (short)v; } });
                Add($"Waits[{k}].Kind", e + 2, 2, () => Live() ? U(mind.Waits[k].Kind) : Orig(e + 2, 2), v => { if (Live()) { mind.Waits[k].Kind = (short)v; } });
                Add($"Waits[{k}].Resume", e + 4, 2, () => Live() ? U(mind.Waits[k].Resume) : Orig(e + 4, 2), v => { if (Live()) { mind.Waits[k].Resume = (short)v; } });
                Add($"Waits[{k}].MsLeft", e + 6, 4, () => Live() ? (uint)mind.Waits[k].MsLeft : Orig(e + 6, 4), v => { if (Live()) { mind.Waits[k].MsLeft = (int)v; } });
            }
            // the acts' resume, extra word and text (by, act and argument are the table's slot fields)
            for (var i = 0; i < c.NpcActions.Length; i++)
            {
                var k = i;
                var e = 0x208 + 14 * (uint)k;
                S16($"Actions[{k}].Resume", e + 4, () => c.NpcActions[k].Resume, v => c.NpcActions[k] = c.NpcActions[k] with { Resume = v });
                S16($"Actions[{k}].Extra", e + 8, () => c.NpcActions[k].Extra, v => c.NpcActions[k] = c.NpcActions[k] with { Extra = v });
                Add($"Actions[{k}].Talk", e + 0xA, 4, () => TextWord(c.NpcActions[k].Talk, r + e + 0xA), v => c.NpcActions[k] = c.NpcActions[k] with { Talk = Text(v) });
            }
        }

        private void AddEventFields(List<MemField> list, ScriptParts p)
        {
            var w = p.Events;
            void Add(string name, uint at, int size, Func<uint> get, Action<uint> set) => list.Add(new MemField("scripts: " + name, at, size, get, set));
            void S16(string name, uint at, Func<short> get, Action<short> set) => Add(name, at, 2, () => U(get()), v => set((short)v));
            void I32(string name, uint at, Func<int> get, Action<int> set) => Add(name, at, 4, () => (uint)get(), v => set((int)v));
            void B8(string name, uint at, Func<byte> get, Action<byte> set) => Add(name, at, 1, () => get(), v => set((byte)v));
            void F32(string name, uint at, Func<float> get, Action<float> set) => Add(name, at, 4, () => BitConverter.SingleToUInt32Bits(get()), v => set(BitConverter.UInt32BitsToSingle(v)));
            // the object numbers (gBspObjFirst, gOBJTag): read by the event code, written by the level's load and the object code
            var (first, tags) = (p.BspFirst, p.Tags);
            for (var i = 0; i < first.Length; i++)
            {
                var k = i;
                I32($"gBspObjFirst[{k}]", 0x9136B8 + 4 * (uint)k, () => first[k], v => first[k] = v);
            }
            for (var i = 0; i < tags.Length; i++)
            {
                var k = i;
                I32($"gOBJTag[{k}]", 0x91EA98 + 4 * (uint)k, () => tags[k], v => tags[k] = v);
            }
            // the event tables' records, at the addresses the tables point at
            for (var t = 1; t < w.Triggers.Length; t++)
            {
                var at = _fmem.Read(0x9613A0 + 4 * (uint)t, 4);
                if (at == 0)
                {
                    continue;
                }
                var trig = w.Triggers[t];
                p.DataAddress[trig.Data] = at + 0x38;
                p.DataAt[at + 0x38] = trig.Data;
                var who = $"Trigger[{t}].";
                I32(who + "Code", at + 0x28, () => trig.Code, v => trig.Code = v);
                S16(who + "WatchedState", at + 0x2E, () => trig.WatchedState, v => trig.WatchedState = v);
                B8(who + "Armed", at + 0x30, () => trig.Armed, v => trig.Armed = v);
                B8(who + "LastSeen", at + 0x31, () => trig.LastSeen, v => trig.LastSeen = v);
                B8(who + "OneShot", at + 0x32, () => trig.OneShot, v => trig.OneShot = v);
                B8(who + "Mode", at + 0x34, () => trig.Mode, v => trig.Mode = v);
                for (var i = 0; i < EventTrigger.DataWords; i++)
                {
                    var k = i;
                    I32(who + $"Data[{k}]", at + 0x38 + 4 * (uint)k, () => trig.Data[k], v => trig.Data[k] = v);
                }
            }
            for (var b = 1; b < w.BoundAreas.Length; b++)
            {
                var at = _fmem.Read(0x96A2A0 + 4 * (uint)b, 4);
                if (at == 0)
                {
                    continue;
                }
                var area = w.BoundAreas[b];
                var who = $"BoundArea[{b}].";
                S16(who + "State", at, () => area.State, v => area.State = v);
                S16(who + "Trigger", at + 4, () => area.Trigger, v => area.Trigger = v);
                B8(who + "Armed", at + 6, () => area.Armed, v => area.Armed = v);
                B8(who + "Inside", at + 7, () => area.Inside, v => area.Inside = v);
                B8(who + "OneShot", at + 8, () => area.OneShot, v => area.OneShot = v);
                B8(who + "Watch", at + 9, () => (byte)area.Watch, v => area.Watch = v <= 5 ? (BoundAreaWatch)v : (BoundAreaWatch)99);
                F32(who + "Min.X", at + 0xC, () => area.Min.X, v => area.Min = area.Min with { X = v });
                F32(who + "Min.Y", at + 0x10, () => area.Min.Y, v => area.Min = area.Min with { Y = v });
                F32(who + "Min.Z", at + 0x14, () => area.Min.Z, v => area.Min = area.Min with { Z = v });
                F32(who + "Max.X", at + 0x18, () => area.Max.X, v => area.Max = area.Max with { X = v });
                F32(who + "Max.Y", at + 0x1C, () => area.Max.Y, v => area.Max = area.Max with { Y = v });
                F32(who + "Max.Z", at + 0x20, () => area.Max.Z, v => area.Max = area.Max with { Z = v });
                I32(who + "ObjectId", at + 0x24, () => area.ObjectId, v => area.ObjectId = v);
            }
            for (var s = 1; s < w.Specials.Length; s++)
            {
                var at = _fmem.Read(0x961BA0 + 4 * (uint)s, 4);
                if (at == 0)
                {
                    continue;
                }
                var sp = w.Specials[s];
                var who = $"Special[{s}].";
                S16(who + "State", at, () => sp.State, v => sp.State = v);
                S16(who + "Trigger", at + 4, () => sp.Trigger, v => sp.Trigger = v);
                B8(who + "Kind", at + 6, () => (byte)sp.Kind, v => sp.Kind = (SpecialKind)v);
                B8(who + "Armed", at + 7, () => sp.Armed, v => sp.Armed = v);
                B8(who + "Unknown8", at + 8, () => sp.Unknown8, v => sp.Unknown8 = v);
                B8(who + "OneShot", at + 9, () => sp.OneShot, v => sp.OneShot = v);
                for (var i = 0; i < 4; i++)
                {
                    var k = i;
                    I32(who + $"Arguments[{k}]", at + 0xC + 4 * (uint)k, () => sp.Arguments[k], v => sp.Arguments[k] = v);
                }
            }
            for (var s = 0; s < w.Switches.Length; s++)
            {
                var at = _fmem.Read(0x96A6A0 + 4 * (uint)s, 4);
                if (at == 0)
                {
                    continue;
                }
                var sw = w.Switches[s];
                var who = $"tSwitch[{s}].";
                I32(who + "ObjectId", at, () => sw.ObjectId, v => sw.ObjectId = v);
                I32(who + "Link", at + 4, () => sw.Link, v => sw.Link = v);
                S16(who + "Target", at + 8, () => sw.Target, v => sw.Target = v);
                S16(who + "Sound", at + 0xA, () => sw.Sound, v => sw.Sound = v);
                S16(who + "KeyItem", at + 0xC, () => sw.KeyItem, v => sw.KeyItem = v);
                B8(who + "IsEntity", at + 0xE, () => sw.IsEntity, v => sw.IsEntity = v);
                B8(who + "Flags", at + 0xF, () => sw.Flags, v => sw.Flags = v);
                B8(who + "Enabled", at + 0x10, () => sw.Enabled, v => sw.Enabled = v);
                B8(who + "On", at + 0x11, () => sw.On, v => sw.On = v);
                B8(who + "OneShot", at + 0x12, () => sw.OneShot, v => sw.OneShot = v);
                B8(who + "Unlocked", at + 0x13, () => sw.Unlocked, v => sw.Unlocked = v);
            }
            // the queue
            var q = w.Queue;
            I32("qEventHead", 0x5DA9F4, () => q.Head, v => q.Head = v);
            I32("qEventTail", 0x5DA9F8, () => q.Tail, v => q.Tail = v);
            for (var i = 0; i < EventQueue.Slots; i++)
            {
                var k = i;
                var at = 0x9605A0 + 28 * (uint)k;
                var e = q.Events[k];
                S16($"qNext[{k}]", 0x9604A0 + 2 * (uint)k, () => q.Next[k], v => q.Next[k] = v);
                S16($"qPrev[{k}]", 0x961DA0 + 2 * (uint)k, () => q.Previous[k], v => q.Previous[k] = v);
                I32($"qEvent[{k}].Code", at, () => e.Code, v => e.Code = v);
                Add($"qEvent[{k}].Data", at + 4, 4, () => e.Data.Length == 0 ? 0 : p.DataAddress.GetValueOrDefault(e.Data, 1u), v => e.Data = v == 0 ? [] : p.DataAt.GetValueOrDefault(v) ?? throw new Mismatch($"harness: a queued event's data at {v:X8} is no trigger's"));
                I32($"qEvent[{k}].Timer", at + 8, () => e.Timer, v => e.Timer = v);
                B8($"qEvent[{k}].Active", at + 0x18, () => (byte)(e.Active ? 1 : 0), v => e.Active = v != 0);
                B8($"qEvent[{k}].TimerStarted", at + 0x19, () => (byte)(e.TimerStarted ? 1 : 0), v => e.TimerStarted = v != 0);
                S16($"qEvent[{k}].Who", at + 0x1A, () => e.Who, v => e.Who = v);
            }
            // the held creatures, the pools and fires, the bound areas' last find
            var h = w.Holds;
            I32("gHoldTriggerNDX", 0x5D7D08, () => h.Count, v => h.Count = v);
            for (var i = 0; i < HoldTriggers.Slots; i++)
            {
                var k = i;
                I32($"gHoldTriggerMon[{k}]", 0x904240 + 4 * (uint)k, () => h.Creatures[k], v => h.Creatures[k] = v);
                F32($"gHoldTriggerRad[{k}]", 0x9041C0 + 4 * (uint)k, () => h.Radii[k], v => h.Radii[k] = v);
            }
            for (var i = 0; i < Party.Size; i++)
            {
                var k = i;
                I32($"PCPoolFlag[{k}]", 0x6B3870 + 4 * (uint)k, () => w.PoolFlag[k], v => w.PoolFlag[k] = v);
                I32($"PCPoolTime[{k}]", 0x6B3E40 + 4 * (uint)k, () => w.PoolTime[k], v => w.PoolTime[k] = v);
                I32($"PCFireFlag[{k}]", 0x6B4418 + 4 * (uint)k, () => w.FireFlag[k], v => w.FireFlag[k] = v);
                I32($"PCFireTime[{k}]", 0x6B3E58 + 4 * (uint)k, () => w.FireTime[k], v => w.FireTime[k] = v);
            }
            I32("gLavaProtFlag", 0x5DAF3C, () => w.LavaProtection, v => w.LavaProtection = v);
            I32("bMonN", 0x5DB328, () => w.InsideBoundCount, v => w.InsideBoundCount = v);
            for (var i = 0; i < CreatureTable.Slots; i++)
            {
                var k = i;
                I32($"bMonNum[{k}]", 0x94E6C0 + 4 * (uint)k, () => w.InsideBound[k], v => w.InsideBound[k] = v);
            }
            // the pools' and fires' kinds (static tables of the EXE's data)
            p.Deeds.Pools = Hazards(0x5DAA3C);
            p.Deeds.Fires = Hazards(0x5DACBC);
        }

        private HazardKind[] Hazards(uint at) =>
            [.. Enumerable.Range(0, 32).Select(i => at + 20 * (uint)i).Select(e => new HazardKind((int)_fmem.Read(e, 4), (int)_fmem.Read(e + 4, 4), (int)_fmem.Read(e + 8, 4), (short)_fmem.Read(e + 12, 2), (int)_fmem.Read(e + 16, 4)))];

        // a text the original keeps through a pointer: the C# has its bytes; read as the original's pointer when both have one, else as a difference
        private uint TextWord(byte[]? text, uint pointerAt)
        {
            var theirs = _fmem.Read(pointerAt, 4);
            return text is null ? 0u : theirs != 0 && Text(theirs) is { } t && t.AsSpan().SequenceEqual(text) ? theirs : 1u;
        }

        private byte[]? Text(uint at)
        {
            if (at == 0)
            {
                return null;
            }
            var bytes = new List<byte>();
            for (var p = at; p < at + TalkBytes * 4 && _fmem.U8(p) != 0; p++)
            {
                bytes.Add(_fmem.U8(p));
            }
            return [.. bytes];
        }

        private NpcMessage MessageFrom(int k) => new()
        {
            Text = Text(_fmem.Read(0x908A88 + 4 * (uint)k, 4)), Npc = (int)_fmem.Read(0x908C8C + 4 * (uint)k, 4), Resume = (int)_fmem.Read(0x908884 + 4 * (uint)k, 4),
            Member = (int)_fmem.Read(0x908680 + 4 * (uint)k, 4), Answers = (int)_fmem.Read(0x908E90 + 4 * (uint)k, 4), Line = (int)_fmem.Read(0x90847C + 4 * (uint)k, 4),
            Response = (int)_fmem.Read(0x908058 + 4 * (uint)k, 4), Id = (int)_fmem.Read(0x908274 + 4 * (uint)k, 4),
        };

        private ScriptWait WaitFrom(uint e) => new() { Member = (short)_fmem.Read(e, 2), Kind = (short)_fmem.Read(e + 2, 2), Resume = (short)_fmem.Read(e + 4, 2), MsLeft = (int)_fmem.Read(e + 6, 4) };

        // a list's count written outside the C#: grown with entries read from the original's memory, or cut
        private static void Resize<T>(IList<T> list, uint count, int most, Func<int, T> make)
        {
            var n = Math.Clamp((int)count, 0, most);
            while (list.Count > n)
            {
                list.RemoveAt(list.Count - 1);
            }
            while (list.Count < n)
            {
                list.Add(make(list.Count));
            }
        }

        // ---- the composed calls ----

        /// <summary>The state another part of the game owns, given to the scripts before each call (the game's composition does the same).</summary>
        private void BeforeScripts()
        {
            var p = Scripts;
            BindMinds(p);
            var n = p.Npc;
            n.PartyOrder.Clear();
            n.PartyOrder.AddRange(_partyI.Take(Math.Clamp(_partyN, 0, Party.Size)));
            n.MultiPlayer = _turnFrame.MultiPlayer;
            n.Controller = _turnFrame.Controller;
            p.Messages.Steered = _input.Steered;
            p.Messages.LocalPlayer = (int)_fmem.Read(0x617980, 4);
            var w = p.Events;
            w.Party = [.. n.PartyOrder];
            w.Steered = _input.Steered;
            w.MultiPlayer = _turnFrame.MultiPlayer;
            w.Controller = _turnFrame.Controller;
            w.FrameMs = _input.FrameMs;
            w.UpdateRate = Sim.UpdateFrequency;
            w.TimeOfDay = _clock.Hhmm;
            w.CameraMan = (int)_fmem.Read(0x6B72C4, 4);
            for (var i = 0; i < Party.Size; i++)
            {
                w.PlayerIds[i] = (int)_fmem.Read(0x617950 + 4 * (uint)i, 4);
                w.PlayerSteered[i] = (int)_fmem.Read(0x6B4460 + 4 * (uint)i, 4);
            }
            ScriptCalls++;
        }

        private void Reached(string what) => ScriptReached[what] = ScriptReached.GetValueOrDefault(what) + 1;

        /// <summary>NpcUpdate_'s second half: the active NPCs' scripts (the NPC slots in order, as the original's list).</summary>
        private void ComposedNpcUpdate()
        {
            BeforeScripts();
            Reached("NpcUpdate_ (second half)");
            Wired(() => Scripts.Conversation.RunFrame(ActiveNpcs(), _input.FrameMs));
        }

        // the NPCs in play, in order: ActiveNpc (dwords) and numActiveNpc, as NpcUpdate_ reads them
        private List<int> ActiveNpcs()
        {
            var list = new List<int>();
            var n = (int)_fmem.Read(0x6B72F0, 4);
            for (var i = 0; i < n && i < CreatureTable.Slots; i++)
            {
                list.Add((int)_fmem.Read(0x6B50D8 + 4 * (uint)i, 4));
            }
            return list;
        }

        private void ComposedCheckEvents()
        {
            BeforeScripts();
            Reached("CheckEvents_");
            Wired(() => Scripts.Checks.Frame());
        }

        private void ComposedNpcMessages()
        {
            BeforeScripts();
            Reached("CheckNpcMsgQueue_");
            if (Environment.GetEnvironmentVariable("WW_SCRIPT_DEBUG") is not null && AtFightCallee && CalleeNameAt() == "QueueDialogMsgNPC_" || Environment.GetEnvironmentVariable("WW_SCRIPT_DEBUG") == CurrentFrame.ToString())
            {
                // WW_SCRIPT_DEBUG: the queue as both have it when the original speaks
                var m = Scripts.Messages;
                Console.WriteLine($"scripts: frame {CurrentFrame} queue C# {m.Queue.Count} speaking {m.Speaking} timer {_dialogTimer} steered {m.Steered} local {m.LocalPlayer}: "
                    + string.Join(" | ", m.Queue.Select(q => $"npc {q.Npc} member {q.Member} answers {q.Answers} id {q.Id} resume {q.Resume} text {q.Text?.Length}"))
                    + $"; original {_fmem.Read(0x5D9288, 4)} speaking {_fmem.Read(0x5D9290, 4)} timer {_fmem.Read(0x5F0C60, 4)}: npc {(int)_fmem.Read(0x908C8C, 4)} member {(int)_fmem.Read(0x908680, 4)} answers {_fmem.Read(0x908E90, 4)} id {_fmem.Read(0x908274, 4)}");
            }
            Wired(() => Scripts.Messages.Check());
        }
    }
}

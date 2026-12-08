using WW.Core.Frame;
using WW.Core.Creatures;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// A creature's turn and the creature table are C#. Stream version 14 (turnoracle.c): R_MTURN and R_MTURN_END around each turn, R_MSEAM at each call the turn makes to code that is not ported, with what that code wrote;
/// R_CWRITE what other code wrote; R_CTABLE the original's table, field by field, kept here as an image to compare with: at each turn's start and end for the creature and its mount, and at each frame's end for every slot.
/// Per call a turn starts from the original's fields; free-running only what a seam wrote comes from the recording.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordCWrite = 68, RecordMTurn = 69, RecordMTurnEnd = 70, RecordMSeam = 71, RecordCType = 72, RecordCTable = 73, RecordCBuilt = 74, RecordCBuiltEnd = 75, RecordPTurn = 76;

    private enum MS : byte { Enchant = 1, NetState, Animate, Dying, Eyes, VanishRemove, Shadow, NetAffli, Timed, RefreshAir, UseAir, Drown, Bubbles, NetFade, NetPush, Pushy, Mount, Dstack, NpcSight, NpcGreet, ItemSpell, Summon, AiSpell, Equip, Land, Fight, Spell, Steal, CanSee, Outside = 60, FrameSeam = 61, WalkAnim = 62, Speech = 63, ReQuiver = 70, Upkeep, Latch, Hurt, PlayerIndex, Invalid, Use, Bite, Hide, Special, AckFight, AckSpell, AckUse, AckSteal, ReadyIdle, Drag, NpcNotice, Hold, BuiltMarch = 90, BuiltOrders, BuiltSense, BuiltFollow, BuiltWalk }

    private enum CB : byte { Validate = 1, SetTarget, Rotate, Face, Facing, Wear, NpcStop, Bump, Option, Weapon, Combat, Follow, Fade, Vanish, Sink, Breath, Member }

    private sealed partial class Journal
    {
        public readonly Dictionary<uint, CreatureType> Types = [];

        /// <summary>R_CTYPE: the first sight of a type record.</summary>
        public void ReadType(Stream s)
        {
            var at = s.U32();
            var kind = s.U8();
            var kind2 = s.U8();
            var cls = s.S16();
            var cruise = s.S16();
            var mass = s.S16();
            var fly = s.U8();
            var id = s.S16();
            var gait = s.U8();
            var item1 = s.S16();
            var item2 = s.S16();
            var range = s.S32();
            var melee = s.U8();
            var cast = s.U8();
            var ch1 = s.U8();
            var ch2 = s.U8();
            var steal = s.U8();
            var type = new CreatureType(kind, kind2, cls, cruise, mass) { FlyChance = fly, TypeId = id, GaitFlags = gait, Item1 = item1, Item2 = item2, RangeOverride = range, CanMelee = melee, CastChance = cast, Item1SpellChance = ch1, Item2SpellChance = ch2, StealChance = steal };
            if (s.Version >= 17)
            {
                // the fields the fight reads
                type = type with { Level = s.S32(), Size = s.S16(), Blood = s.S16(), Treasure = s.S32(), Skill = s.S16(), BowDelay = s.S32() };
            }
            if (s.Version >= 18)
            {
                // the spells' fields (type +0xFC, +0x108, +0x1E)
                var mana = new short[6];
                for (var i = 0; i < mana.Length; i++)
                {
                    mana[i] = s.S16();
                }
                var spells = new byte[16];
                for (var i = 0; i < spells.Length; i++)
                {
                    spells[i] = s.U8();
                }
                type = type with { MaxMana = mana, Spells = spells, Wariness = s.S16() };
            }
            Types[at] = type;
        }
    }

    private sealed partial class Replay : ICreatureTurnSeams
    {
        private readonly CreatureTable _table = new();
        private CreatureTurning? _turner;
        private CreatureTurning Turner => _turner ??= new CreatureTurning(_table, _world);
        private CreatureDecisions? _decisions;
        private CreatureDecisions Decisions => _decisions ??= new CreatureDecisions(_table, _world, _walkRandom, this);
        private CreatureTurn? _turn;
        private CreatureTurn Turn => _turn ??= new CreatureTurn(_table, _world, _motion, Decisions, Turner, _walkRandom, this);
        private WaterSense? _water;
        private WaterSense Water => _water ??= new WaterSense(new TurnWater(this));

        private (string Name, Func<int, Creature, WorldObject?, uint> Get, Action<int, Creature, WorldObject?, uint> Set)[]? _slotFields;
        private (string Name, Func<int, Creature, WorldObject?, uint> Get, Action<int, Creature, WorldObject?, uint> Set)[] SlotFields => _slotFields ??= BuildSlotFields();
        private (string Name, Func<uint> Get, Action<uint> Set)[]? _globalFields;
        private (string Name, Func<uint> Get, Action<uint> Set)[] GlobalFields => _globalFields ??= BuildGlobalFields();

        // the original's table as far as the stream has told it
        private readonly uint[][] _orig = NewImage();
        private uint[] _origGlobal = new uint[256];
        private static uint[][] NewImage()
        {
            var image = new uint[CreatureTable.Slots + 1][];
            for (var i = 0; i < image.Length; i++)
            {
                image[i] = new uint[256];
            }
            return image;
        }

        private readonly Dictionary<uint, WalkVoice> _voices = [];
        private readonly Dictionary<WalkVoice, uint> _voiceAddress = [];
        private readonly Dictionary<CreatureType, uint> _typeAddress = [];
        private readonly Dictionary<int, uint> _npcAddress = [];
        private readonly int[] _partyI = new int[6];
        private int _partyN;
        private TurnFrame _turnFrame;
        private bool _turnAuthority = true;
        private int _turnMon, _turnSub;
        private (int WallHit, int HitObject) _moveAnswer;

        public long TurnsRun, TurnDifferences, TableDifferences, FirstTableDifference = -1, CBuiltStates, CBuiltDifferences;
        public readonly SortedDictionary<string, long> WritesBySeam = [];

        private void SetPartyN(uint v)
        {
            _partyN = (int)v;
            RebuildParty();
        }

        private void SetPartyI(int index, uint v)
        {
            _partyI[index] = (int)v;
            RebuildParty();
        }

        private void RebuildParty()
        {
            _world.Party.Clear();
            for (var i = 0; i < _partyN && i < 6; i++)
            {
                _world.Party.Add(_partyI[i]);
            }
        }

        private void SetType(Creature c, uint at)
        {
            c.Type = at == 0 ? null : _journal.Types.GetValueOrDefault(at);
            c.HasTemplate = at != 0;
            if (c.Type is { } type)
            {
                _typeAddress[type] = at;
            }
        }

        private void SetObject(int slot, Creature c, uint at)
        {
            if (at == 0)
            {
                _world.CreatureObjects.Remove(slot);
                return;
            }
            var o = Mine(at);
            _world.CreatureObjects[slot] = o;
            o.Creature = c;
        }

        private void SetNpc(Creature c, uint at)
        {
            c.Npc = at == 0 ? null : (c.Npc ?? default);
            NoteNpcRecord(c, at);       // the scripts map the record's words there
        }

        private void SetVoice(Creature c, uint at)
        {
            if (at == 0)
            {
                c.Voice = null;
                return;
            }
            if (!_voices.TryGetValue(at, out var voice))
            {
                voice = new WalkVoice();
                _voices[at] = voice;
                _voiceAddress[voice] = at;
            }
            c.Voice = voice;
        }

        // a pointer field's value in the original is an address; the C#'s is compared by the identity it maps to
        private uint RefOf(string which, int slot, Creature c) => which switch
        {
            "T" => c.Type is { } t ? _typeAddress.GetValueOrDefault(t) : 0,
            "O" => _world.CreatureObjects.TryGetValue(slot, out var o) ? _addressOf.GetValueOrDefault(o) : 0,
            "N" => c.Npc is null ? 0 : (_npcAddress.TryGetValue(slot, out var n) ? n : _orig[slot][_fieldNpcRef]),
            _ => c.Voice is { } v ? _voiceAddress.GetValueOrDefault(v) : 0,
        };

        private int _fieldNpcRef = -1;

        private bool _tableZeroed;

        // an empty slot is zeros in the original (a default of -1 in the class is the C#'s, not a value the game holds)
        private void ZeroTable()
        {
            if (_tableZeroed)
            {
                return;
            }
            _tableZeroed = true;
            for (var i = 0; i < CreatureTable.Slots; i++)
            {
                TakeSlot(i);
            }
        }

        private void ApplyWrites(string seam)
        {
            ZeroTable();
            var n = ChangeCount();
            for (var i = 0; i < n; i++)
            {
                var slot = _in.U8();
                var field = _in.U8();
                var value = _in.U32();
                if (slot is MemAt or MemWord)
                {
                    MemChange(slot, value, true);
                    continue;
                }
                if (slot == 255)
                {
                    _origGlobal[field] = value;
                    GlobalFields[field].Set(value);
                    continue;
                }
                _orig[slot][field] = value;
                var (name, _, set) = SlotFields[field];
                set(slot, _table[slot], _world.CreatureObjects.GetValueOrDefault(slot), value);
                var key = seam + " " + name;
                WritesBySeam[key] = WritesBySeam.GetValueOrDefault(key) + 1;
            }
        }

        // a change list's count: 16 bits, 32 from stream version 16 (the fight's memory words)
        private int ChangeCount() => _in.Version >= 16 ? (int)_in.U32() : _in.U8() | _in.U8() << 8;

        // R_CWRITE
        private void CWrite()
        {
            _in.U8();
            var seam = (MS)_in.U8();
            // the hook names only the frame seam's kind; the writes come before the next seam's record, so the code that wrote them is the seam read last
            ApplyWrites(seam == MS.Outside ? "outside the frame" : seam == MS.FrameSeam ? "frame seam " + _lastFrameSeam : "frame seam " + seam);
        }

        // R_CTABLE: the original's fields; the changes go into the image only
        private void ReadImage()
        {
            _in.U8();
            var n = ChangeCount();
            for (var i = 0; i < n; i++)
            {
                var slot = _in.U8();
                var field = _in.U8();
                var value = _in.U32();
                if (slot is MemAt or MemWord)
                {
                    MemChange(slot, value, false);
                    continue;
                }
                if (slot == 255)
                {
                    _origGlobal[field] = value;
                }
                else
                {
                    _orig[slot][field] = value;
                }
            }
        }

        /// <summary>The C#'s fields of one slot equal the image's, named and counted; the difference is reported through the usual tally.</summary>
        private bool SameSlot(int slot, string tag)
        {
            var c = _table[slot];
            var o = _world.CreatureObjects.GetValueOrDefault(slot);
            var ok = true;
            var fields = SlotFields;
            for (var i = 0; i < fields.Length; i++)
            {
                var (name, get, _) = fields[i];
                if (name.StartsWith("Ref.", StringComparison.Ordinal))
                {
                    continue;
                }
                if (name.StartsWith("Object.", StringComparison.Ordinal) && o is null)
                {
                    continue;
                }
                ok &= SameI(_orig[slot][i], get(slot, c, o), "table: " + name, $"{tag} slot {slot}");
            }
            return ok;
        }

        private void TakeSlot(int slot)
        {
            var c = _table[slot];
            var fields = SlotFields;
            for (var i = 0; i < fields.Length; i++)
            {
                var (name, _, set) = fields[i];
                set(slot, c, _world.CreatureObjects.GetValueOrDefault(slot), _orig[slot][i]);
                if (name == "Ref.Npc")
                {
                    _npcAddress[slot] = _orig[slot][i];
                }
            }
        }

        private int _tableSegment = -1;

        // a free-running segment starts from the original's table
        private void TableAtSegment(uint frame)
        {
            var segment = FirstFrame < 0 ? 0 : Segment(frame);
            SegmentCheck(frame);        // before the frame, so that the objects a new segment makes do not overwrite the table afterwards
            if (_free && segment != _tableSegment && _tableSegment >= 0)
            {
                TakeWholeTable();
            }
            _tableSegment = segment;
        }

        // a segment's start forgets the objects: the slots point at the new ones again
        private void RelinkObjects()
        {
            if (_fieldObjectRef < 0)
            {
                _fieldObjectRef = Array.FindIndex(SlotFields, f => f.Name == "Ref.Object");
            }
            for (var i = 0; i < _table.Count; i++)
            {
                SetObject(i, _table[i], _orig[i][_fieldObjectRef]);
            }
        }

        private int _fieldObjectRef = -1;

        // an arranged state writes the creatures it builds; what it found comes back
        private uint[][] TableCopy()
        {
            var fields = SlotFields;
            var copy = new uint[_table.Count][];
            for (var i = 0; i < copy.Length; i++)
            {
                var c = _table[i];
                var o = _world.CreatureObjects.GetValueOrDefault(i);
                copy[i] = new uint[fields.Length];
                for (var f = 0; f < fields.Length; f++)
                {
                    if (!fields[f].Name.StartsWith("Ref.", StringComparison.Ordinal))
                    {
                        copy[i][f] = fields[f].Get(i, c, o);
                    }
                }
            }
            return copy;
        }

        private void TableBack(uint[][] copy)
        {
            var fields = SlotFields;
            for (var i = 0; i < copy.Length; i++)
            {
                var c = _table[i];
                var o = _world.CreatureObjects.GetValueOrDefault(i);
                for (var f = 0; f < fields.Length; f++)
                {
                    if (!fields[f].Name.StartsWith("Ref.", StringComparison.Ordinal))
                    {
                        fields[f].Set(i, c, o, copy[i][f]);
                    }
                }
            }
        }

        // a built copy of a creature (another address, the same tag) keeps a creature of its own; only the real object shares the table's
        private Creature CreatureFor(WorldObject o, int slot)
        {
            if (_fieldObjectRef < 0)
            {
                _fieldObjectRef = Array.FindIndex(SlotFields, f => f.Name == "Ref.Object");
            }
            var known = _orig[slot][_fieldObjectRef];
            return known == 0 || known == _addressOf.GetValueOrDefault(o) ? _table[slot] : new Creature();
        }

        private int[] ReadInts(int n)
        {
            var values = new int[n];
            for (var i = 0; i < n; i++)
            {
                values[i] = _in.S32();
            }
            return values;
        }

        private void TakeGlobals()
        {
            for (var f = 0; f < GlobalFields.Length; f++)
            {
                GlobalFields[f].Set(_origGlobal[f]);
            }
        }

        private void TakeWholeTable()
        {
            TakeGlobals();
            for (var i = 0; i < _table.Count; i++)
            {
                TakeSlot(i);
            }
        }

        // the frame's end: every slot, field by field
        private bool CompareTable(uint frame)
        {
            ReadImage();
            var ok = true;
            for (var f = 0; f < GlobalFields.Length; f++)
            {
                ok &= SameI(_origGlobal[f], GlobalFields[f].Get(), "table: " + GlobalFields[f].Name, $"frame {frame} end");
            }
            for (var i = 0; i < _table.Count; i++)
            {
                ok &= SameSlot(i, $"frame {frame} end");
            }
            ok &= SameFight($"frame {frame} end");
            Count(ok ? "table: frame end equal" : "table: frame end differs");
            if (!ok)
            {
                TableDifferences++;
                FirstTableDifference = FirstTableDifference < 0 ? frame : FirstTableDifference;
                for (var i = 0; i < _table.Count; i++)
                {
                    TakeSlot(i);
                }
            }
            return ok;
        }

        // ---- the turn ----

        void ISimulationChains.CreatureTurn(int creature, int ticks)
        {
            var (a, b) = Seam(FS.Mon, "a creature's turn");
            SameArg(creature, a, "a creature's turn: the creature");
            SameArg(ticks, b, "a creature's turn: the ticks");
            if (_in.Peek != RecordMTurn)
            {
                // a built frame jumps over the call: there is no turn to run
                Count("frame: a creature's turn jumped over");
                return;
            }
            RunTurn(creature, ticks);
        }

        private TurnFrame ReadTurnFacts()
        {
            var rampSub = _in.S32();
            var phase = _in.F32();
            var stop = _in.S32();
            var npcStop = _in.S32();
            var view = _in.S32();
            var list = new short[20];
            for (var i = 0; i < 20; i++)
            {
                list[i] = _in.S16();
            }
            var ms = _in.S32();
            var upd = _in.S32();
            var seconds = _in.F32();
            var crush = _in.S32();
            var multi = _in.U8() != 0;
            var controller = _in.U8() != 0;
            var spoke = _in.S32();
            var aop = _in.S32();
            var hasOrder = _in.U8() != 0;
            var ramp = _in.U8() != 0;
            var swimOn = _in.S32() != 0;
            var swim = new float[6];
            for (var i = 0; i < 6; i++)
            {
                swim[i] = _in.F32();
            }
            return new TurnFrame(new WalkFrame(ms, upd, seconds, crush != 0, !multi || controller, spoke, aop, hasOrder, ramp), rampSub, phase, stop != 0, npcStop, view, multi, controller, list, _motion.BannerLeader, swimOn, swim);
        }

        private void RunTurn(int mon, int ticks)
        {
            var isMember = _in.U8() == RecordPTurn;
            var frame = _in.U32();
            var theirMon = _in.S32();
            var theirTicks = _in.S32();
            var seed = _in.U32();
            _turnFrame = ReadTurnFacts();
            var memberFrame = isMember ? new MemberFrame(_turnFrame, _in.U8() != 0, ReadInts(6), ReadInts(6)) : default;
            _turnAuthority = _turnFrame.Authority;
            if (_in.Peek != RecordCTable)
            {
                throw new InvalidDataException("no table record after R_MTURN at " + _in.At + ", record " + _in.Peek);
            }
            ReadImage();
            var ok = true;
            var tag = $"frame {frame} {(isMember ? "member's turn" : "turn")} {mon}";
            TurnsRun++;
            try
            {
                SameArg(mon, theirMon, "turn: the creature");
                SameArg(ticks, theirTicks, "turn: the ticks");
                _turnMon = mon;
                _turnSub = mon;
                var sub = _table[mon].Riding != -1 ? _table[mon].Riding : mon;
                if (!_free)
                {
                    TakeSlot(mon);
                    if (sub != mon)
                    {
                        TakeSlot(sub);
                    }
                    if (isMember)
                    {
                        TakeGlobals();
                    }
                    _walkRandom.Reseed(seed);
                }
                else if (seed != _walkRandom.Seed)
                {
                    // the frame's seams before this turn draw from the generator; a turn of the C#'s own that ended wrong was caught at its end
                    Outside("turn: random seed at the entry (the frame's seams drew)");
                    _walkRandom.Reseed(seed);
                }
                Count(isMember ? "turn: a member's" : "turn: run");
                if (isMember)
                {
                    Member.Run(mon, ticks, memberFrame);
                }
                else
                {
                    Turn.Run(mon, ticks, _turnFrame);
                }
                if (_in.Peek != RecordMTurnEnd)
                {
                    throw new Mismatch($"turn order: the turn ended in the C#, the original has record {_in.Peek}" + (_in.Peek == RecordMSeam ? " seam " + (MS)_in.Raw(_in.At + 1) : ""));
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "turn", new Mismatch(e.Message + " [" + TurnDebug(mon) + "]"));
                DrainTurn();
                TakeFight();
            }
            _in.U8();
            var seedAfter = _in.U32();
            ReadImage();
            ok &= SameSlot(mon, tag + " end");
            if (_table[mon].Riding != -1)
            {
                ok &= SameSlot(_table[mon].Riding, tag + " end");
            }
            ok &= SameI(seedAfter, _walkRandom.Seed, "random seed at the turn's end", tag);
            Count(ok ? "turn: end equal" : "turn: end differs");
            if (!ok)
            {
                TurnDifferences++;
                Differences++;
                FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
                if (_free)
                {
                    SegmentBroken[Segment(frame)] = true;
                }
                TakeSlot(mon);
                if (_table[mon].Riding != -1)
                {
                    TakeSlot(_table[mon].Riding);
                }
                _walkRandom.Reseed(seedAfter);
            }
            PartyOutcome(frame, ok, false);
        }

        private string TurnDebug(int mon)
        {
            var c = _table[mon];
            return $"type {(c.Type is null ? "none" : $"melee {c.Type.CanMelee} steal {c.Type.StealChance} kind {c.Type.KindFlags}")} target {c.Target} action {c.Action} ai {c.AiFlags:X} facing {(c.Target >= 0 ? Turner.FacingTarget(mon, c.Target) : false)}";
        }

        // a turn that differed: its remaining records still run what they write
        private void DrainTurn()
        {
            while (_in.Peek != RecordMTurnEnd)
            {
                if (_in.Peek == RecordMSeam)
                {
                    ReadMSeam();
                }
                else
                {
                    DispatchOne();
                }
            }
        }

        // a whole turn the frame order lost (it was drained, not run): only the writes are kept
        private void SkipTurn()
        {
            var isMember = _in.U8() == RecordPTurn;
            _in.At += 16;
            _in.At += 116;
            if (isMember)
            {
                _in.At += 49;
            }
            ReadImage();
            DrainTurn();
            _in.U8();
            _in.At += 4;
            ReadImage();
        }

        private (int A, int B, int Result) ReadMSeam()
        {
            _in.U8();
            var seam = (MS)_in.U8();
            // stream version 20: a fight callee's number follows its marker in 16 bits
            var callee = IsCalleeSeam((byte)seam) ? CalleeName((byte)seam, _in.Version >= 20 ? _in.U16() : 0) : null;
            var a = _in.S32();
            var b = _in.S32();
            var result = _in.S32();
            var seed = _in.U32();
            if (callee is not null)
            {
                var atCall = _in.U32();
                // a callee with no C# seam is taken when the C# reaches its next seam, so the C# may have drawn on; one that did not draw leaves the generator alone
                if (FreeCallees.Contains(callee) && atCall == seed)
                {
                    ApplyWrites("fight callee " + callee);
                    return (a, b, result);
                }
                // the C#'s draws up to the call are compared, not taken: then the callee's own draws are
                SameI(atCall, _walkRandom.Seed, "fight: random seed at " + callee, $"frame {CurrentFrame}");
            }
            _walkRandom.Reseed(seed);
            ApplyWrites(callee is not null ? "fight callee " + callee : "turn seam " + seam);
            return (a, b, result);
        }

        private (int A, int B, int Result) MSeam(MS seam, string name)
        {
            for (;;)
            {
                if (_in.Peek == RecordCWrite)
                {
                    CWrite();
                    continue;
                }
                if (_in.Peek != RecordMSeam)
                {
                    throw new Mismatch($"turn order: the C# called {name}, the original has record {_in.Peek}");
                }
                var seen = (MS)_in.Raw(_in.At + 1);
                if (seen != seam)
                {
                    throw new Mismatch($"turn order: the C# called {name}, the original called {seen}");
                }
                Count("turn seam " + seam);
                return ReadMSeam();
            }
        }

        private void MArg(int mine, int theirs, string name)
        {
            if (mine != theirs)
            {
                throw new Mismatch($"turn seam {name}: original {theirs}, C# {mine}");
            }
        }

        // the chains
        bool ICreatureWorldSeams.SensePhysics(int sub)
        {
            if (_builtMemberNow)
            {
                MSeam(MS.BuiltSense, "GetPhysicsFlags_ (built)");
                return false;
            }
            var (_, changed) = Water.Sense(_table[sub], _world.CreatureObjects[sub]);
            return changed;
        }

        // the level's water queries, outside any recorded world query: the C#'s own
        private sealed class TurnWater(Replay r) : IWaterQueries
        {
            public int AreaAt(Vec3 position) => r.Interiors.AreaAt(position);
            public int LeafContents(int area, Vec3 point) => r.Area(area).ContentsAt(point);
            public double BspWaterY(Vec3 point) => r._clip.WaterSurface(point);
            public bool IsUnderTerrainWater(Vec3 point, out float surface)
            {
                if (r._levels.Water is not { } water)
                {
                    throw new Mismatch("harness: the terrain water query before the stream gave the map's water");
                }
                return water.IsUnderwater(point, r.Sim.WavePhase, out surface);
            }
        }

        WalkMove? ICreatureWorldSeams.Walk(int mon, int sub, bool headChanged)
        {
            _turnSub = sub;
            _walkPhysics = headChanged ? 1 : 0;
            if (_in.Peek != RecordWalk)
            {
                if (_table[mon].Type?.TypeId == NeverWalks)
                {
                    return null;
                }
                throw new Mismatch("turn order: no walk in the original where the C# walks: record " + _in.Peek);
            }
            WalkCall();
            return _walkRequest;
        }

        private const short NeverWalks = 33;
        private bool _pureQueries;
        private int? _walkPhysics;

        bool ICreatureWorldSeams.CanSee(int mon, int target)
        {
            // the C#'s answer, compared with the original's; its queries are the C#'s, not records of a walk
            var (_, _, theirs) = MSeam(MS.CanSee, "BSPTargetOK_");
            _pureQueries = true;
            var mine = Targets.Visible(mon, target);
            _pureQueries = false;
            ArgInt((theirs & 0xFF) != 0 ? 1 : 0, mine ? 1 : 0, "BSPTargetOK_");
            Count(mine ? "turn: target visible" : "turn: target hidden");
            return mine;
        }

        (int WallHit, int HitObject) ICreatureWorldSeams.Move(WalkMove move)
        {
            _moveAnswer = default;
            while (_in.Peek != RecordMSeam && _in.Peek != RecordMTurnEnd && _in.Peek != RecordCWrite)
            {
                DispatchOne();
            }
            Count("turn: the move");
            return _moveAnswer;
        }

        // the deeds are C# (FightTurnSeams with FightDeeds); their calls out are the original's recorded callees
        void ICreatureTurnSeams.RemoveEnchant(int mon, int index) => Wired(() => FightTurn.RemoveEnchant(mon, index));

        void ICreatureWorldSeams.NetState(int mon) => MSeam(MS.NetState, "NetMsg_PMAN_");
        void ICreatureWorldSeams.NetAfflictions(int mon) => MSeam(MS.NetAffli, "NetMsg_AFFLI_");
        void ICreatureWorldSeams.NetFade(int mon) => MSeam(MS.NetFade, "NetMsg_MONFADE_");
        void ICreatureWorldSeams.NetPush() => MSeam(MS.NetPush, "NetMsg_PUSHPACK_");

        // the fight is C# (FightTurnSeams); its calls out are the original's recorded callees
        void ICreatureTurnSeams.Animate(int mon, int ticks) => Wired(() => FightTurn.Animate(mon, ticks));

        int ICreatureWorldSeams.DyingAnimation(int mon) => MSeam(MS.Dying, "Anim_DeadDown_").Result;

        void ICreatureWorldSeams.Eyes(int mon, int frame)
        {
            var (_, b, _) = MSeam(MS.Eyes, "TwiddleEyes_");
            MArg(frame, b, "eyes frame");
        }

        void ICreatureWorldSeams.Shadow(int mon) => MSeam(MS.Shadow, "SetMonsterShadow_");

        void ICreatureTurnSeams.TimedDamage(int mon, in TurnFrame frame)
        {
            var facts = frame;
            Wired(() => FightTurn.TimedDamage(mon, facts));
        }

        void ICreatureWorldSeams.VanishRemove(int mon)
        {
            var (a, _, _) = MSeam(MS.VanishRemove, "MonsterVanishRemove_");
            MArg(mon, a, "vanish creature");
        }

        void ICreatureTurnSeams.RefreshAir(int mon)
        {
            var (a, _, _) = MSeam(MS.RefreshAir, "RefreshAirSupply_");
            MArg(mon, a, "refresh air creature");
        }

        void ICreatureTurnSeams.UseAir(int mon, int amount)
        {
            var (a, b, _) = MSeam(MS.UseAir, "UseAirSupply_");
            MArg(mon, a, "use air creature");
            MArg(amount, b, "use air amount");
        }

        void ICreatureTurnSeams.Drown(int mon) => Wired(() => FightTurn.Drown(mon));
        void ICreatureWorldSeams.Bubbles(int mon) => MSeam(MS.Bubbles, "NetMsg_EFX_");
        void ICreatureWorldSeams.PushedObjects() => MSeam(MS.Pushy, "CheckPushyExtObjects_");

        void ICreatureWorldSeams.MountFollows(int mon, int mount)
        {
            var (a, b, _) = MSeam(MS.Mount, "SetMonsterMount_");
            MArg(mon, a, "mount rider");
            MArg(mount, b, "mount");
        }

        void ICreatureWorldSeams.PathDropped(int mon)
        {
            var (a, _, _) = MSeam(MS.Dstack, "NetMsg_DSTACK_");
            MArg(mon, a, "dropped path creature");
        }

        bool ICreatureWorldSeams.NpcSees(int mon, int leader)
        {
            var (a, b, r) = MSeam(MS.NpcSight, "CheckNPCSight_");
            MArg(mon, a, "npc sight creature");
            MArg(leader, b, "npc sight leader");
            return r != 0;
        }

        void ICreatureWorldSeams.NpcGreets(int mon, int leader)
        {
            var (a, b, _) = MSeam(MS.NpcGreet, "NPCGreet_");
            MArg(mon, a, "npc greet creature");
            MArg(leader, b, "npc greet leader");
        }

        IItemSpellIndex ICreatureTurnSeams.ItemSpells => new ItemSpellAnswers(item => Wired(() => FightTurn.ItemSpells.ItemSpell(item)));
        int ICreatureTurnSeams.TestForSummoning(int mon, int spell) => Wired(() => FightTurn.TestForSummoning(mon, spell));
        int ICreatureTurnSeams.ChooseSpell(int mon) => Wired(() => FightTurn.ChooseSpell(mon));
        void ICreatureTurnSeams.EquipWeapon(int mon, int target) => Wired(() => FightTurn.EquipWeapon(mon, target));

        void ICreatureWorldSeams.Land(int mon)
        {
            var (a, _, _) = MSeam(MS.Land, "EndFly_");
            MArg(mon, a, "land creature");
        }

        void ICreatureTurnSeams.Fight(int mon, int target) => Wired(() => FightTurn.Fight(mon, target));

        void ICreatureTurnSeams.CastSpell(int mon, int target) => Wired(() => FightTurn.CastSpell(mon, target));
        void ICreatureTurnSeams.Steal(int mon, int target) => Wired(() => FightTurn.Steal(mon, target));

        // ---- PartyFollow_ ----

        void ISimulationChains.PartyFollow()
        {
            Plain(FS.Follow, "PartyFollow_");
            Decisions.Follow(_motion, _input.Steered, _input.Net.MultiPlayer);
            Count("frame: PartyFollow_ (C#)");
        }

        // ---- built states ----

        private void BuiltTurnCall()
        {
            _in.U8();
            var kind = (CB)_in.U8();
            var frame = _in.U32();
            var mon = _in.S32();
            var a = _in.S32();
            var b = _in.S32();
            var facts = ReadTurnFacts();
            var memberFrame = kind == CB.Member ? new MemberFrame(facts, _in.U8() != 0, ReadInts(6), ReadInts(6)) : default;
            var entrySeed = _in.U32();
            ReadImage();
            CurrentFrame = frame;
            CBuiltStates++;
            var ok = true;
            var tag = $"frame {frame} built turn {kind} {mon}";
            if (_free)
            {
                while (_in.Peek != RecordCBuiltEnd)
                {
                    if (_in.Peek == RecordMSeam) { ReadMSeam(); } else { DispatchOne(); }
                }
                _in.U8();
                _in.At += 8;
                ReadImage();
                ReadImage();
                return;
            }
            TakeWholeTable();
            _walkRandom.Reseed(entrySeed);
            // a slot the state took out of play has no object fields in the image (the hook does not read a free slot's pointers): a turn is never run for such a slot, so nothing to compare
            var notInPlay = _table[mon].InUse == 0;
            int? result = null;
            try
            {
                switch (kind)
                {
                    case CB.Validate: Decisions.ValidateTarget(mon); break;
                    case CB.SetTarget: Decisions.SetTarget(mon, a, b); break;
                    case CB.Rotate: result = Turner.Rotate(mon, a, facts.Walk.FrameMs, facts.Walk.UpdateFrequency, facts.Walk.SteeredMember); break;
                    case CB.Face: result = Turner.Face(mon, a, facts.Walk.FrameMs, facts.Walk.UpdateFrequency, facts.Walk.SteeredMember); break;
                    case CB.Facing: result = Turner.FacingTarget(mon, a) ? 1 : 0; break;
                    case CB.Wear: Decisions.WearOffAfflictions(mon, a, facts.PhaseMultiplier); break;
                    case CB.NpcStop: result = Turn.NpcHeld(mon, _table[mon], facts) ? 1 : 0; break;
                    case CB.Fade: Turn.Fade(mon, _table[mon], _world.CreatureObjects[mon], facts.Walk.FrameMs); break;
                    case CB.Vanish: Turn.Vanish(mon, _table[mon], _world.CreatureObjects[mon], facts); break;
                    case CB.Sink: Turn.SinkTheDead(mon, _table[mon], _world.CreatureObjects[mon], facts.Walk.FrameMs, facts); break;
                    case CB.Breath: Turn.Breathe(mon, _table[mon], a, facts); break;
                    case CB.Bump: Decisions.Bumped(mon, a); break;
                    case CB.Option: result = Decisions.InRange(mon, a, BitConverter.Int32BitsToSingle(b)) ? 1 : 0; break;
                    case CB.Weapon: result = Decisions.InWeaponRange(mon, a) ? 1 : 0; break;
                    case CB.Combat: Decisions.ChooseAction(mon); break;
                    case CB.Follow: Decisions.Follow(_motion, facts.Walk.SteeredMember, false); break;
                    case CB.Member:
                        _builtMemberNow = true;
                        try
                        {
                            Count("built member: family " + b);
                            Member.Run(mon, a, memberFrame);
                        }
                        finally
                        {
                            _builtMemberNow = false;
                        }
                        break;
                    default: throw new InvalidDataException("built turn " + kind);
                }
                if (_in.Peek != RecordCBuiltEnd)
                {
                    throw new Mismatch($"turn order: the built call ended in the C#, the original has record {_in.Peek}");
                }
                Count("built turn: " + kind);
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                Tally.WrongIntegers++;
                Tally.Note($"{tag}: {e.Message}, original 1, C# 0");
                Field("built turn");
                while (_in.Peek != RecordCBuiltEnd)
                {
                    if (_in.Peek == RecordMSeam) { ReadMSeam(); } else { _in.SkipRecord(); }
                }
            }
            _in.U8();
            var theirResult = _in.S32();
            var seedAfter = _in.U32();
            if (result is { } r && r != theirResult)
            {
                ok &= SameI(theirResult, r, "built turn: result", tag);
            }
            ReadImage();
            if (notInPlay)
            {
                Count("built turn: a slot out of play, not compared");
            }
            else if (ok)
            {
                for (var i = 0; i < _table.Count; i++)
                {
                    ok &= SameSlot(i, tag);
                }
                ok &= SameI(seedAfter, _walkRandom.Seed, "built turn: random seed", tag);
            }
            ReadImage();
            TakeWholeTable();
            if (!ok)
            {
                CBuiltDifferences++;
                Differences++;
                BuiltDifferences++;
                FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
            }
        }
    }
}

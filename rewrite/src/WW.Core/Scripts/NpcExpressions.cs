using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Scripts;

/// <summary>
/// The NPCs' expressions: one kind byte (read by the caller), then the kind's own operands. Each kind is a small handler that reads its operands from the
/// cursor and answers a value: a script flag, a random number, a member's or creature's facts, registers and quest flags, the world states, items, the NPC's
/// target and home.
/// </summary>
// orig: EvalExpr_ (npc.c); as the original behaves, its jump table (37 kinds); tests: WW.FunctionTests VmAdaptersN
// C: "who" -3 is the NPC's target, -2 the NPC, -1 the member talked to; they are mapped one after the other, so a target of -1 or -2 maps on. Range errors are D6Err_
public sealed class NpcExpressions
{
    private readonly NpcTalk _npc;
    private readonly GameRandom _random;
    private readonly INpcScriptSeams _seams;
    private readonly Func<int>[] _kinds;

    /// <summary>The expressions over the running NPC.</summary>
    public NpcExpressions(NpcTalk npc, GameRandom random, INpcScriptSeams seams)
    {
        _npc = npc;
        _random = random;
        _seams = seams;
        _kinds =
        [
            Flag, Random, () => Fact(m => m.Sex, t => t.Gender, 0), () => Fact(m => m.Race, t => t.Clan, 0), () => Fact(m => m.ClassCode, t => t.Role, 0, talkedBroken: true),
            () => Fact(m => m.Alignment, t => t.Alignment, 50), State, NpcTimer, Zero4, Register, WorldState, HasItem, NoItem, Gold, ActItem, ActGold,
            RegisterOf, Attitude, AttitudeOf, AtHome, InTalk, ActionWord, Target, TargetIsMember, TargetDistance, HitPointsLost, HitPoints, MaxHitPoints,
            InRange, Busy, NpcHasItem, PartyHasItem, NpcRegister, QuestFlag, PartyQuestFlag, HasTrait, MindBit,
        ];
    }

    /// <summary>The value of an expression of kind <paramref name="kind"/>, its operands read from the cursor.</summary>
    // orig: EvalExpr_ (npc.c); its dispatch (cmp eax, 0x24; ja)
    // C: a kind beyond the table answers a word the stack held: never in the shipped scripts; here a fault
    public int Evaluate(int kind) => kind is >= 0 and <= 0x24 ? _kinds[kind]() : throw new ScriptFault($"EvalExpr_ kind {kind} beyond the table");

    private ScriptCursor Cursor => _npc.Dialogue.Cursor;

    private int Member => _npc.Dialogue.Member;

    private PartyMember Talked => _npc.Record(Member);

    private static void Check(bool bad, string what)
    {
        if (bad)
        {
            throw new ScriptFault(what);
        }
    }

    private static int TestBit(uint word, int bit) => (word & (1u << (bit & 31))) != 0 ? 1 : 0;

    // orig: EvalExpr_ (npc.c); a creature's "who": -3 the target, then -2 the NPC, -1 the member talked to
    private int CreatureWho(int who)
    {
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        return who == -2 ? _npc.Npc : who == -1 ? Member : who;
    }

    // orig: EvalExpr_ (npc.c); L_004A8B13 NPCFLAG(f): NPC record +0x24 (D6Err_ at 32 or more)
    private int Flag()
    {
        int f = Cursor.Word();
        Check(f >= NpcMind.FlagCount, $"NPC Flag# {f} Out Of Bounds");
        return f < 0 ? throw new ScriptFault($"NPC Flag# {f} before the flags") : _npc.Mind.Flags[f];
    }

    // orig: EvalExpr_ (npc.c); L_004A8B76 RANDOM(n): Random_
    private int Random() => _random.Next(Cursor.Word());

    // orig: EvalExpr_ (npc.c); L_004A8BA9 STAT18, L_004A8CC1 STAT1A, L_004A8DDD STAT1C, L_004A8EDA STATF2(who): -2 the NPC's template, -1 and
    // 0..5 a member's sheet (pc +0x18, +0x1A, +0x1C, +0xF2), 6 or more the creature's template (none: 0, or 50 for the alignment)
    // BUG: STAT1C (kind 4) with who -1 reads the record before the party's first (index -1), not the member talked to: a fault here
    private int Fact(Func<PartyMember, int> sheet, Func<CreatureType, int> template, int none, bool talkedBroken = false)
    {
        int who = Cursor.Word();
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        if (who == -2)
        {
            return _npc.Self.Type is { } own ? template(own) : throw new ScriptFault("the NPC has no template");
        }
        if (who == -1)
        {
            return talkedBroken ? throw new ScriptFault("STAT1C(-1) reads the record before the party") : sheet(Talked);
        }
        if (who < 6)
        {
            return sheet(_npc.Record(who));
        }
        return _npc.Creatures[who].Type is { } type ? template(type) : none;
    }

    // orig: EvalExpr_ (npc.c); L_004A9007 STATE(who): the creature's death state (+0x20A)
    private int State() => _npc.Creatures[CreatureWho(Cursor.Word())].DeathState;

    // orig: EvalExpr_ (npc.c); L_004A90E9 NPCTIMER(npc): _gNpcStatus, -2 the NPC's number
    private int NpcTimer()
    {
        int npc = Cursor.Word();
        return _npc.Dialogue.NpcStatus[npc == -2 ? _npc.NpcNumber : npc];
    }

    // orig: EvalExpr_ (npc.c); L_004A9133: two words read, 0
    private int Zero4()
    {
        Cursor.Pc += 4;
        return 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A916B PCREG(bit): the NPC's register of the member talked to (pc +0x1EA8 + 4 * the NPC's number) (D6Err_ at bit 32)
    private int Register()
    {
        int bit = Cursor.Word();
        Check(bit >= 32, $"PCREG bit {bit}");
        return TestBit(Talked.NpcRegisters[_npc.NpcNumber], bit);
    }

    // orig: EvalExpr_ (npc.c); L_004A93AC WSTATE(spoke, n): _WState[spoke * 256 + n], no range test
    private int WorldState()
    {
        int spoke = Cursor.Word();
        int n = Cursor.Word();
        return _npc.Dialogue.States.All[(spoke << 8) + n];
    }

    // orig: EvalExpr_ (npc.c); L_004A93FE HASITEM(item): PCHaveItem_ of the member talked to
    private int HasItem() => _seams.ItemSlot(Talked, Cursor.Word()) >= 0 ? 1 : 0;

    // orig: EvalExpr_ (npc.c); L_004A946C NOITEM(item)
    private int NoItem() => _seams.ItemSlot(Talked, Cursor.Word()) < 0 ? 1 : 0;

    // orig: EvalExpr_ (npc.c); L_004A94C2 GOLD(who): -2 the NPC's purse (+0x20), -1 and 0..5 a member's gold (pc +0x108), else 0
    private int Gold()
    {
        int who = Cursor.Word();
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        return who switch
        {
            -2 => _npc.Mind.Purse,
            -1 => Talked.Gold,
            < 6 => _npc.Record(who).Gold,
            _ => 0,
        };
    }

    // orig: EvalExpr_ (npc.c); L_004A9595 ACTITEM
    private int ActItem() => _npc.Dialogue.ActItem;

    // orig: EvalExpr_ (npc.c); L_004A95AB ACTGOLD
    private int ActGold() => _npc.Dialogue.ActGold;

    // orig: EvalExpr_ (npc.c); a member's "who": -3 the target, -1 the member talked to; outside 0..5 the answer is 0
    private PartyMember? MemberWho(int who)
    {
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        who = who == -1 ? Member : who;
        return who is >= 0 and < 6 ? _npc.Record(who) : null;
    }

    // orig: EvalExpr_ (npc.c); L_004A92CA PCREGOF(who, bit) (D6Err_ at bit 32)
    private int RegisterOf()
    {
        int who = Cursor.Word();
        int bit = Cursor.Word();
        Check(bit >= 32, $"PCREGOF bit {bit}");
        return MemberWho(who) is { } m ? TestBit(m.NpcRegisters[_npc.NpcNumber], bit) : 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A91E7 ATTITUDE: the member talked to's attitude to the NPC (pc +0x1DE6 + the NPC's number), signed
    private int Attitude() => Talked.Attitudes[_npc.NpcNumber];

    // orig: EvalExpr_ (npc.c); L_004A9220 ATTITUDEOF(who)
    private int AttitudeOf() => MemberWho(Cursor.Word()) is { } m ? m.Attitudes[_npc.NpcNumber] : 0;

    // orig: EvalExpr_ (npc.c); L_004A95C1 ATHOME: whether the NPC's object is within 1,024 units of its home (+0xBC); a creature without flag 0x08
    // (+0x270) measures at its own height
    // C: the length is compared as the float's bits (a signed compare: a negative length is home)
    private int AtHome()
    {
        var self = _npc.Self;
        var body = _npc.World.CreatureObjects[_npc.Npc].CollisionBase;
        var home = ((byte)self.Flags & 0x08) == 0 ? self.WalkGoal with { Y = body.Y } : self.WalkGoal;
        return X87.BitsAbove(Length(body, home), HomeReach) ? 0 : 1;
    }

    private const float HomeReach = 1024f;

    // orig: DeltaVec_ (deep6.c); the vector between two places and its length, a float (as NpcReach measures)
    private static float Length(Vec3 from, Vec3 to)
    {
        var d = VectorMath.Delta(from, to);
        return (float)X87.Sqrt(VectorMath.Dot(d, d));
    }

    // orig: EvalExpr_ (npc.c); L_004A9706 INTALK(who): -1 any member, 0..5 that member, linked to the NPC (+0xC4) and alive (death state below 3)
    private int InTalk()
    {
        int who = Cursor.Word();
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        bool Talking(int m) => _npc.Linked(m) && _npc.Creatures[m].DeathState < 3;
        if (who == -1)
        {
            foreach (var m in _npc.PartyOrder)
            {
                if (Talking(m))
                {
                    return 1;
                }
            }
            return 0;
        }
        return who is >= 0 and < 6 && Talking(who) ? 1 : 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A9823 FIELD476: the NPC's action word (+0x108), signed
    private int ActionWord() => (short)_npc.Self.Action;

    // orig: EvalExpr_ (npc.c); L_004A985E TARGET: +0xF0
    private int Target() => _npc.Self.Target;

    // orig: EvalExpr_ (npc.c); L_004A988D TARGETISPC: the target is a member
    private int TargetIsMember() => _npc.Self.Target is >= 0 and < 6 ? 1 : 0;

    // orig: EvalExpr_ (npc.c); L_004A98D2 TARGETDIST: 1,000 without a target in play and alive, else the distance in units of 1,024 (chopped)
    private int TargetDistance()
    {
        var target = _npc.Self.Target;
        if (target == -1 || _npc.Creatures[target].InUse == 0 || _npc.Creatures[target].DeathState != 0)
        {
            return 1000;
        }
        var length = Length(_npc.World.CreatureObjects[target].CollisionBase, _npc.World.CreatureObjects[_npc.Npc].CollisionBase);
        return X87.Chop(length * PerStep);
    }

    private const double PerStep = 0.0009765625;

    // orig: EvalExpr_ (npc.c); L_004A996B HPLOST(who): most hit points less hit points, at least 0
    private int HitPointsLost()
    {
        var c = _npc.Creatures[CreatureWho(Cursor.Word())];
        var lost = c.MaxHitPoints - c.HitPoints;
        return lost < 0 ? 0 : lost;
    }

    // orig: EvalExpr_ (npc.c); L_004A9A28 HP(who): +0x1FC
    private int HitPoints() => _npc.Creatures[CreatureWho(Cursor.Word())].HitPoints;

    // orig: EvalExpr_ (npc.c); L_004A9B0A MAXHP(who): +0x1FE
    private int MaxHitPoints() => _npc.Creatures[CreatureWho(Cursor.Word())].MaxHitPoints;

    // orig: EvalExpr_ (npc.c); L_004A9BEA INRANGE(who): InWeaponRange_'s answer as it is; the NPC itself: 0
    private int InRange()
    {
        var who = CreatureWho(Cursor.Word());
        return who == _npc.Npc ? 0 : _seams.InWeaponRange(_npc.Npc, who);
    }

    // orig: EvalExpr_ (npc.c); L_004A9C7A NPCBIT4: the NPC is busy (bit 4 of +0x0E: AI flag 0x40000)
    private int Busy() => (_npc.Self.AiFlags & CreatureFlags.NpcBusy) != 0 ? 1 : 0;

    // orig: EvalExpr_ (npc.c); L_004A9CD7 NPCHASITEM(item): an entry of the NPC's stock (+0x6C) is the item (sold or not)
    private int NpcHasItem()
    {
        int item = Cursor.Word();
        foreach (var stock in _npc.Self.NpcStock)
        {
            if ((stock < 0 ? -stock : stock) == item)
            {
                return 1;
            }
        }
        return 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A9D11 PARTYHASITEM(item): a member who is the one talked to, linked, or of its group (pc +0x2758) carries it
    private int PartyHasItem()
    {
        int item = Cursor.Word();
        var group = Talked.Group;
        foreach (var m in _npc.PartyOrder)
        {
            if ((m == Member || _npc.Linked(m) || _npc.Record(m).Group == group) && _seams.ItemSlot(_npc.Record(m), item) >= 0)
            {
                return 1;
            }
        }
        return 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A9DFB NPCREG(npc, bit): another NPC's register of the member talked to; -2 this NPC (D6Err_ at bit 32)
    private int NpcRegister()
    {
        int npc = Cursor.Word();
        npc = npc == -2 ? _npc.NpcNumber : npc;
        int bit = Cursor.Word();
        Check(bit >= 32, $"NPCREG bit {bit}");
        return npc is >= 0 and < PartyMember.NpcRegisterCount ? TestBit(Talked.NpcRegisters[npc], bit) : 0;
    }

    // orig: EvalExpr_ (npc.c); L_004A9EB1 QFLAG(who, q): pc +0x1CE6; -1 the member talked to, outside 0..5 0 (D6Err_ for q 256 or more)
    private int QuestFlag()
    {
        int who = Cursor.Word();
        who = who == -1 ? Member : who;
        int q = Cursor.Word();
        Check(q >= 0x100, $"QFLAG {q}");
        return who is >= 0 and < 6 ? _npc.Record(who).QuestFlags[q] : 0;
    }

    // orig: EvalExpr_ (npc.c)
    // L_004A9F59 PARTYQFLAG(q, v): v not 0: whether a linked member's flag is v; v 0: whether none is set (D6Err_ for q 256 or more)
    private int PartyQuestFlag()
    {
        int q = Cursor.Word();
        int v = Cursor.Word();
        Check(q >= 0x100, $"PARTYQFLAG {q}");
        var answer = v == 0 ? 1 : 0;
        foreach (var m in _npc.PartyOrder)
        {
            if (!_npc.Linked(m))
            {
                continue;
            }
            var flag = _npc.Record(m).QuestFlags[q];
            if (v != 0 && flag == v)
            {
                answer = 1;
            }
            else if (v == 0 && flag != 0)
            {
                answer = 0;
            }
        }
        return answer;
    }

    // orig: EvalExpr_ (npc.c); L_004AA030 HASTRAIT(who, t): HasTrait_; -3 the target, -1 the member talked to, no other test
    private int HasTrait()
    {
        int who = Cursor.Word();
        if (who == -3)
        {
            who = _npc.Self.Target;
        }
        who = who == -1 ? Member : who;
        return _seams.Traits.HasTrait(who, Cursor.Word()) ? 1 : 0;
    }

    // orig: EvalExpr_ (npc.c); L_004AA0AE MBIT(bit): _gNpcMBits of the NPC's number
    private int MindBit() => TestBit(_npc.MindBits[_npc.NpcNumber], Cursor.Word());
}

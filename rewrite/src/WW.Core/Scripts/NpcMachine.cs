using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Scripts;

/// <summary>
/// The NPCs' script machine: a run reads one opcode byte at a time from the cursor and calls its handler until a handler yields (END, SAY, REPLY, BYE, WAIT,
/// LEAVE). Each frame the loop takes up the NPC's queued acts (struck, a member leaving, an item or gold given, a reply chosen, talk, a resume, all gone),
/// each from its handler's address, then the first waiting run when its time is up.
/// </summary>
// orig: ExecuteCode_, NPCCodeLoop_ (npc.c); as the original behaves, the jump table (72 opcodes); tests: WW.FunctionTests VmAdaptersN
// C: SAY yields: its store of 1 at [esp+0x104] follows a push, so it lands on the run's yield flag ([esp+0x100]), as the SDK says
public sealed class NpcMachine
{
    private readonly NpcTalk _npc;
    private readonly NpcExpressions _expressions;
    private readonly NpcActs _acts;
    private readonly INpcScriptSeams _seams;
    private readonly Action[] _ops;
    private bool _yield;
    private int _opcode;

    // the IF handler's result word ([esp+0x104]): an IF with a test kind above 3 answers what it last held
    private int _test;

    /// <summary>The machine over the NPCs.</summary>
    public NpcMachine(NpcTalk npc, NpcActs acts, GameRandom random, INpcScriptSeams seams)
    {
        _npc = npc;
        _acts = acts;
        _seams = seams;
        _expressions = new NpcExpressions(npc, random, seams);
        Action bad = Bad;
        _ops =
        [
            bad, End, bad, If, If, bad, bad, Jump, Say, Reply, OnReply, SetFlag, GiveItem, TakeItem, GiveGold, TakeGold,
            Skip4, NotYet11, NotYet12, Skip2, Attend, Bye, Nothing, Skip2, OnAct, Skip19, SetPcRegister, SetWorldState, ModifyMember, SetPcRegisterOf, AddAttitude, AddAttitudeOf,
            IfKey, Wait, Leave, SetPartyRegister, ClearWaits, Goto, SetMode, () => SetAiBit(CreatureFlags.Fleeing), () => SetAiBit(CreatureFlags.NpcBusy), ClearTarget, Cast, Fight, FindTarget, OnExpression, bad, AddFlag,
            AddFlag, GiveNpcItem, () => SetAiBit(CreatureFlags.ChecksSurroundings), KillMessages, Suicide, SetNpcRegister, SetPartyNpcRegister, QuestFlag, QuestFlag, QuestFlag, SetTrade, Trade, SetSell, SetGreetRange, SetByeRange, AddLeaving,
            SetGroupRegister, SetPartyRegisterIfQuest, TakePartyItem, GiveExperience, Skip44, () => SetAiBit(CreatureFlags.SpecialKind), TakePartyGold, SetMindBit,
        ];
    }

    private DialogueTalk Dialogue => _npc.Dialogue;

    private ScriptCursor Cursor => Dialogue.Cursor;

    private Creature Self => _npc.Self;

    private NpcMind Mind => _npc.Mind;

    private int Member => Dialogue.Member;

    private PartyMember Talked => _npc.Record(Member);

    /// <summary>Runs the running NPC's script from the cursor until a handler yields.</summary>
    // orig: ExecuteCode_ (npc.c); its loop (L_004AA26D) and tail (L_004ACD90)
    public void Run()
    {
        _yield = false;
        while (!_yield)
        {
            _opcode = Cursor.Byte();
            if (_opcode >= _ops.Length)
            {
                Bad();
            }
            _ops[_opcode]();
        }
        Mind.YieldMark = 0;
    }

    // the act types of the loop: struck, a member leaving, used, stolen from, given an item, given gold, a reply, talk, a resume, all gone
    private const int LeftAct = 1, ItemUsedAct = 2, ItemGivenAct = 4, GoldGivenAct = 7, ReplyAct = 8, TalkAct = 9, ResumeAct = 10, AllGoneAct = 11;

    // orig: NPCCodeLoop_ (npc.c); an act may hold the game this long (60,000 ms)
    private const int ActStopTime = 60000;

    /// <summary>
    /// One frame of the running NPC: while it is in play and alive (death state 0 or 2) each queued act runs its handler and is removed (a deferred talk may
    /// stay for the next frame); a gone or dead NPC drops its acts. Then the first waiting run resumes when its time is up, or at once for a greeting.
    /// </summary>
    // orig: NPCCodeLoop_ (npc.c); as the original behaves, its act table (12 types)
    // C: a waiting run of another kind than 0 or 1 is never removed and blocks the queue; a greeting runs only for a linked member
    public void Frame(int frameMs)
    {
        var self = Self;
        if (self.InUse == 0 || self.Mind is null || self.DeathState is not (0 or 2))
        {
            for (var i = 0; i < self.NpcActionCount; i++)
            {
                self.NpcActions[i] = self.NpcActions[i] with { Talk = null };
            }
            self.NpcActionCount = 0;
        }
        else
        {
            RunActs(self);
        }
        RunWait(frameMs);
    }

    // orig: NPCCodeLoop_ (npc.c); the act loop: a removed act moves the ones after it down, a kept one is passed
    private void RunActs(Creature self)
    {
        var i = 0;
        while (i < self.NpcActionCount)
        {
            var act = self.NpcActions[i];
            _npc.StopTime = ActStopTime;
            _npc.TalkString = null;
            Dialogue.Member = act.By;
            if (act.Act is ItemUsedAct or ItemGivenAct)
            {
                Dialogue.ActItem = act.Argument;
            }
            else if (act.Act == GoldGivenAct)
            {
                Dialogue.ActGold = act.Argument;
            }
            if (!RunAct(act, i))
            {
                i++;
                continue;
            }
            if (act.Act == TalkAct)
            {
                self.NpcActions[i] = self.NpcActions[i] with { Talk = null };
            }
            for (var j = i; j < self.NpcActionCount - 1; j++)
            {
                self.NpcActions[j] = self.NpcActions[j + 1];
            }
            self.NpcActionCount--;
        }
    }

    // orig: NPCCodeLoop_ (npc.c); one act by its type: whether it is removed
    // C: types 5, 6 and above 11 run their handler without linking (a type above 15 reads past the handlers: a fault here)
    private bool RunAct(NpcAction act, int index)
    {
        switch (act.Act)
        {
            case 0 or ItemUsedAct or 3 or ItemGivenAct or GoldGivenAct:
                RunLinked(act.Act);
                return true;
            case LeftAct:
                _seams.PurgeWaits(_npc.Npc, Member);
                if (Mind.Handlers[LeftAct] != -1)
                {
                    RunAt(Mind.Handlers[LeftAct]);
                }
                else
                {
                    _seams.Adios(_npc.Npc, Member);
                }
                return true;
            case ReplyAct:
                _seams.ReplyChosen(Member, act.Argument + act.Extra);
                Cursor.Pc = act.Resume;
                Dialogue.Reply = act.Argument;
                Run();
                return true;
            case TalkAct:
                if (_seams.ReplyPending(Member))
                {
                    return true;
                }
                if ((Self.AiFlags & CreatureFlags.NpcBusy) != 0)
                {
                    return _seams.PriorTalk(_npc.Npc, Member, index);
                }
                _seams.Talk(index);
                return true;
            case ResumeAct:
                RunAt(act.Resume);
                return true;
            default:
                var handler = act.Act < NpcMind.HandlerCount + 1 && act.Act >= 0
                    ? Mind.Handlers[act.Act]
                    : throw new ScriptFault($"act type {act.Act} past the handlers");
                if (handler != -1)
                {
                    RunAt(handler);
                }
                return true;
        }
    }

    // orig: NPCCodeLoop_ (npc.c); L_004AD1F3: the acts that link the member before their handler runs
    private void RunLinked(int type)
    {
        var handler = Mind.Handlers[type];
        if (handler == -1)
        {
            return;
        }
        if (!_npc.Linked(Member))
        {
            _seams.Link(Member);
        }
        RunAt(handler);
    }

    private void RunAt(int pc)
    {
        Cursor.Pc = pc;
        Run();
    }

    // orig: NPCCodeLoop_ (npc.c); the waiting runs: the first only, kind 0 when its time is up (frame ms >= ms left), kind 1 at once for a linked member
    private void RunWait(int frameMs)
    {
        if (Self.Mind is not { } mind || mind.Waits.Count == 0)
        {
            return;
        }
        var wait = mind.Waits[0];
        Dialogue.Member = wait.Member;
        _npc.TalkString = null;
        if (wait.Kind == 0)
        {
            if (frameMs < wait.MsLeft)
            {
                wait.MsLeft -= frameMs;
                return;
            }
            mind.Waits.RemoveAt(0);
            RunAt(wait.Resume);
            return;
        }
        if (wait.Kind == 1)
        {
            Cursor.Pc = wait.Resume;
            mind.Waits.RemoveAt(0);
            if (_npc.Linked(Member))
            {
                Run();
            }
        }
    }

    private static void Check(bool bad, string what)
    {
        if (bad)
        {
            throw new ScriptFault(what);
        }
    }

    /// <summary>A value operand: a kind byte, then a constant word (0) or an expression (1); another kind is reported and is 0, reading nothing more.</summary>
    // orig: ExecuteCode_ (npc.c); the operand every value-taking handler reads inline; D6Debug_ "DATATYPE INVALID" for another kind
    private int Value() => Cursor.Byte() switch
    {
        0 => Cursor.Word(),
        1 => _expressions.Evaluate(Cursor.Byte()),
        _ => 0,
    };

    // the stand-in for the caller's edi that SetNPCMode_ stores for a mode it does not know (BUG modelled in NpcActs.SetMode)
    private const int StaleAnimation = 0;

    // orig: ExecuteCode_ (npc.c); L_004ACD73: opcodes 00, 02, 05, 06, 2E and above 0x47, "COMMAND ERROR" (D6Err_)
    private void Bad() => throw new ScriptFault($"COMMAND ERROR: ({_opcode})");

    // orig: ExecuteCode_ (npc.c); L_004AA890: a word skipped, then "COMMAND NYI" (D6Err_)
    private void NotYet11()
    {
        Cursor.Pc += 2;
        throw new ScriptFault("COMMAND NYI: (17)");
    }

    // orig: ExecuteCode_ (npc.c); L_004AA8B1: "COMMAND NYI" (D6Err_)
    private void NotYet12() => throw new ScriptFault("COMMAND NYI: (18)");

    // orig: ExecuteCode_ (npc.c); L_004AA529 END: yields
    private void End() => _yield = true;

    // orig: ExecuteCode_ (npc.c); L_004ACD90: opcode 0x16 does nothing
    private void Nothing()
    {
    }

    // orig: ExecuteCode_ (npc.c); L_004AA2C3 IF / IFNOT: an expression, a test byte, a value; when it holds the next 3 bytes (a JUMP) are skipped
    // BUG: a test kind above 3 leaves the result word as the last IF of this run left it (and as the stack held it at the run's start: 0 here)
    private void If()
    {
        var left = _expressions.Evaluate(Cursor.Byte());
        var test = Cursor.Byte();
        var right = Value();
        _test = test switch
        {
            0 => left == right ? 1 : 0,
            1 => left != right ? 1 : 0,
            2 => left < right ? 1 : 0,
            3 => left > right ? 1 : 0,
            _ => _test,
        };
        if (_opcode == 4)
        {
            _test = _test == 0 ? 1 : 0;
        }
        if (_test != 0)
        {
            Cursor.Pc += 3;
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AA435 JUMP addr
    private void Jump() => Cursor.Pc = Cursor.Word();

    // orig: ExecuteCode_ (npc.c); L_004AA44F SAY str: ResponseMsg_ with no answers; yields
    private void Say()
    {
        int text = Cursor.Word();
        _yield = true;
        _seams.Say(text, Cursor.Pc, 0, 0);
    }

    // orig: ExecuteCode_ (npc.c); L_004AA496 REPLY n, str, n answer strings: ResponseMsg_ with the first answer, resuming after the list; yields
    // C: the first answer's word is read even when n is 0
    private void Reply()
    {
        var count = Cursor.Byte();
        Dialogue.ReplyCount = count;
        Check(count > 16, "MAX_REPLY Exceeded");
        int text = Cursor.Word();
        int first = (short)(Cursor.Code[Cursor.Pc] | (Cursor.Code[Cursor.Pc + 1] << 8));
        Cursor.Pc += 2 * count;
        _seams.Say(text, Cursor.Pc, count, first);
        _yield = true;
    }

    // orig: ExecuteCode_ (npc.c); L_004AA539 ONREPLY n, n addresses (D6Err_ with no reply, a reply past n, n above 32)
    private void OnReply()
    {
        Check(Dialogue.Reply == -1, "ONREPLY Not Set");
        var count = Cursor.Byte();
        Check(count <= Dialogue.Reply, "Reply Exceeds Branches");
        Check(count > DialogueTalk.Branches, "Max. Branches Exceeded");
        for (var i = 0; i < count; i++)
        {
            Dialogue.Branch[i] = Cursor.Word();
        }
        Cursor.Pc = Dialogue.Branch[Dialogue.Reply];
    }

    private int FlagIndex()
    {
        int flag = Cursor.Word();
        Check(flag >= NpcMind.FlagCount, $"Flag# {flag} Out Of Range");
        Check(flag < 0, $"Flag# {flag} before the flags");
        return flag;
    }

    // orig: ExecuteCode_ (npc.c); L_004AA5EB SETFLAG f, value: NPC record +0x24 (D6Err_ at 32 or more)
    private void SetFlag()
    {
        var flag = FlagIndex();
        Mind.Flags[flag] = (short)Value();
    }

    // orig: ExecuteCode_ (npc.c); L_004ABDB2 ADDFLAG (0x2F) / SUBFLAG (0x30) f, value
    private void AddFlag()
    {
        var flag = FlagIndex();
        var v = Value();
        Mind.Flags[flag] = (short)(_opcode == 0x2F ? Mind.Flags[flag] + v : Mind.Flags[flag] - v);
    }

    // orig: ExecuteCode_ (npc.c); L_004AA70E GIVEITEM item: NetMsg_GIVEITEMTOPC_ to the member talked to
    private void GiveItem() => _seams.GiveItem(Member, Cursor.Word());

    // orig: ExecuteCode_ (npc.c); L_004AA74C TAKEITEM item: NetMsg_TAKEITEMFROMPC_
    private void TakeItem() => _seams.TakeItem(Member, Cursor.Word());

    // orig: ExecuteCode_ (npc.c); L_004AA781 GIVEGOLD n: the member gets n, the purse (+0x20) loses n but not below 0
    // C: the purse is not asked whether it holds n
    private void GiveGold()
    {
        int gold = Cursor.Word();
        _seams.Gold(Member, gold);
        Mind.Purse -= gold;
        if (Mind.Purse < 0)
        {
            Mind.Purse = 0;
        }
        _seams.TellStock(_npc.Npc, -1);
    }

    // orig: ExecuteCode_ (npc.c); L_004AA7E5 TAKEGOLD n: no more than the member carries (pc +0x108), into the purse
    private void TakeGold()
    {
        int gold = Cursor.Word();
        var has = Talked.Gold;
        gold = gold >= has ? has : gold;
        _seams.Gold(Member, -gold);
        Mind.Purse += gold;
        _seams.TellStock(_npc.Npc, -1);
    }

    // orig: ExecuteCode_ (npc.c); L_004AA875: two words skipped
    private void Skip4() => Cursor.Pc += 4;

    // orig: ExecuteCode_ (npc.c); L_004AA9F8: one word skipped (opcodes 0x13, 0x17)
    private void Skip2() => Cursor.Pc += 2;

    // orig: ExecuteCode_ (npc.c); L_004AA9A1: three words read, the second a flag (D6Err_ at 32 or more); no effect
    private void Skip19()
    {
        Cursor.Pc += 2;
        int flag = Cursor.Word();
        Check(flag >= NpcMind.FlagCount, $"Flag# {flag}");
        Cursor.Pc += 2;
    }

    // orig: ExecuteCode_ (npc.c); L_004ABA99 SETBIT20, L_004ABAEF SETBUSY, L_004ABF5D SETBIT8, L_004ACBA4 SETBIT4 on: one AI flag bit set or cleared
    private void SetAiBit(int bit)
    {
        if (Cursor.Word() != 0)
        {
            Self.AiFlags |= bit;
            return;
        }
        Self.AiFlags &= ~bit;
    }

    // orig: ExecuteCode_ (npc.c); L_004AA8C3 ATTEND: the NPC attends the member talked to, stops, and goes ready
    private void Attend()
    {
        _npc.Attend(Member);
        Self.AiFlags &= ~CreatureFlags.Fleeing;
        Self.PathCost = 0;
        _acts.SetMode(_npc.Npc, 0, StaleAnimation);
    }

    // orig: ExecuteCode_ (npc.c); L_004AA900 BYE: yields; the NPC said goodbye (+0x64 = 1) and goes ready
    private void Bye()
    {
        _yield = true;
        Mind.RunState = 1;
        _acts.SetMode(_npc.Npc, 0, StaleAnimation);
    }

    // orig: ExecuteCode_ (npc.c); L_004AB766 LEAVE word: the NPC leaves (+0x64 = 2); yields
    private void Leave()
    {
        Mind.RunState = 2;
        Cursor.Pc += 2;
        _yield = true;
    }

    // orig: ExecuteCode_ (npc.c); L_004AA926 ONACT slot, addr (D6Err_ for a slot above 16)
    private void OnAct()
    {
        var slot = Cursor.Byte();
        Check(slot > NpcMind.HandlerCount, $"ONACT ACTION Out of Range ({slot})");
        Mind.Handlers[slot] = Cursor.Word();
    }

    private static void SetBit(PartyMember m, int register, int bit, int on)
    {
        var mask = 1u << (bit & 31);
        m.NpcRegisters[register] = on != 0 ? m.NpcRegisters[register] | mask : m.NpcRegisters[register] & ~mask;
    }

    private int BitOperand()
    {
        int bit = Cursor.Word();
        Check(bit >= 32, $"bit {bit}");
        return bit;
    }

    // orig: ExecuteCode_ (npc.c); L_004AAA04 SETPCREG bit, on: the NPC's register of the member talked to (pc +0x1EA8 + 4 * the NPC's number)
    private void SetPcRegister()
    {
        var bit = BitOperand();
        int on = Cursor.Word();
        SetBit(Talked, _npc.NpcNumber, bit, on);
        _seams.TellRegisters(_npc.NpcNumber, Member);
    }

    // orig: ExecuteCode_ (npc.c)
    // L_004AAAAF SETPCREGOF who, bit, on: who -3 the target (or, outside 0..5, the member talked to), -1 the member talked to
    private void SetPcRegisterOf()
    {
        int who = Cursor.Word();
        if (who == -3)
        {
            who = Self.Target is >= 0 and < 6 ? Self.Target : Member;
        }
        who = who == -1 ? Member : who;
        var bit = BitOperand();
        int on = Cursor.Word();
        SetBit(_npc.Record(who), _npc.NpcNumber, bit, on);
        _seams.TellRegisters(_npc.NpcNumber, who);
    }

    // orig: ExecuteCode_ (npc.c); L_004AAB99 SETWSTATE spoke, n, v (D6Err_ for a spoke of 16 or more, n of 256 or more)
    private void SetWorldState()
    {
        int spoke = Cursor.Word();
        Check(spoke >= 0x10, $"Spoke# {spoke}");
        int n = Cursor.Word();
        Check(n >= 0x100, $"Flag# {n}");
        Dialogue.States.All[(spoke << 8) + n] = (byte)Cursor.Word();
    }

    // orig: ExecuteCode_ (npc.c); L_004AAC44 MODPC who, kind, value: the sub-table (kinds 1 to 10)
    private void ModifyMember()
    {
        int who = Cursor.Word();
        who = who == -1 ? Member : who;
        int kind = Cursor.Word();
        var v = Value();
        switch (kind)
        {
            case 1: Heal(who, v); break;
            case 2: RaiseMaxHitPoints(who, v); break;
            case 3 or 4: StepAbility(who, v, kind == 3); break;
            case 5:
                if (!_seams.Traits.HasTrait(who, v))
                {
                    _seams.ChangeLine(who, kind, v);
                    _seams.GiveTrait(_npc.Record(who), v);
                    _seams.TellMember(who, 1);
                }
                break;
            case 6:
                if (_seams.Traits.HasTrait(who, v))
                {
                    _seams.ChangeLine(who, kind, v);
                    _seams.TakeTrait(_npc.Record(who), v);
                    _seams.TellMember(who, 1);
                }
                break;
            case 7:
                if (!_seams.HasSpell(_npc.Record(who), v))
                {
                    _seams.ChangeLine(who, kind, _seams.ItemSpells.ItemSpell(v));
                    _seams.LearnSpell(_npc.Record(who), v);
                    _seams.TellMember(who, 1);
                }
                break;
            case 8:
                if (_seams.HasSpell(_npc.Record(who), v))
                {
                    _seams.ChangeLine(who, kind, _seams.ItemSpells.ItemSpell(v));
                    _seams.ForgetSpell(_npc.Record(who), v);
                    _seams.TellMember(who, 1);
                }
                break;
            case 9:
                if (_seams.SkillLevel(_npc.Record(who), v) < 12)
                {
                    _seams.ChangeLine(who, kind, v);
                    _npc.Record(who).SkillPoints[v] += 100;
                    _seams.TellMember(who, 2);
                }
                break;
            case 10:
                _seams.Poison(who, v);
                _seams.ChangeLine(who, kind, v);
                _seams.TellMember(who, 0);
                break;
        }
    }

    // orig: ExecuteCode_ (npc.c); MODPC kind 1 (L_004AAD09): a living creature's hit points change (0: healed to its most); at 0 or less it is left 1
    // and takes 1,000 damage, else they are cut to its most; a member's sheet keeps the new hit points
    private void Heal(int who, int v)
    {
        var c = _npc.Creatures[who];
        if (c.DeathState >= 3)
        {
            return;
        }
        if (v == 0)
        {
            v = c.MaxHitPoints - c.HitPoints;
        }
        _seams.ChangeLine(who, 1, v);
        c.HitPoints = (short)(c.HitPoints + v);
        if (c.HitPoints <= 0)
        {
            c.HitPoints = 1;
            _seams.Kill(who);
        }
        else if (c.HitPoints > c.MaxHitPoints)
        {
            c.HitPoints = c.MaxHitPoints;
        }
        if (who < Party.Size)
        {
            _npc.Record(who).HitPoints = c.HitPoints;
        }
        _seams.TellMember(who, 0);
    }

    // orig: ExecuteCode_ (npc.c)
    // MODPC kind 2 (L_004AAE54): the most hit points change (at least 1), the hit points cut to them; a member's sheet keeps both
    private void RaiseMaxHitPoints(int who, int v)
    {
        var c = _npc.Creatures[who];
        _seams.ChangeLine(who, 2, v);
        c.MaxHitPoints = (short)(c.MaxHitPoints + v);
        if (c.MaxHitPoints < 1)
        {
            c.MaxHitPoints = 1;
        }
        if (c.HitPoints > c.MaxHitPoints)
        {
            c.HitPoints = c.MaxHitPoints;
        }
        if (who < Party.Size)
        {
            var m = _npc.Record(who);
            m.MaxHitPoints = c.MaxHitPoints;
            m.HitPoints = c.HitPoints;
        }
        _seams.TellMember(who, 0);
    }

    // orig: ExecuteCode_ (npc.c)
    // MODPC kinds 3 and 4 (L_004AAF34, L_004AAFC7): an ability up to 24 or down to 1, mirrored on the member's creature (+0x1CC)
    private void StepAbility(int who, int ability, bool up)
    {
        var m = _npc.Record(who);
        if (up ? m.Abilities[ability] >= 0x18 : m.Abilities[ability] <= 1)
        {
            return;
        }
        _seams.ChangeLine(who, up ? 3 : 4, ability);
        m.Abilities[ability] += (short)(up ? 1 : -1);
        Mirror(_npc.Creatures[who], ability) = m.Abilities[ability];
        _seams.TellMember(who, 1);
    }

    // orig: ExecuteCode_ (npc.c); the creature's ability words at +0x1CC + 2a
    internal static ref short Mirror(Creature c, int ability)
    {
        switch (ability)
        {
            case 0: return ref c.Strength;
            case 1: return ref c.Spot;
            case 4: return ref c.Sneak;
            case 7: return ref c.Level;
            case 2 or 3: return ref c.OtherAbilities[ability - 2];
            case 5 or 6: return ref c.OtherAbilities[ability - 3];
            default: throw new ScriptFault($"ability {ability} beyond the creature's words");
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AB34C ADDATTITUDE value: the member talked to's attitude to the NPC, kept within -100..100
    private void AddAttitude()
    {
        AddAttitude(Member, Value());
    }

    // orig: ExecuteCode_ (npc.c); L_004AB445 ADDATTITUDEOF who, value: -1 the member talked to, no other test
    private void AddAttitudeOf()
    {
        int who = Cursor.Word();
        AddAttitude(who == -1 ? Member : who, Value());
    }

    private void AddAttitude(int who, int v)
    {
        var m = _npc.Record(who);
        var a = m.Attitudes[_npc.NpcNumber] + v;
        m.Attitudes[_npc.NpcNumber] = (sbyte)(a > 100 ? 100 : a < -100 ? -100 : a);
        _seams.TellRegisters(_npc.NpcNumber, who);
    }

    // orig: ExecuteCode_ (npc.c); L_004AB55A IFKEY rsp: the typed talk matches keyword rsp (case aside, '&' ends a match as a wildcard and, with no
    // keyword yet, finds the lexicon's keyword of the text before it): the next 3 bytes are skipped and the answer is no longer owed; no talk: nothing owed
    private void IfKey()
    {
        int index = Cursor.Word();
        if (_npc.TalkString is not { } talk)
        {
            _npc.Answering = 0;
            return;
        }
        var key = _npc.Mind.Script.Keywords[index];
        for (var i = 0; ; i++)
        {
            var k = i < key.Length ? key[i] : (byte)0;
            var t = i < talk.Length ? talk[i] : (byte)0;
            if (k == (byte)'&')
            {
                if (_npc.TalkKey == -1)
                {
                    _npc.TalkKey = _seams.FindKey(key[..i]);
                }
                break;
            }
            if (Upper(t) != Upper(k))
            {
                return;
            }
            if (k == 0)
            {
                break;
            }
        }
        Cursor.Pc += 3;
        _npc.Answering = 0;
    }

    // orig: _toupper_ (toupper); the C run time's: a to z only
    private static int Upper(byte c) => c is >= (byte)'a' and <= (byte)'z' ? c - 32 : c;

    // orig: ExecuteCode_ (npc.c); L_004AB67B WAIT ms: the member's waits and acts are dropped first; then, with room, a waiting run resumes after the
    // operand and the run yields; a full queue (16) neither waits nor yields
    private void Wait()
    {
        int ms = Cursor.Word();
        _seams.DropWaits(Member);
        if (Mind.Waits.Count >= NpcMind.QueueSize)
        {
            return;
        }
        Mind.Waits.Add(new ScriptWait { Member = (short)Member, Kind = 0, Resume = (short)Cursor.Pc, MsLeft = ms });
        _yield = true;
    }

    // orig: ExecuteCode_ (npc.c); L_004AB893 CLEARWAITS
    private void ClearWaits() => Mind.Waits.Clear();

    // a member the NPC talks with: its creature in play and alive (death state 0) and linked
    private bool InTalk(int m) => _npc.Creatures[m].InUse != 0 && _npc.Creatures[m].DeathState == 0 && _npc.Linked(m);

    // orig: ExecuteCode_ (npc.c); L_004AB78F SETPARTYREG bit, on: for every member in the talk
    private void SetPartyRegister()
    {
        var bit = BitOperand();
        int on = Cursor.Word();
        foreach (var m in _npc.PartyOrder)
        {
            if (InTalk(m))
            {
                SetBit(_npc.Record(m), _npc.NpcNumber, bit, on);
                _seams.TellRegisters(_npc.NpcNumber, m);
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AB8A7 GOTO bsp, nav: nav 0 stops the walk home; else the NPC walks to the nav point (its home +0xBC), the path
    // words cleared, when the point's index is above 0
    private void Goto()
    {
        int bsp = Cursor.Word();
        int nav = Cursor.Word();
        if (nav == 0)
        {
            Self.AiFlags &= ~CreatureFlags.Npc;
            return;
        }
        if (!_seams.NavPoint(bsp, nav, out var at))
        {
            return;
        }
        Self.WalkGoal = at;
        Self.PathCost = 0;
        Array.Clear(Self.PathState);
        Self.AiFlags |= CreatureFlags.Npc;
        _seams.TellWalk(_npc.Npc);
    }

    // orig: ExecuteCode_ (npc.c); L_004ABA68 SETMODE mode: SetNPCMode_
    private void SetMode() => _acts.SetMode(_npc.Npc, Cursor.Word(), StaleAnimation);

    // orig: ExecuteCode_ (npc.c); L_004ABB3F CLEARTARGET: it attends nobody and has no target
    private void ClearTarget()
    {
        _npc.Attend(0xFF);
        Self.Target = -1;
        Self.TargetFlag = 0;
    }

    // orig: ExecuteCode_ (npc.c); the three spell items an NPC casts on itself
    private const int FirstSelfSpell = 0x3F1, LastSelfSpell = 0x3F3;

    // orig: ExecuteCode_ (npc.c)
    // L_004ABB71 CAST spell: the NPC goes ready (SetNPCMode_ mode 0); the self spells on itself, others at its target (none: nothing)
    private void Cast()
    {
        int spell = Cursor.Word();
        _acts.SetMode(_npc.Npc, 0, StaleAnimation);
        if (spell is >= FirstSelfSpell and <= LastSelfSpell)
        {
            Self.CurrentSpell = _seams.ItemSpells.ItemSpell(spell);
            _seams.Cast(_npc.Npc, _npc.Npc);
            return;
        }
        if (Self.Target == -1)
        {
            return;
        }
        Self.CurrentSpell = _seams.ItemSpells.ItemSpell(spell);
        _seams.Cast(_npc.Npc, Self.Target);
        Self.TargetFlag = 1;
    }

    // orig: ExecuteCode_ (npc.c); L_004ABC44 FIGHT: ready, then at its target
    private void Fight()
    {
        _acts.SetMode(_npc.Npc, 0, StaleAnimation);
        if (Self.Target == -1)
        {
            return;
        }
        _seams.Fight(_npc.Npc, Self.Target);
        Self.TargetFlag = 1;
    }

    // orig: ExecuteCode_ (npc.c); L_004ABC95 FINDTARGET kind, reach: kind -2 the Mavin's search, else NPCFindTarget_ within reach × 1,024 (a float)
    private void FindTarget()
    {
        int kind = Cursor.Word();
        int reach = Cursor.Word();
        if (kind == -2)
        {
            _acts.FindMavinTarget();
            return;
        }
        _acts.FindTarget(kind, (float)(reach * 1024.0));
    }

    // orig: ExecuteCode_ (npc.c); L_004ABCFC ONEXPR n, expression, JUMP default, n addresses (D6Err_ for n above 32)
    private void OnExpression()
    {
        var count = Cursor.Byte();
        Check(count > DialogueTalk.Branches, "ONEXPR Max. Branches Exceeded");
        var v = _expressions.Evaluate(Cursor.Byte());
        if (v < 0 || v >= count)
        {
            return;
        }
        Cursor.Pc += 3;
        for (var i = 0; i < count; i++)
        {
            Dialogue.Branch[i] = Cursor.Word();
        }
        Cursor.Pc = Dialogue.Branch[v];
    }

    // orig: ExecuteCode_ (npc.c); L_004ABEB2 GIVENPCITEM item: every stock entry of the item (sold or not) is given to the member talked to
    private void GiveNpcItem()
    {
        int item = Cursor.Word();
        for (var i = 0; i < Self.NpcStock.Length; i++)
        {
            var stock = Self.NpcStock[i];
            if ((stock < 0 ? -stock : stock) != item)
            {
                continue;
            }
            Self.NpcStock[i] = 0;
            Self.NpcPrices[i] = 0;
            _seams.GiveItem(Member, item);
            _seams.TellStock(_npc.Npc, i);
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004ABFB3 KILLMSGQ
    private void KillMessages() => _seams.KillMessages(_npc.Npc, -1);

    // orig: ExecuteCode_ (npc.c); L_004ABFC7 SUICIDE: MonsterSuicide_
    private void Suicide() => _seams.Suicide(_npc.Npc);

    // orig: ExecuteCode_ (npc.c)
    // L_004ABFDB SETNPCREG npc, bit, on: another NPC's register of the member talked to (-2 this NPC; outside 0..191 nothing)
    private void SetNpcRegister()
    {
        int npc = Cursor.Word();
        npc = npc == -2 ? _npc.NpcNumber : npc;
        var bit = BitOperand();
        int on = Cursor.Word();
        if (npc is >= 0 and < PartyMember.NpcRegisterCount)
        {
            SetBit(Talked, npc, bit, on);
            _seams.TellRegisters(npc, Member);
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC0B3 SETPARTYNPCREG npc, bit, on: for every member in the talk
    private void SetPartyNpcRegister()
    {
        int npc = Cursor.Word();
        npc = npc == -2 ? _npc.NpcNumber : npc;
        var bit = BitOperand();
        int on = Cursor.Word();
        if (npc is < 0 or >= PartyMember.NpcRegisterCount)
        {
            return;
        }
        foreach (var m in _npc.PartyOrder)
        {
            if (InTalk(m))
            {
                SetBit(_npc.Record(m), npc, bit, on);
                _seams.TellRegisters(npc, m);
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC1E7 SETQFLAG, L_004AC315 ADDQFLAG / SUBQFLAG who, q, value: pc +0x1CE6; who below 0 the member talked to,
    // 6 or more nobody; sent when this machine controls a multi-player game (D6Err_ for q of 256 or more)
    private void QuestFlag()
    {
        int who = Cursor.Word();
        who = who < 0 ? Member : who;
        int q = Cursor.Word();
        Check(q >= 0x100, $"QFlag# {q}");
        var v = (byte)Value();
        if (who >= Party.Size)
        {
            return;
        }
        var m = _npc.Record(who);
        m.QuestFlags[q] = _opcode switch
        {
            0x37 => v,
            0x38 => (byte)(m.QuestFlags[q] + v),
            _ => (byte)(m.QuestFlags[q] - v),
        };
        if (_npc.MultiPlayer && _npc.Controller)
        {
            _seams.TellQuestFlag(who, q);
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC451 SETTRADE on: +0x66
    private void SetTrade() => Mind.Trade = (byte)Cursor.Word();

    // orig: ExecuteCode_ (npc.c); L_004AC48C TRADE: the trade window opens when the NPC trades
    private void Trade()
    {
        if (Mind.Trade != 0)
        {
            _seams.OpenTrade(Member, _npc.Npc);
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC4B0 SETSELL item, on: the item leaves the sell list (+0x9C); on, it takes the first empty entry
    private void SetSell()
    {
        int item = Cursor.Word();
        int on = Cursor.Word();
        var list = Mind.SellList;
        for (var i = 0; i < list.Length; i++)
        {
            if (list[i] == item)
            {
                list[i] = 0;
            }
        }
        if (on == 0)
        {
            return;
        }
        var free = Array.IndexOf(list, (short)0);
        if (free >= 0)
        {
            list[free] = (short)item;
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC55F SETE8 n: the greeting range (+0xE8)
    private void SetGreetRange() => Self.NpcGreetRange = Cursor.Word();

    // orig: ExecuteCode_ (npc.c); L_004AC590 SETEC n: the farewell range (+0xEC)
    private void SetByeRange() => Self.NpcByeRange = Cursor.Word();

    // orig: ExecuteCode_ (npc.c)
    // L_004AC5C7 ADDPCLIST: the member talked to is to be seen off (+0xF8) unless listed, when a member of its group is linked
    private void AddLeaving()
    {
        if (Mind.Leaving.Contains((byte)Member))
        {
            return;
        }
        var group = Talked.Group;
        foreach (var m in _npc.PartyOrder)
        {
            if (_npc.Record(m).Group == group && _npc.Linked(m))
            {
                Mind.Leaving.Add((byte)Member);
                return;
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC6A6 SETGROUPREG bit, on: for every member in play of the talked member's group
    private void SetGroupRegister()
    {
        var bit = BitOperand();
        int on = Cursor.Word();
        var group = Talked.Group;
        foreach (var m in _npc.PartyOrder)
        {
            if (_npc.Creatures[m].InUse != 0 && _npc.Record(m).Group == group)
            {
                SetBit(_npc.Record(m), _npc.NpcNumber, bit, on);
                _seams.TellRegisters(_npc.NpcNumber, m);
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC7AE SETPARTYREGIFQ bit, on, q, v: for every linked member in play whose quest flag q is v
    private void SetPartyRegisterIfQuest()
    {
        var bit = BitOperand();
        int on = Cursor.Word();
        int q = Cursor.Word();
        int v = Cursor.Word();
        foreach (var m in _npc.PartyOrder)
        {
            if (_npc.Creatures[m].InUse != 0 && _npc.Linked(m) && _npc.Record(m).QuestFlags[q] == v)
            {
                SetBit(_npc.Record(m), _npc.NpcNumber, bit, on);
                _seams.TellRegisters(_npc.NpcNumber, m);
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC8D0 TAKEPARTYITEM item, once: from the linked members in play; once above 0 one item only
    private void TakePartyItem()
    {
        int item = Cursor.Word();
        int once = Cursor.Word();
        var searching = true;
        for (var k = 0; k < _npc.PartyOrder.Count && searching; k++)
        {
            var m = _npc.PartyOrder[k];
            if (_npc.Creatures[m].InUse == 0 || !_npc.Linked(m))
            {
                continue;
            }
            while (_seams.ItemSlot(_npc.Record(m), item) >= 0 && searching)
            {
                _seams.TakeItem(m, item);
                if (once > 0)
                {
                    searching = false;
                }
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004AC9BA GIVEEXP who, value: experience owed (paid at the frame's end) to the member talked to (who below 0), to
    // the members of its player (who above 0) or to all (0); members in play and alive only
    private void GiveExperience()
    {
        int who = Cursor.Word();
        var v = Value();
        bool Alive(int m) => _npc.Creatures[m].InUse != 0 && _npc.Creatures[m].DeathState == 0;
        if (who < 0)
        {
            if (Alive(Member))
            {
                _npc.ExperienceOwed[Member] += v;
            }
            return;
        }
        foreach (var m in _npc.PartyOrder)
        {
            if (Alive(m) && (who == 0 || _npc.Record(m).Player == Talked.Player))
            {
                _npc.ExperienceOwed[m] += v;
            }
        }
    }

    // orig: ExecuteCode_ (npc.c); L_004ACB0A: a word and a value read, nothing done
    private void Skip44()
    {
        Cursor.Pc += 2;
        Value();
    }

    // orig: ExecuteCode_ (npc.c); L_004ACBF3 TAKEPARTYGOLD n: n gold (0 all) from the members in play who are linked or of the talked member's group,
    // into the purse
    private void TakePartyGold()
    {
        int amount = Cursor.Word();
        var all = amount == 0;
        var left = all ? AllGold : amount;
        var group = Talked.Group;
        for (var k = 0; k < _npc.PartyOrder.Count && left > 0; k++)
        {
            var m = _npc.PartyOrder[k];
            var record = _npc.Record(m);
            if (_npc.Creatures[m].InUse == 0 || !(_npc.Linked(m) || record.Group == group))
            {
                continue;
            }
            var take = all || record.Gold < left ? record.Gold : left;
            if (!all)
            {
                left -= take;
            }
            if (take > 0)
            {
                _seams.Gold(m, -take);
                Mind.Purse += take;
            }
        }
        _seams.TellStock(_npc.Npc, -1);
    }

    private const int AllGold = 10_000_000;

    // orig: ExecuteCode_ (npc.c); L_004ACD0B SETMBIT bit, on: the NPC's global bits (bits 0 to 31 only)
    private void SetMindBit()
    {
        int bit = Cursor.Word();
        int on = Cursor.Word();
        if (bit is < 0 or > 31)
        {
            return;
        }
        var bits = _npc.MindBits;
        bits[_npc.NpcNumber] = on != 0 ? bits[_npc.NpcNumber] | (1u << bit) : bits[_npc.NpcNumber] & ~(1u << bit);
    }
}

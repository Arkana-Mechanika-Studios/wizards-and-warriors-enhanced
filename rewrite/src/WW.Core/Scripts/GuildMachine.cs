using WW.Core.Characters;

namespace WW.Core.Scripts;

/// <summary>
/// The guildmasters' script machine: a run reads one opcode byte at a time from the cursor and calls its handler, until a handler yields (END, REPLY, WAIT).
/// Each frame the loop runs every queued event (a button, an item button, a reply) from its handler's address, then the first waiting run when its time is up.
/// </summary>
// orig: GMExecuteCode_, GMCodeLoop_ (guild.c); as the original behaves, the jump table (54 opcodes)
// tests: WW.FunctionTests VmAdaptersG
// C: SAY yields: its store of 1 at [esp+0x204] follows a push, so it lands on the run's yield flag ([esp+0x200]), as the SDK says
public sealed class GuildMachine
{
    private readonly DialogueTalk _talk;
    private readonly GuildmasterRecord _gm;
    private readonly GuildExpressions _expressions;
    private readonly IGuildScriptSeams _seams;
    private readonly Action[] _ops;
    private bool _yield;

    // the IF handler's result word ([esp+0x204]): an IF with a test kind above 3 answers what it last held
    private int _test;

    /// <summary>The machine over a guildmaster's record.</summary>
    public GuildMachine(DialogueTalk talk, GuildmasterRecord gm, GameRandom random, IGuildScriptSeams seams)
    {
        _talk = talk;
        _gm = gm;
        _seams = seams;
        _expressions = new GuildExpressions(talk, gm, random, seams);
        Action bad = Bad;
        _ops =
        [
            bad, End, bad, If, If, bad, bad, Jump, Say, Reply, OnReply, SetFlag, GiveItem, TakeItem, GiveGold, TakeGold,
            Skip4, OnAct, NpcCheck, SetRegister, SetWorldState, ModifyMember, SetRegisterOf, AddAttitude, AddAttitudeOf, IfKey, Wait, SetLocalRegister, ClearWaits, Skip2, OnExpression, bad,
            AddFlag, AddFlag, PurgeMessages, QuestFlag, QuestFlag, QuestFlag, Exit, SetGuildRank, SetRoleMark, SetRole, Journal, JournalOff, Timer0, Timer1, TakeQuantity, JournalAll,
            TakeLocalItem, TakeLocalQuantity, AddShopItem, GiveExperience, Nothing34, SetUniqueBit,
        ];
    }

    private ScriptCursor Cursor => _talk.Cursor;

    private PartyMember Talked => _talk.Record(_talk.Member);

    private int _opcode;

    /// <summary>Runs the script from the cursor until a handler yields (END, SAY, REPLY, WAIT).</summary>
    // orig: GMExecuteCode_ (guild.c); its loop (L_0054C849) and tail (L_0054EAD4)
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
        _gm.YieldMark = 0;
    }

    /// <summary>
    /// One frame of the guildmaster: every queued event runs (and is removed), in order, those posted meanwhile too; then the first waiting run resumes when its
    /// time is up (or at once for a greeting).
    /// </summary>
    // orig: GMCodeLoop_ (guild.c); as the original behaves, its event table (7 types)
    // C: a waiting run of another kind than 0 or 1 is never removed and blocks the queue
    public void Frame(int frameMs)
    {
        while (_gm.Events.Count > 0)
        {
            var ev = _gm.Events[0];
            _talk.ActItem = 0;
            _talk.Member = ev.Member;
            if (ev.Type == 6)
            {
                _talk.ActItem = ev.Item;
                _talk.ActButton = ev.Choice;
            }
            RunEvent(ev);
            _gm.Events.RemoveAt(0);
        }
        if (_gm.Waits.Count == 0)
        {
            return;
        }
        var wait = _gm.Waits[0];
        _talk.Member = wait.Member;
        if (wait.Kind == 0 && frameMs < wait.MsLeft)
        {
            wait.MsLeft -= frameMs;
            return;
        }
        if (wait.Kind is 0 or 1)
        {
            Cursor.Pc = wait.Resume;
            _gm.Waits.RemoveAt(0);
            Run();
        }
    }

    // orig: GMCodeLoop_ (guild.c); one event by its type: 0 a member leaves, 3 a reply, 4 talk, 5 a resume, 6 a button, others their handler
    // C: the reply's other writes (_PCReply, the dialogue's timers) and talk's test of _PCReply belong to the seams EchoReply and Talk
    private void RunEvent(GuildEvent ev)
    {
        switch (ev.Type)
        {
            case 3:
                _seams.EchoReply(ev.Member, ev.Choice + ev.Item);
                Cursor.Pc = ev.Resume;
                _talk.Reply = ev.Choice;
                Run();
                return;
            case 4:
                _seams.Talk(0);
                return;
            case 5:
                Cursor.Pc = ev.Resume;
                Run();
                return;
            case 0:
                _seams.PurgeWaits(_gm.Id, _talk.Member);
                break;
        }
        // C: types 1, 2, 6 and above 6 run their handler (a type above 7 reads past the handlers: a fault here)
        var handler = ev.Type < GuildmasterRecord.HandlerCount ? _gm.Handlers[ev.Type] : throw new ScriptFault($"event type {ev.Type} past the handlers");
        if (handler != -1)
        {
            Cursor.Pc = handler;
            Run();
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
    // orig: GMExecuteCode_ (guild.c)
    // the operand every value-taking handler reads inline (e.g. L_0054CB7A); D6Debug_ "DATATYPE INVALID" for another kind
    private int Value()
    {
        var kind = Cursor.Byte();
        return kind switch
        {
            0 => Cursor.Word(),
            1 => _expressions.Evaluate(Cursor.Byte()),
            _ => 0,
        };
    }

    // a member by "who": -1 the member talked to
    private PartyMember Who(int who) => _talk.Record(who == -1 ? _talk.Member : who);

    // orig: GMExecuteCode_ (guild.c); L_0054EAB7: opcodes 00, 02, 05, 06, 1F and above 0x35, "COMMAND ERROR" (D6Err_)
    private void Bad() => throw new ScriptFault($"COMMAND ERROR: ({_opcode})");

    // orig: GMExecuteCode_ (guild.c); L_0054C873 END: yields
    private void End() => _yield = true;

    // orig: GMExecuteCode_ (guild.c); L_0054C883 IF / IFNOT: an expression, a test byte, a value; when it holds the next 3 bytes (a JUMP) are skipped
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

    // orig: GMExecuteCode_ (guild.c); L_0054C991 JUMP addr
    private void Jump() => Cursor.Pc = Cursor.Word();

    // orig: GMExecuteCode_ (guild.c); L_0054C9A4 SAY str: GMResponseMsg_ with no answers; yields
    private void Say()
    {
        int text = Cursor.Word();
        _yield = true;
        _seams.Say(text, Cursor.Pc, 0, 0);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054C9E6 REPLY n, str, n answer strings: GMResponseMsg_ with the first answer, resuming after the list; yields
    // C: the first answer's word is read even when n is 0
    private void Reply()
    {
        var count = Cursor.Byte();
        _talk.ReplyCount = count;
        Check(count > 16, "MAX_REPLY Exceeded");
        int text = Cursor.Word();
        int first = (short)(Cursor.Code[Cursor.Pc] | (Cursor.Code[Cursor.Pc + 1] << 8));
        Cursor.Pc += 2 * count;
        _seams.Say(text, Cursor.Pc, count, first);
        _yield = true;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CA8F ONREPLY n, n addresses: the chosen reply's address (D6Err_ with no reply, a reply past n, n above 32)
    private void OnReply()
    {
        Check(_talk.Reply == -1, "ONREPLY Not Set");
        var count = Cursor.Byte();
        Check(count <= _talk.Reply, "Reply Exceeds Branches");
        Check(count > DialogueTalk.Branches, "Max. Branches Exceeded");
        for (var i = 0; i < count; i++)
        {
            _talk.Branch[i] = Cursor.Word();
        }
        Cursor.Pc = _talk.Branch[_talk.Reply];
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CB43 SETFLAG f, value (D6Err_ at 32 or more; a negative flag writes before the flags)
    private void SetFlag()
    {
        var flag = FlagIndex();
        _gm.Flags[flag] = (short)Value();
    }

    private int FlagIndex()
    {
        int flag = Cursor.Word();
        Check(flag >= GuildmasterRecord.FlagCount, $"GMFLAG# {flag}");
        Check(flag < 0, $"GMFLAG# {flag} before the flags");
        return flag;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CC09 GIVEITEM item: GiveItemToPC_
    private void GiveItem() => _seams.GiveItem(Talked, Cursor.Word());

    // orig: GMExecuteCode_ (guild.c); L_0054CC5C TAKEITEM item: TakeItemFromPC_
    private void TakeItem() => _seams.TakeItem(Talked, Cursor.Word());

    // orig: GMExecuteCode_ (guild.c); L_0054CC9B GIVEGOLD n: GivePCGold_
    private void GiveGold() => _seams.GiveGold(Talked, Cursor.Word());

    // orig: GMExecuteCode_ (guild.c); L_0054CCDA TAKEGOLD n: no more than the member carries (pc +0x108), TakePCGold_
    private void TakeGold()
    {
        int gold = Cursor.Word();
        var m = Talked;
        _seams.TakeGold(m, gold > m.Gold ? m.Gold : gold);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CD4A: two words skipped
    private void Skip4() => Cursor.Pc += 4;

    // orig: GMExecuteCode_ (guild.c); L_0054CE52: one word skipped
    private void Skip2() => Cursor.Pc += 2;

    // orig: GMExecuteCode_ (guild.c); L_0054CD67 ONACT slot, addr (D6Err_ for a slot above 7)
    private void OnAct()
    {
        var slot = Cursor.Byte();
        Check(slot > 7, $"ONACT ACTION Out of Range ({slot})");
        _gm.Handlers[slot] = Cursor.Word();
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CDDB: an NPC number (D6Err_ outside 0..159), a flag (D6Err_ at 32 or more) and a word skipped; no effect
    private void NpcCheck()
    {
        int npc = Cursor.Word();
        Check(npc is < 0 or >= PartyMember.NpcCount, $"NPC# {npc} Out Of Bounds");
        int flag = Cursor.Word();
        Check(flag >= GuildmasterRecord.FlagCount, $"flag {flag}");
        Cursor.Pc += 2;
    }

    // orig: GMExecuteCode_ (guild.c); the register, bit and constant of SETNPCREG and kin (D6Err_ outside 0..191, for a bit of 32 or more)
    private (int Register, int Bit, short On) RegisterOperands()
    {
        int reg = Cursor.Word();
        Check(reg is < 0 or >= PartyMember.NpcRegisterCount, $"NPCREG# {reg}");
        int bit = Cursor.Word();
        Check(bit >= 32, $"NPCREG bit {bit}");
        return (reg, bit, Cursor.Word());
    }

    private static void SetBit(PartyMember m, (int Register, int Bit, short On) r)
    {
        var mask = 1u << (r.Bit & 31);
        m.NpcRegisters[r.Register] = r.On != 0 ? m.NpcRegisters[r.Register] | mask : m.NpcRegisters[r.Register] & ~mask;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054CE5E SETNPCREG reg, bit, on: pc +0x1EA8 of the member talked to
    private void SetRegister() => SetBit(Talked, RegisterOperands());

    // orig: GMExecuteCode_ (guild.c); L_0054CF33 SETNPCREGOF who, reg, bit, on
    private void SetRegisterOf()
    {
        int who = Cursor.Word();
        var r = RegisterOperands();
        SetBit(Who(who), r);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D7F6 SETLOCALREG reg, bit, on: for every local member
    private void SetLocalRegister()
    {
        var r = RegisterOperands();
        foreach (var slot in _talk.Local)
        {
            SetBit(_talk.Record(slot), r);
        }
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D020 SETWSTATE spoke, n, v (D6Err_ for a spoke of 16 or more, n of 256 or more)
    private void SetWorldState()
    {
        int spoke = Cursor.Word();
        Check(spoke >= 0x10, $"Spoke# {spoke}");
        int n = Cursor.Word();
        Check(n >= 0x100, $"WState# {n}");
        _talk.States.All[(spoke << 8) + n] = (byte)Cursor.Word();
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D0C6 MODPC who, kind, value: the sub-table (kinds 1 to 10; 10 does nothing)
    private void ModifyMember()
    {
        int who = Cursor.Word();
        int kind = Cursor.Word();
        var v = Value();
        if ((uint)(kind - 1) > 9)
        {
            return;
        }
        var m = Who(who);
        switch (kind)
        {
            case 1: Heal(m, v); break;
            case 2: RaiseMaxHitPoints(m, v); break;
            case 3:
                if (m.Abilities[v] < 0x18)
                {
                    m.Abilities[v]++;
                }
                break;
            case 4:
                if (m.Abilities[v] > 1)
                {
                    m.Abilities[v]--;
                }
                break;
            case 5:
                if (!_seams.HasTrait(m, v))
                {
                    _seams.GiveTrait(m, v);
                }
                break;
            case 6:
                if (_seams.HasTrait(m, v))
                {
                    _seams.TakeTrait(m, v);
                }
                break;
            case 7:
                if (!_seams.HasSpell(m, v))
                {
                    _seams.LearnSpell(m, v);
                }
                break;
            case 8:
                if (_seams.HasSpell(m, v))
                {
                    _seams.ForgetSpell(m, v);
                }
                break;
            case 9:
                if (_seams.SkillLevel(m, v) < 12)
                {
                    m.SkillPoints[v] += 10;
                }
                break;
        }
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D198 MODPC kind 1: a living member's hit points change (at 0 or less it dies: state 3, 0 points);
    // a dead one's are only cut to its most
    private void Heal(PartyMember m, int v)
    {
        if (m.Petrified < 3)
        {
            m.HitPoints = (short)(m.HitPoints + v);
            if (m.HitPoints <= 0)
            {
                m.Petrified = 3;
                m.HitPoints = 0;
            }
        }
        else if (m.MaxHitPoints < m.HitPoints)
        {
            m.HitPoints = m.MaxHitPoints;
        }
        _talk.SheetsChanged = true;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D201 MODPC kind 2: the most hit points change, at least 1; the hit points are cut to them
    private void RaiseMaxHitPoints(PartyMember m, int v)
    {
        m.MaxHitPoints = (short)(m.MaxHitPoints + v);
        if (m.MaxHitPoints < 1)
        {
            m.MaxHitPoints = 1;
        }
        if (m.HitPoints > m.MaxHitPoints)
        {
            m.HitPoints = m.MaxHitPoints;
        }
        _talk.SheetsChanged = true;
    }

    // orig: GMExecuteCode_ (guild.c)
    // L_0054D3C9 ADDATTITUDE npc, value: pc +0x1DE6 of the member talked to, kept within -100..100 (D6Err_ outside 0..159)
    private void AddAttitude()
    {
        int npc = Cursor.Word();
        Check(npc is < 0 or >= PartyMember.NpcCount, $"NPC# {npc}");
        AddAttitude(Talked, npc, Value());
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D4E4 ADDATTITUDEOF who, npc, value
    private void AddAttitudeOf()
    {
        int who = Cursor.Word();
        int npc = Cursor.Word();
        Check(npc is < 0 or >= PartyMember.NpcCount, $"NPC# {npc}");
        AddAttitude(Who(who), npc, Value());
    }

    private static void AddAttitude(PartyMember m, int npc, int v)
    {
        var a = m.Attitudes[npc] + v;
        m.Attitudes[npc] = (sbyte)(a > 100 ? 100 : a < -100 ? -100 : a);
    }

    // orig: GMExecuteCode_ (guild.c)
    // L_0054D612 IFKEY str: the typed talk as the original behaves (then answered): the next 3 bytes are skipped (dead in the shipped game)
    private void IfKey()
    {
        if (_seams.KeyMatches(Cursor.Word()))
        {
            Cursor.Pc += 3;
        }
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D72B WAIT ms: a waiting run resumes after the operand; it yields unless the queue reached 16, when the
    // entry is taken back (and the next WAIT overwrites it)
    private void Wait()
    {
        int ms = Cursor.Word();
        var index = _gm.Waits.Count;
        var entry = new ScriptWait { Member = (short)_talk.Member, Kind = 0, Resume = (short)Cursor.Pc, MsLeft = ms };
        if (index < GuildmasterRecord.QueueSize)
        {
            _gm.Waits.Add(entry);
        }
        if (_gm.Waits.Count < GuildmasterRecord.QueueSize)
        {
            _yield = true;
            return;
        }
        _gm.Waits.RemoveAt(_gm.Waits.Count - 1);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D8EB CLEARWAITS: the journal off, every waiting run dropped
    private void ClearWaits()
    {
        _talk.JournalAll = 0;
        _talk.Journal = false;
        _gm.Waits.Clear();
    }

    // orig: GMExecuteCode_ (guild.c)
    // L_0054D909 ONEXPR n, expression, JUMP default, n addresses: in range the address taken, else the JUMP runs (D6Err_ for n above 32)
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
            _talk.Branch[i] = Cursor.Word();
        }
        Cursor.Pc = _talk.Branch[v];
    }

    // orig: GMExecuteCode_ (guild.c); L_0054D9BC ADDFLAG (0x20) / SUBFLAG (0x21) f, value
    private void AddFlag()
    {
        var flag = FlagIndex();
        var v = Value();
        _gm.Flags[flag] = (short)(_opcode == 0x20 ? _gm.Flags[flag] + v : _gm.Flags[flag] - v);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054DAB6 PURGEMSGQ: the journal off, GMPurgeMsgQueue_
    private void PurgeMessages()
    {
        _talk.Journal = false;
        _talk.JournalAll = 0;
        _seams.PurgeMessages();
    }

    // orig: GMExecuteCode_ (guild.c); L_0054DACE SETQFLAG, L_0054DC06 ADDQFLAG / SUBQFLAG who, q, value: pc +0x1CE6; who -2 every local member,
    // 6 or more nobody (D6Err_ for q of 256 or more)
    // BUG: who below -2 (or a negative q) writes outside the records: a fault here
    private void QuestFlag()
    {
        int who = Cursor.Word();
        int q = Cursor.Word();
        Check(q >= 0x100, $"QFlag# {q}");
        var v = (byte)Value();
        who = who == -1 ? _talk.Member : who;
        if (who == -2)
        {
            foreach (var slot in _talk.Local)
            {
                SetQuestFlag(_talk.Record(slot), q, v);
            }
            return;
        }
        if (who < 6)
        {
            SetQuestFlag(_talk.Record(who), q, v);
        }
    }

    private void SetQuestFlag(PartyMember m, int q, byte v) =>
        m.QuestFlags[q] = _opcode switch
        {
            0x23 => v,
            0x24 => (byte)(m.QuestFlags[q] + v),
            _ => (byte)(m.QuestFlags[q] - v),
        };

    // orig: GMExecuteCode_ (guild.c); L_0054DD85 EXIT: _gGameState = 2, the script runs on
    private void Exit() => _seams.LeaveBuilding();

    // orig: GMExecuteCode_ (guild.c); L_0054DD94 SETGUILDRANK guild, value: pc +0x2794 (D6Err_ for a guild of 8 or more)
    private void SetGuildRank()
    {
        int guild = Cursor.Word();
        Check(guild >= 8, $"Guild# {guild}");
        var v = (byte)Value();
        GuildExpressions.CheckRank(guild);
        Talked.GuildRanks[guild] = v;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054DE64 SETROLEINIT role, value: pc +0x27AB (D6Err_ for a role of 15 or more)
    private void SetRoleMark()
    {
        int role = Cursor.Word();
        Check(role >= PartyMember.RoleCount, $"RoleInit# {role}");
        var v = (sbyte)Value();
        Talked.RoleMarks[role] = v;
    }

    // orig: GMExecuteCode_ (guild.c); SETROLE's starter spells by role, each with the school whose most mana (pc +0x1E4 + 2s) is raised to 20
    private static (int Spell, int School)[] StarterSpells(int role) => role switch
    {
        4 => [(0x35, 3)],
        5 => [(0x26, 2), (0x5B, 5)],
        6 => [(0x14, 1)],
        7 or 9 => [(2, 0)],
        10 => [(0x27, 2)],
        11 => [(0x26, 2), (0x59, 5)],
        12 => [(0x27, 2), (0x59, 5)],
        13 => [(2, 0), (0x15, 1), (0x27, 2), (0x49, 4), (0x36, 3), (0x5B, 5)],
        14 => [(2, 0), (0x48, 4)],
        _ => [],
    };

    private const short StarterMana = 0x14;

    // orig: GMExecuteCode_ (guild.c); L_0054DF2C SETROLE value: the old role keeps the level (pc +0x279C), the new role (pc +0x1C), its trait, its
    // starter spells; experience 0, level 1, the level worked out again, the forbidden items dropped (D6Err_ for a role of 15 or more)
    private void SetRole()
    {
        var role = Value();
        Check(role >= PartyMember.RoleCount, $"New Role {role} OutOfRange");
        Check(role < 0, $"New Role {role}: no starter table");
        var m = Talked;
        m.RoleLevels[m.ClassCode] = (byte)m.Level;
        m.ClassCode = (short)role;
        var trait = _seams.RoleTrait(m);
        if (trait != -1)
        {
            _seams.GiveTrait(m, trait);
        }
        foreach (var (spell, school) in StarterSpells(role))
        {
            _seams.LearnSpell(m, spell);
            if (m.MaxMana[school] < StarterMana)
            {
                m.MaxMana[school] = StarterMana;
            }
        }
        m.Experience = 0;
        m.Level = 1;
        _seams.Relevel(m);
        _seams.DropRestricted(m, _talk.Member);
        _talk.SheetsChanged = true;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E4AF JOURNAL str: the journal on, PCJournalEntry_ under the key 160 + the guildmaster
    private void Journal()
    {
        int text = Cursor.Word();
        _talk.Journal = true;
        _seams.Journal(_talk.Member, _gm.Id + 0xA0, text);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E503 CLRJOURNALFLAGS
    private void JournalOff()
    {
        _talk.Journal = false;
        _talk.JournalAll = 0;
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E516 TIMER0 on: flag 1 of pc +0x27C4, the timer pc +0x27E8 cleared
    private void Timer0()
    {
        var m = Talked;
        if (Cursor.Word() != 0)
        {
            m.CountFlags |= 1;
            m.BareCounter = 0;
            return;
        }
        m.CountFlags &= unchecked((byte)~1);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E568 TIMER1 on: flag 2 of pc +0x27C4, the count pc +0x27EC cleared
    private void Timer1()
    {
        var m = Talked;
        if (Cursor.Word() != 0)
        {
            m.CountFlags |= 2;
            m.Kills = 0;
            return;
        }
        m.CountFlags &= unchecked((byte)~2);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E5C2 TAKEQTY item, n: TakeQTYFromPC_
    private void TakeQuantity()
    {
        int item = Cursor.Word();
        int n = Cursor.Word();
        _seams.TakeQuantity(Talked, item, n);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E612 JOURNALALL on
    private void JournalAll() => _talk.JournalAll = Cursor.Word();

    // orig: GMExecuteCode_ (guild.c); L_0054E636 TAKELOCALITEM item, once: once above 0 takes one item from the first local member who has it,
    // else every copy from every local member
    // C: after the one item is taken its member is asked once more (PCHaveItem_) before the search stops
    private void TakeLocalItem()
    {
        int item = Cursor.Word();
        int once = Cursor.Word();
        var searching = true;
        for (var i = 0; i < _talk.Local.Count && searching; i++)
        {
            var m = _talk.Record(_talk.Local[i]);
            while (_seams.ItemSlot(m, item) >= 0 && searching)
            {
                _seams.TakeItem(m, item);
                if (once > 0)
                {
                    searching = false;
                }
            }
        }
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E715 TAKELOCALQTY item, n: n units over the local members, as many from each as it has
    // C: each member asked is taken from, also of 0 units
    private void TakeLocalQuantity()
    {
        int item = Cursor.Word();
        int n = Cursor.Word();
        for (var i = 0; i < _talk.Local.Count && n > 0; i++)
        {
            var m = _talk.Record(_talk.Local[i]);
            var has = _seams.Quantity(m, item);
            var take = has > n ? n : has;
            n -= take;
            _seams.TakeQuantity(m, item, take);
        }
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E7DF ADDSHOPITEM shop, item: the town's shop table (a seam)
    private void AddShopItem()
    {
        int shop = Cursor.Word();
        int item = Cursor.Word();
        _seams.AddShopItem(shop, item);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E86A GIVEEXP who, value: who below 0 the member talked to, else every local member: pc +0x110, and a line
    private void GiveExperience()
    {
        int who = Cursor.Word();
        var v = Value();
        if (who < 0)
        {
            Gain(_talk.Member, v);
            return;
        }
        foreach (var slot in _talk.Local)
        {
            Gain(slot, v);
        }
    }

    private void Gain(int slot, int v)
    {
        _talk.Record(slot).Experience += v;
        _seams.ExperienceLine(slot, v);
    }

    // orig: GMExecuteCode_ (guild.c); L_0054E9C5: who and a value read, nothing done
    private void Nothing34()
    {
        Cursor.Pc += 2;
        Value();
    }

    // orig: GMExecuteCode_ (guild.c); L_0054EA54 SETUBIT bit, on: _gGMUniqueBits, bits 0 to 31 only
    private void SetUniqueBit()
    {
        int bit = Cursor.Word();
        int on = Cursor.Word();
        if (bit is < 0 or > 31)
        {
            return;
        }
        _talk.UniqueBits = on != 0 ? _talk.UniqueBits | (1u << bit) : _talk.UniqueBits & ~(1u << bit);
    }
}

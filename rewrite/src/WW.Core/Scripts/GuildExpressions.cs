using WW.Core.Characters;

namespace WW.Core.Scripts;

/// <summary>
/// The guildmasters' expressions: one kind byte (read by the caller), then the kind's own operands. Each kind is a small handler that reads its operands from
/// the cursor and answers a value: a script flag, a random number, a member's facts, registers, quest flags, ranks and timers, the world states, items.
/// </summary>
// orig: GMEvalExpr_ (guild.c); as the original behaves, its jump table (31 kinds); tests: WW.FunctionTests VmAdaptersG
// C: "who" -1 means the member talked to; most kinds answer 0 for a member of 6 or more. Range errors are D6Err_ (fatal): a ScriptFault here
public sealed class GuildExpressions
{
    private readonly DialogueTalk _talk;
    private readonly GuildmasterRecord _gm;
    private readonly GameRandom _random;
    private readonly IGuildScriptSeams _seams;
    private readonly Func<int>[] _kinds;

    /// <summary>The expressions over a guildmaster's record and the machine's state.</summary>
    public GuildExpressions(DialogueTalk talk, GuildmasterRecord gm, GameRandom random, IGuildScriptSeams seams)
    {
        _talk = talk;
        _gm = gm;
        _random = random;
        _seams = seams;
        _kinds =
        [
            Flag, Random, Gender, Clan, Role, Alignment, Life, NpcState, Zero4, Register, WorldState, HasItem, NoItem, Gold, ActItem, ActGold, RegisterOf,
            Attitude, AttitudeOf, Zero, Zero, LocalHasItem, ActButton, QuestFlag, GuildRank, RoleMark, Timer, Quantity, LocalQuestFlag, LocalQuantity, UniqueBit,
        ];
    }

    /// <summary>The value of an expression of kind <paramref name="kind"/>, its operands read from the cursor.</summary>
    // orig: GMEvalExpr_ (guild.c); its dispatch (cmp eax, 0x1E; ja)
    // C: a kind beyond the table answers the caller's ecx: never in the shipped scripts; here a fault
    public int Evaluate(int kind) => kind is >= 0 and <= 0x1E ? _kinds[kind]() : throw new ScriptFault($"GMEvalExpr_ kind {kind} beyond the table");

    private ScriptCursor Cursor => _talk.Cursor;

    private PartyMember Talked => _talk.Record(_talk.Member);

    // orig: GMEvalExpr_ (guild.c); the pattern of kinds 2, 3, 5, 6 and 0x0D: who -1 the member talked to, 6 or more the kind's default, no lower bound
    private int MemberField(Func<PartyMember, int> field, int beyond)
    {
        int who = Cursor.Word();
        if (who == -1)
        {
            return field(Talked);
        }
        return who >= 6 ? beyond : field(_talk.Record(who));
    }

    // orig: GMEvalExpr_ (guild.c); the pattern of kinds 0x10, 0x12 and 0x17: who -1 is the member talked to, and outside 0..5 the answer is 0
    private PartyMember? Who(int who)
    {
        who = who == -1 ? _talk.Member : who;
        return who is < 0 or >= 6 ? null : _talk.Record(who);
    }

    private static void Check(bool bad, string what)
    {
        if (bad)
        {
            throw new ScriptFault(what);
        }
    }

    // orig: GMEvalExpr_ (guild.c); L_0054BC33 GMFLAG(f): a script flag (D6Err_ at 32 or more)
    private int Flag()
    {
        int f = Cursor.Word();
        Check(f >= GuildmasterRecord.FlagCount, $"GMFLAG {f}");
        return f < 0 ? throw new ScriptFault($"GMFLAG {f} before the flags") : _gm.Flags[f];
    }

    // orig: GMEvalExpr_ (guild.c); L_0054BC85 RANDOM(n): Random_
    private int Random() => _random.Next(Cursor.Word());

    // orig: GMEvalExpr_ (guild.c); L_0054BCB0 GENDER(who): pc +0x18
    private int Gender() => MemberField(m => m.Sex, 0);

    // orig: GMEvalExpr_ (guild.c); L_0054BD25 CLAN(who): pc +0x1A
    private int Clan() => MemberField(m => m.Race, 0);

    // orig: GMEvalExpr_ (guild.c); L_0054BD94 ROLE(who): pc +0x1C
    // BUG: who -1 reads the record before the town party's first (index -1), not the member talked to; not modelled: a fault
    private int Role()
    {
        int who = Cursor.Word();
        if (who == -1)
        {
            throw new ScriptFault("ROLE(-1) reads the record before the party");
        }
        return who >= 6 ? 0 : _talk.Record(who).ClassCode;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054BDFC ALIGNMENT(who): pc +0xF2, 50 for a member of 6 or more
    private int Alignment() => MemberField(m => m.Alignment, 50);

    // orig: GMEvalExpr_ (guild.c); L_0054BE76 STATE(who): pc +0x19C, 3 dead
    private int Life() => MemberField(m => m.Petrified, 0);

    // orig: GMEvalExpr_ (guild.c); L_0054BEE5 NPCSTATE(npc): _gNpcStatus, no range test
    private int NpcState() => _talk.NpcStatus[Cursor.Word()];

    // orig: GMEvalExpr_ (guild.c); L_0054BF10: two words skipped, 0
    private int Zero4()
    {
        Cursor.Pc += 4;
        return 0;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C0D4: kinds 0x13, 0x14, no operands, 0
    private static int Zero() => 0;

    // orig: GMEvalExpr_ (guild.c); L_0054BF33 NPCREG(reg, bit): pc +0x1EA8 of the member talked to (D6Err_ for reg 192 or more, bit 32 or more)
    private int Register()
    {
        int reg = Cursor.Word();
        Check(reg >= PartyMember.NpcRegisterCount, $"NPCREG {reg}");
        int bit = Cursor.Word();
        Check(bit >= 32, $"NPCREG bit {bit}");
        return TestBit(Talked.NpcRegisters[reg], bit);
    }

    // orig: GMEvalExpr_ (guild.c); the bit test (1 shl cl: the count is taken modulo 32)
    private static int TestBit(uint word, int bit) => (word & (1u << (bit & 31))) != 0 ? 1 : 0;

    // orig: GMEvalExpr_ (guild.c); L_0054BFEF WSTATE(spoke, n): _WState[spoke * 256 + n], no range test
    private int WorldState()
    {
        int spoke = Cursor.Word();
        int n = Cursor.Word();
        var index = (spoke << 8) + n;
        return KillQuests.StateRead(index, _talk.States.All[index], Talked.QuestFlags, _talk.GameRules);
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C035 HASITEM(item): PCHaveItem_ of the member talked to
    private int HasItem() => _seams.ItemSlot(Talked, Cursor.Word()) >= 0 ? 1 : 0;

    // orig: GMEvalExpr_ (guild.c); L_0054C08A NOITEM(item)
    private int NoItem() => _seams.ItemSlot(Talked, Cursor.Word()) < 0 ? 1 : 0;

    // orig: GMEvalExpr_ (guild.c); L_0054C0DF GOLD(who): pc +0x108
    private int Gold() => MemberField(m => m.Gold, 0);

    // orig: GMEvalExpr_ (guild.c); L_0054C143 ACTITEM
    private int ActItem() => _talk.ActItem;

    // orig: GMEvalExpr_ (guild.c); L_0054C152 ACTGOLD
    private int ActGold() => _talk.ActGold;

    // orig: GMEvalExpr_ (guild.c); L_0054C236 NPCREGOF(who, reg, bit)
    private int RegisterOf()
    {
        int who = Cursor.Word();
        int reg = Cursor.Word();
        Check(reg >= PartyMember.NpcRegisterCount, $"NPCREGOF {reg}");
        int bit = Cursor.Word();
        Check(bit >= 32, $"NPCREGOF bit {bit}");
        return Who(who) is { } m ? TestBit(m.NpcRegisters[reg], bit) : 0;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C161 ATTITUDE(npc): pc +0x1DE6 of the member talked to, a signed byte, no range test
    private int Attitude() => Talked.Attitudes[Cursor.Word()];

    // orig: GMEvalExpr_ (guild.c); L_0054C1A1 ATTITUDEOF(who, npc) (D6Err_ for npc 160 or more)
    private int AttitudeOf()
    {
        int who = Cursor.Word();
        int npc = Cursor.Word();
        Check(npc >= PartyMember.NpcCount, $"ATTITUDEOF npc {npc}");
        return Who(who) is { } m ? m.Attitudes[npc] : 0;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C321 LOCALHASITEM(item): 1 when a local member carries it (the search stops at the first)
    private int LocalHasItem()
    {
        int item = Cursor.Word();
        return _talk.Local.Any(slot => _seams.ItemSlot(_talk.Record(slot), item) >= 0) ? 1 : 0;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C395 ACTBUTTON
    private int ActButton() => _talk.ActButton;

    // orig: GMEvalExpr_ (guild.c); L_0054C3A4 QFLAG(who, q): pc +0x1CE6, unsigned (D6Err_ for q 256 or more)
    private int QuestFlag()
    {
        int who = Cursor.Word();
        int q = Cursor.Word();
        Check(q >= 0x100, $"QFLAG {q}");
        return Who(who) is { } m ? m.QuestFlags[q] : 0;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C43D GUILDRANK(guild): pc +0x2794 of the member talked to (D6Err_ outside 0..7)
    private int GuildRank()
    {
        int guild = Cursor.Word();
        Check(guild is < 0 or >= 8, $"GUILDRANK {guild}");
        return Rank(Talked, guild);
    }

    // C: guilds 0 to 7 are the record's eight rank bytes (pc +0x2794 to +0x279B); GUILDRANK has stopped on any other. SETGUILDRANK tests only 8 or more
    // (a signed compare): a guild below 0 would write the record's bytes before the ranks, which no script does
    internal static void CheckRank(int guild)
    {
        if (guild < 0)
        {
            throw new ScriptFault($"guild rank {guild}: before the ranks");
        }
    }

    private static byte Rank(PartyMember m, int guild) => m.GuildRanks[guild];

    // orig: GMEvalExpr_ (guild.c); L_0054C4A6 ROLEINIT(role): pc +0x27AB, a signed byte (D6Err_ outside 0..14)
    private int RoleMark()
    {
        int role = Cursor.Word();
        Check(role is < 0 or >= PartyMember.RoleCount, $"ROLEINIT {role}");
        return Talked.RoleMarks[role];
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C50C GTIMER(which): pc +0x27E8 in hours (divided by 60 twice), +0x27EC raw
    // C: any other kind answers 0
    private int Timer()
    {
        int which = Cursor.Word();
        return which switch
        {
            0 => Talked.BareCounter / 60 / 60,
            1 => Talked.Kills,
            _ => 0,
        };
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C599 QTY(item): PCHaveQTY_ of the member talked to
    private int Quantity() => _seams.Quantity(Talked, Cursor.Word());

    // orig: GMEvalExpr_ (guild.c)
    // L_0054C5E0 LOCALQFLAG(q, v): v not 0: whether a local member's flag is v; v 0: whether none is set (D6Err_ for q 256 or more)
    private int LocalQuestFlag()
    {
        int q = Cursor.Word();
        int v = Cursor.Word();
        Check(q >= 0x100, $"LOCALQFLAG {q}");
        var answer = v == 0 ? 1 : 0;
        foreach (var slot in _talk.Local)
        {
            var flag = _talk.Record(slot).QuestFlags[q];
            if (v != 0 && flag == v)
            {
                answer = 1;
            }
            else if (v == 0 && flag != v)
            {
                answer = 0;
            }
        }
        return answer;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C695 LOCALQTY(item): the local members' units summed
    private int LocalQuantity()
    {
        int item = Cursor.Word();
        var sum = 0;
        foreach (var slot in _talk.Local)
        {
            sum = unchecked(sum + _seams.Quantity(_talk.Record(slot), item));
        }
        return sum;
    }

    // orig: GMEvalExpr_ (guild.c); L_0054C6EA UBIT(bit): _gGMUniqueBits
    private int UniqueBit() => TestBit(_talk.UniqueBits, Cursor.Word());
}

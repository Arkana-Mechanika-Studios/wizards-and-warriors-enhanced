namespace WW.Core.Scripts;

/// <summary>
/// The quest items: the kinds the original marks as such (flag bit 0 of the kind, +0x98, which Reset Adventures takes from the members) and the kinds an NPC's
/// or a guildmaster's script takes from the party (TAKEITEM, TAKEPARTYITEM, TAKEQTY, TAKELOCALITEM, TAKELOCALQTY) or waits for as a hand-in (an IF on
/// ACTITEM, the item given). Read once from the scripts' byte code, instruction by instruction, as the two machines read it.
/// </summary>
// new: not in the original; for G27 (a thief never takes a quest item, fixed in both modes); tests: QuestItemTheftTests. The operands as these read them:
// orig: ExecuteCode_, EvalExpr_ (npc.c)
// orig: GMExecuteCode_, GMEvalExpr_ (guild.c)
public sealed class QuestKinds
{
    // the operands of each opcode: w a word, b a byte, v a value (a byte: 0 a word follows, else an expression), e an expression (a byte kind, its words)
    private static readonly IReadOnlyDictionary<int, string> NpcOperands = Operands(
        "1:,3:ebv,4:ebv,7:w,8:w,11:wv,12:w,13:w,14:w,15:w,16:ww,17:w,19:w,20:,21:,22:,23:w,24:bw,25:www,26:ww,27:www,28:wwv,29:www,30:v,31:wv,32:w,33:w," +
        "34:w,35:ww,36:,37:ww,38:w,39:w,40:w,41:,42:w,43:,44:ww,47:wv,48:wv,49:w,50:w,51:,52:,53:www,54:www,55:wwv,56:wwv,57:wwv,58:w,59:,60:ww,61:w,62:w," +
        "63:,64:ww,65:wwww,66:ww,67:wv,68:wv,69:w,70:w,71:ww");

    private static readonly IReadOnlyDictionary<int, string> GuildOperands = Operands(
        "1:,3:ebv,4:ebv,7:w,8:w,11:wv,12:w,13:w,14:w,15:w,16:ww,17:bw,18:www,19:www,20:www,21:wwv,22:wwww,23:wv,24:wwv,25:w,26:w,27:www,28:,29:w,32:wv," +
        "33:wv,34:,35:wwv,36:wwv,37:wwv,38:,39:wv,40:wv,41:v,42:w,43:,44:w,45:w,46:ww,47:w,48:ww,49:ww,50:ww,51:wv,52:wv,53:ww");

    // the words each expression kind reads (EvalExpr_'s and GMEvalExpr_'s jump tables)
    private static readonly IReadOnlyList<int> NpcExpressionWords = [1, 1, 1, 1, 1, 1, 1, 1, 2, 1, 2, 1, 1, 1, 0, 0, 2, 0, 1, 0, 1, 0, 0, 0, 0, 1, 1, 1, 1, 0, 1, 1, 2, 2, 2, 2, 1];
    private static readonly IReadOnlyList<int> GuildExpressionWords = [1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 1, 1, 1, 0, 0, 3, 1, 2, 0, 0, 1, 0, 2, 1, 1, 1, 1, 2, 1, 1];

    // the opcodes with a list (REPLY, ONREPLY; ONEXPR), the jump test (IF, IFNOT), the takes; the expression kind ACTITEM
    private const int Reply = 9, OnReply = 10, If = 3, IfNot = 4, NpcOnExpression = 45, GuildOnExpression = 30, ActItem = 14;
    private static readonly IReadOnlyList<int> NpcTakes = [13, 66], GuildTakes = [13, 46, 48, 49];

    private const short QuestFlag = 1;

    private readonly HashSet<int> _taken = [];
    private readonly IReadOnlyList<Fight.ItemKind> _kinds;

    /// <summary>The quest kinds of these items and scripts.</summary>
    public QuestKinds(IReadOnlyList<Fight.ItemKind> kinds, IEnumerable<DialogueScript> npcScripts, IEnumerable<DialogueScript> guildScripts)
    {
        _kinds = kinds;
        foreach (var s in npcScripts)
        {
            Scan(s.Code, NpcOperands, NpcExpressionWords, NpcOnExpression, NpcTakes);
        }
        foreach (var s in guildScripts)
        {
            Scan(s.Code, GuildOperands, GuildExpressionWords, GuildOnExpression, GuildTakes);
        }
    }

    /// <summary>None: only the kinds' own flag counts (a test or a function test without scripts).</summary>
    public static QuestKinds FlagOnly(IReadOnlyList<Fight.ItemKind> kinds) => new(kinds, [], []);

    /// <summary>The kinds the scripts take or wait for.</summary>
    public IReadOnlyCollection<int> Taken => _taken;

    /// <summary>Whether kind <paramref name="kind"/> is a quest item.</summary>
    public bool Is(int kind) => kind > 0 && (_taken.Contains(kind) || (kind < _kinds.Count && (_kinds[kind].Flags & QuestFlag) != 0));

    // one script, instruction by instruction to its end; an opcode the machine does not know ends the read (its "COMMAND ERROR")
    private void Scan(byte[] code, IReadOnlyDictionary<int, string> operands, IReadOnlyList<int> expressionWords, int onExpression, IReadOnlyList<int> takes)
    {
        var at = 0;
        int Byte() => at < code.Length ? code[at++] : 0;
        int Word()
        {
            var w = at + 1 < code.Length ? (short)(code[at] | code[at + 1] << 8) : 0;
            at += 2;
            return w;
        }
        int Expression()
        {
            var kind = Byte();
            for (var i = 0; i < (kind < expressionWords.Count ? expressionWords[kind] : 0); i++)
            {
                Word();
            }
            return kind;
        }
        while (at < code.Length)
        {
            var op = Byte();
            if (op is Reply or OnReply)
            {
                var count = Byte();
                for (var i = 0; i < count + (op == Reply ? 1 : 0); i++)
                {
                    Word();
                }
                continue;
            }
            if (op == onExpression)
            {
                var count = Byte();
                Expression();
                Byte();
                Word();
                for (var i = 0; i < count; i++)
                {
                    Word();
                }
                continue;
            }
            if (!operands.TryGetValue(op, out var schema))
            {
                return;
            }
            var first = 0;
            var tested = -1;
            for (var i = 0; i < schema.Length; i++)
            {
                var value = schema[i] switch
                {
                    'w' => Word(),
                    'b' => Byte(),
                    'e' => tested = Expression(),
                    _ => Byte() == 0 ? Word() : -1 - Expression(),
                };
                first = i == 0 ? value : first;
                if (schema[i] == 'v' && op is If or IfNot && tested == ActItem && value > 0)
                {
                    _taken.Add(value);
                }
            }
            if (takes.Contains(op) && first > 0)
            {
                _taken.Add(first);
            }
        }
    }

    // "op:operands,..." to a table
    private static Dictionary<int, string> Operands(string table) =>
        table.Split(',').Select(p => p.Split(':')).ToDictionary(p => int.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), p => p[1]);
}

using WW.Core.Characters;

namespace WW.Core.Scripts;

// the guildmasters' quest flags (SETQFLAG, ADDQFLAG, SUBQFLAG), apart from the machine's other operations
// orig: GMExecuteCode_ (guild.c)
public sealed partial class GuildMachine
{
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

    // a kill quest taken now whose creature is dead counts as killed at once (switch 8.5, KillQuests.CatchUp)
    private void SetQuestFlag(PartyMember m, int q, byte v)
    {
        m.QuestFlags[q] = _opcode switch
        {
            0x23 => v,
            0x24 => (byte)(m.QuestFlags[q] + v),
            _ => (byte)(m.QuestFlags[q] - v),
        };
        KillQuests.CatchUp(m, _talk.States, _talk.GameRules);
    }
}

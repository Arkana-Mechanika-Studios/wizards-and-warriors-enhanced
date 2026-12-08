using WW.Core.Fight;

namespace WW.Core.Tests;

public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay
    {
        private OracleLog? _fightLog, _spellLog, _lineLog;

        // the fight's log: every line is counted, by caller as before (the recording has no record of NetMsg_COMBMSG_)
        ICombatLog IFightWorldSeams.Log => _fightLog ??= new OracleLog(this, "fight: spell report ");
        ICombatLog IFightDeedWorldSeams.Log => _fightLog ??= new OracleLog(this, "fight: spell report ");
        ICombatLog ISpellWorldSeams.Log => _spellLog ??= new OracleLog(this, "fight: spell report ");
        ICombatLog ISpellLineSeams.Log => _lineLog ??= new OracleLog(this, "fight: line report ");

        private sealed class OracleLog(Replay r, string spellLabel) : ICombatLog
        {
            public void Report(in FightReport report) => r.Count("fight: report " + report.Line);
            public void Report(in DeedReport report) => r.Count("fight: deed report " + report.Line);
            public void Report(in SpellReport report) => r.Count(spellLabel + report.Kind);
            public void UseReport(int mon, int item, int slot, UseLine line) => r.Count("fight: use report " + line);
            public void SpecialDeedReport(int mon, int deed, SpecialDeedLine line) => r.Count("fight: special deed report " + line);
            public void SmashReport(int attacker, int slot) => r.Count("fight: smash report");
            public void CastReport(int mon, int target, CastLine line, int spell) => r.Count("fight: cast report " + line);
            public void ShowMessages() => r.Count("fight: spell messages shown");
        }
    }
}

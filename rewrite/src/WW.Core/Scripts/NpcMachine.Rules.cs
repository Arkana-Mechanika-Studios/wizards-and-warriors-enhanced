using WW.Core.Physics;

namespace WW.Core.Scripts;

// The NPC machine under the game's rules: switch R2-encounters
// new: the rules' half of NpcMachine
public sealed partial class NpcMachine
{
    // the hold an act puts on the game (gNpcStopTime): every act holds it a minute, which stops the random encounters' roll (RollForRandomEncounter_ waits
    // while it is not 0). An NPC that has left the party is told it is alone (SetNpcAlone_'s act 11) every half second by NpcUpdate_'s NpcLeaveAll_, so
    // the original rolls no encounter while it stays in the level (Brahmar on level 3). With switch R2-encounters that act holds nothing
    // orig: NPCCodeLoop_ (npc.c); its write of 60,000 before each act's handler
    private int ActHold(NpcAction act, int now) =>
        act.Act == AllGoneAct && Dialogue.GameRules.IsOn(RuleSets.RuleSwitches.AloneNpcHoldsNothing) ? now : ActStopTime;
}

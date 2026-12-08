using WW.Core.Fight;

namespace WW.Core.Tests;

/// <summary>
/// Summoning runs as the C#'s in the recording (the <see cref="Summoning"/>, stream version 19); what it calls and does not own is answered
/// from the original's records of those calls (the level, the world's placement, water, sight, the creature's making, its greeting and hold trigger, the network).
/// </summary>
// new: the recording test's answers for ISummonSeams; replaces nothing in the original
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay : ISummonSeams
    {
        int ISummonSeams.InteriorAt(Vec3 at) => Answer("InBSPArea_", "InteriorAt");

        // the hook answers D6_AdjustBase_ with the height it wrote into the place it was given
        Physics.IGround ISummonSeams.Ground => new GroundAnswers((at, _) => at with { Y = BitConverter.Int32BitsToSingle(Answer("D6_AdjustBase_", "OnGround")) });

        bool ISummonSeams.SpaceFree(Vec3 at, float radius, int interior) => Answer("ObjectSpaceOK_", "SpaceFree") != 0;

        int ISummonSeams.WaterAt(Vec3 at) => Answer("WaterStatus_", "WaterAt");

        // dh_cansee_ answers in al
        bool ISummonSeams.CanSee(int interior, Vec3 from, Vec3 to) => (Answer("dh_cansee_", "CanSee", interior) & 0xFF) != 0;

        int ISummonSeams.CreateCreature(int kind, Vec3 at, Vec3 angles) => Answer("CreateMonsterObject_", "CreateCreature", kind);

        int ISummonSeams.RecreateCreature(int slot, int kind, Vec3 at, Vec3 angles) => Answer("RECreateMonsterObject_", "RecreateCreature", slot, kind);

        void ISummonSeams.Greet(int mon)
        {
            if (ScriptsComposed)
            {
                throw new Mismatch("harness: not composed: Greet (NPCGreet_, the scripts' C#)");     // NPCGreet_ is C# in stream version 20
            }
            Answer("NPCGreet_", "Greet", mon);
        }

        void ISummonSeams.DropHoldTrigger(int mon) => Answer("DelHoldTrigger_", "DropHoldTrigger", mon);

        void ISummonSeams.CreatureTold(int mon, int caster) => Answer("NetMsg_NEWMONS_", "CreatureTold", mon, caster);
    }
}

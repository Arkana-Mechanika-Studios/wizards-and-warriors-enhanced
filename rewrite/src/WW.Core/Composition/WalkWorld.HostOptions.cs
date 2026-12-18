using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

// new: a session's two host options of the game room: the talker
// protected while it talks with an NPC, and the shared time-phase. Neither exists in the original (its network game was real time only and held only the
// random encounters' creatures for a talk); with the room's Original choices nothing here runs, and single play never calls it.
public sealed partial class WalkWorld
{
    private const uint FoughtBit = 0x80000000;

    /// <summary>
    /// Before a session's world step (D17, the room's <c>Protect the talker</c>): the members in an NPC talk are shielded for this step (<see cref="TalkShield"/>),
    /// and a shielded member's queued deed, orders and target are dropped, so it cannot act until the talk ends. <paramref name="on"/> false (the room's
    /// Original) or no session: nobody is shielded. Each step starts afresh, so the shield ends with the talk, or when the member leaves the world, drops or dies.
    /// </summary>
    public void ShieldTalkers(bool on)
    {
        var shield = _targetFacts.Shield = _roster.Shield;     // the creatures' target search reads the table's
        shield.Clear();
        if (!on || !InSession)
        {
            return;
        }
        foreach (var member in World.Party)
        {
            if (InTalk(member))
            {
                shield.Members[member] = true;
                Motion.ClearActions(member, [member], _roster);
            }
        }
    }

    /// <summary>
    /// A member is in an NPC talk (D17's test): alive, in the talk (its talk mode, the original's typed talk request, or an NPC's question waiting for its
    /// answer), and greeted by an NPC still alive that the party has not fought (the NPC talks to nobody or to it).
    /// </summary>
    // the talk mode (ready mode 33) is InputKeyStr_'s, run by Deep6Spoke_; the question's lock is PCReply[m][0]; the NPC's link NpcGreeted (record +0xC4); the
    // party's fight with an NPC its mind bit 31; its partner byte +0x65
    // orig: InputKeyStr_ (d6spoke.c), ProcMsgRLOCK_ (network.c), TargetPointerType_ (d6spoke.c)
    public bool InTalk(int member)
    {
        var c = _roster[member];
        if (c.InUse == 0 || c.DeathState != 0 || c.HitPoints <= 0)
        {
            return false;
        }
        if (Controls.Modes[member] != PartyControls.TalkMode && Npcs.Messages.Replies[member].Waiting == 0)
        {
            return false;
        }
        var bits = Npcs.Npc.MindBits;
        for (var slot = CreatureTable.PartySlots; slot < _roster.Count; slot++)
        {
            var npc = _roster[slot];
            if (npc.InUse != 0 && npc.DeathState == 0 && npc.Mind is not null && npc.NpcGreeted[member] != 0
                && npc.Species > 0 && npc.Species < bits.Length && (bits[npc.Species] & FoughtBit) == 0
                && (npc.Npc?.TalkingTo ?? -1) is var partner && (partner == -1 || partner == member))
            {
                return true;
            }
        }
        return false;
    }

    // a member shielded in its talk takes no step this frame (the original zeroes the step of a waiting or dead member the same way): it cannot move
    // orig: D6ProcessMoveIO_ (d6spoke.c); C# (PartySteering.ProcessMoveInput), its zeroed step
    private SteeringVectors HoldATalker(int member, SteeringVectors vectors)
    {
        if (_roster.Shield.Covers(member))
        {
            vectors.Step = default;
        }
        return vectors;
    }

    /// <summary>
    /// The session's shared time-phase (D18, the room's <c>Shared time-phase</c>): turn-based as single play's time-phase key makes it (the clock at 1,000),
    /// or real time at the session's speed as a session's level starts it (the clock at 100); the running clocks rescaled, the fight's copy of the multiplier
    /// set. Nothing happens when the clock is already so. Returns whether it changed.
    /// </summary>
    // orig: Cmd_TogglePhaseClock_ (cmd.c); C# (GameTime.TogglePhaseClock)
    // orig: InitSpoke_ (d6spoke.c); C# (GameTime.StartMultiPlayer: its multiplayer branch)
    public bool SharePhaseClock(bool turnBased)
    {
        if (Time.TurnBased == turnBased)
        {
            return false;
        }
        if (turnBased)
        {
            Time.TogglePhaseClock();
        }
        else
        {
            Time.StartMultiPlayer();
        }
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
        return true;
    }
}

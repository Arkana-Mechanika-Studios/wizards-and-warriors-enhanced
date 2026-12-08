using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// What a kill or a blow leaves in the books: the quests a creature's death advances for each living member (and the world states it sets), the actions queued
/// on a struck NPC's record, an NPC that dies leaving every member it talked to, and a rider that leaves its mount.
/// </summary>
// orig: QuestKillTest_ (combat.c), SetNPCAct_ (npc.c), NpcLeaveAll_ (npc.c); checked against the original
// orig: DismountRider_ (combat.c); as the original behaves; tests: WW.FunctionTests KillAdapters
public sealed class KillBookkeeping(CreatureTable table, ObjectWorld world, Party party, KillBook book, WorldStates states, IFightDeedSeams seams)
{
    private const int MaxNpcActions = 16;
    private const byte QuestBegun = 1, QuestCreatureKilled = 2;
    private const int NoMount = -1, LandingKind = 0xEE;
    private const float RiderDropShare = 0.5f;
    private const double LandingMargin = 128.0;

    // the two spirits whose death ends a quest at once, with the flag each sets (the quest's state 1, then the final death)
    private const short FirstSpirit = 118, SecondSpirit = 116;
    private const int FirstSpiritFlag = 55, SecondSpiritFlag = 56;

    /// <summary>The quest creatures by kind: the member's quest flag that goes from begun to its creature killed, and the world state set (spoke * 256 + n).</summary>
    // orig: QuestKillTest_ (combat.c); its second switch, in the C's case order
    private static (int Flag, int State)? QuestCreature(short kind) => kind switch
    {
        134 => (35, 3 * 256 + 200), 139 => (43, 11 * 256 + 200), 149 => (40, 3 * 256 + 201), 353 => (60, 0 * 256 + 200), 354 => (61, 0 * 256 + 201),
        355 => (62, 0 * 256 + 202), 356 => (63, 3 * 256 + 202), 357 => (64, 4 * 256 + 200), 23 => (65, 2 * 256 + 200), 358 => (67, 7 * 256 + 200),
        282 => (66, 3 * 256 + 203), 359 => (68, 10 * 256 + 200), 145 => (69, 11 * 256 + 201), 360 => (70, 11 * 256 + 202), 361 => (71, 8 * 256 + 200),
        362 => (72, 11 * 256 + 203),
        _ => null,
    };

    /// <summary>
    /// A creature died: for each living member, a spirit's death sets its quest flag and ends the spirit for good; a quest creature's death moves the member's
    /// flag from begun to killed (and the network is told), and sets the creature's world state.
    /// </summary>
    // orig: QuestKillTest_ (combat.c); checked against the original
    // C: the kind is the word at +0xA; the spirit's final death is called once per living member; the world state is set once per living member, whatever its flag
    public void QuestKill(int victim)
    {
        var kind = table[victim].Kind;
        if (kind == FirstSpirit || kind == SecondSpirit)
        {
            var flag = kind == FirstSpirit ? FirstSpiritFlag : SecondSpiritFlag;
            foreach (var member in world.Party.ToArray())
            {
                if (table[member].InUse != 0)
                {
                    party[member]!.QuestFlags[flag] = QuestBegun;
                    seams.QuestFlagTold(member, flag);
                    seams.SpiritDiesForGood(victim);
                }
            }
            return;
        }
        if (QuestCreature(kind) is not { } quest)
        {
            return;
        }
        foreach (var member in world.Party.ToArray())
        {
            if (table[member].InUse == 0)
            {
                continue;
            }
            var flags = party[member]!.QuestFlags;
            if (flags[quest.Flag] == QuestBegun)
            {
                flags[quest.Flag] = QuestCreatureKilled;
                seams.QuestFlagTold(member, quest.Flag);
            }
            states.All[quest.State] = 1;
        }
    }

    /// <summary>An action is queued on the NPC's record, when fewer than 16 are waiting.</summary>
    // orig: SetNPCAct_ (npc.c); checked against the original; the fight calls it with the struck creature's record
    public void NpcReacts(int npc, int by, int act, int argument)
    {
        var c = table[npc];
        if (c.NpcActionCount < MaxNpcActions)
        {
            c.NpcActions[c.NpcActionCount] = new NpcAction((short)by, (short)act, (short)argument);
            c.NpcActionCount++;
        }
    }

    /// <summary>
    /// A dying NPC leaves everyone: its queued messages are dropped, each member that waited on its reply (the wait cleared) or that it was with is told goodbye,
    /// and it is alone again.
    /// </summary>
    // orig: NpcLeaveAll_ (npc.c); checked against the original
    public void NpcLeavesAll(int npc)
    {
        seams.NpcMessagesDropped(npc);
        var with = table[npc].NpcGreeted;
        for (var i = 0; i < world.Party.Count; i++)
        {
            var member = world.Party[i];
            var waited = false;
            if (book.ReplyOpen[member] != 0 && npc == book.ReplyFrom[member])
            {
                waited = true;
                book.ReplyOpen[member] = 0;
            }
            if (waited || with[member] != 0)
            {
                seams.NpcSaysGoodbye(npc, member);
            }
        }
        seams.NpcAlone(npc);
    }

    /// <summary>
    /// A rider leaves its mount. Unless the mount is held (and the dismount not forced), a living mount without a turning body first looks for a landing beside it
    /// (the rider's height above it, halved for a rider not yet dying, and both models' radii plus 128): a found landing that is not forced only plays its sound.
    /// Otherwise the rider is taken off; a mount left without a rider stands where its body is with its own height, and the rider has its own height again,
    /// may stop walking, and the network is told.
    /// </summary>
    /// <param name="rider">The rider.</param>
    /// <param name="mount">Its mount.</param>
    /// <param name="endWalk">The rider stops walking too.</param>
    /// <param name="forced">The dismount happens even where a landing was found or the mount is held.</param>
    // orig: DismountRider_ (combat.c); as the original behaves
    // C: the rider's rise is y - y stored as a float, then times 0.5f stored; the radii sum with the double 128 is stored as a float pushed to PCSplitLanding_;
    // the mount's index is its word at +0x276 (Creature.Mount; the original reads the dword at +0x274 shifted right 16: found by the function test), passed to NetMsg_DOMOUNT_
    // as it was read at the start (-1 when it had none)
    public void Dismount(int rider, int mount, bool endWalk, bool forced)
    {
        var r = table[rider];
        var m = table[mount];
        var index = (int)m.Mount;
        if (index == NoMount)
        {
            seams.RidingInconsistent(RidingFault.MountHasNoIndex);
        }
        else
        {
            if (book.MountHeld[index] != 0 && !forced)
            {
                return;
            }
            if (m.DeathState != DeathStates.Mount && m.Type is not { HasTurningBody: true })
            {
                var rise = (float)((double)r.Position.Y - m.Position.Y);
                if (r.DeathState < DeathStates.Dead)
                {
                    rise = (float)((double)rise * RiderDropShare);
                }
                var room = (float)((double)world.CreatureObjects[mount].ModelRadius + world.CreatureObjects[rider].ModelRadius + LandingMargin);
                if (seams.SplitLanding(mount, rider, LandingKind, room, rise) && !forced)
                {
                    seams.DismountRefusedSound();
                    return;
                }
            }
            if (r.Riding == mount)
            {
                seams.RemoveFromMount(rider, mount);
            }
            else
            {
                seams.RidingInconsistent(RidingFault.RiderNotOnMount);
            }
        }
        if (m.Mount == NoMount)
        {
            m.Height = seams.ModelHeight(mount);
            m.WalkGoal = world.CreatureObjects[mount].CollisionBase;
            seams.MountStackTold(mount);
        }
        r.Riding = NoMount;
        r.AiFlags &= ~CreatureFlags.Rider;
        r.Height = seams.ModelHeight(rider);
        if (endWalk)
        {
            seams.Animations.EndWalk(rider);
        }
        seams.DismountTold(rider, mount, index);
    }
}

/// <summary>What <see cref="KillBookkeeping.Dismount"/> finds wrong with the riding state: the original writes a debug line.</summary>
// orig: DismountRider_ (combat.c); its two D6Debug_ lines ("Dismount Mount Has no index!", the other)
public enum RidingFault
{
    /// <summary>The mount has no index into the mounts.</summary>
    MountHasNoIndex,
    /// <summary>The rider does not ride this mount.</summary>
    RiderNotOnMount,
}

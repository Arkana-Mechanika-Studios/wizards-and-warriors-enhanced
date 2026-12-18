using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Scripts;

/// <summary>
/// What an NPC does beside its script: its mode (idle, ready, or one of two talking poses) and the animation it plays; being left alone (its talk and waits
/// dropped, its target cleared, an "all gone" act queued); a member's group leaving it; and finding a target (a creature near it, or the member who carries
/// the Mavin's item).
/// </summary>
// orig: SetNPCMode_, GetNPCModeAnim_, SetNpcAlone_, NpcLeaveGroup_ (npc.c)
// as the original behaves; tests: WW.FunctionTests VmAdaptersN
// orig: NPCFindTarget_, NPCFindMavinTarget_ (npc.c); as the original behaves
public sealed class NpcActs(NpcTalk npc, INpcScriptSeams seams)
{
    // orig: SetNPCMode_ (npc.c)
    // the actions that may change mode (0, -1 idle, 1, 8 and 9 the talking poses) and the flag kept for mode -1 (+0x0D bit 0x80)
    private const int ReadyAction = 0xFFFF, TalkPoseA = 8, TalkPoseB = 9;
    private const int NoSet = -1;                                 // an empty place of the animation queue

    /// <summary>
    /// An NPC's mode: -1 idle, 0 ready, 8 and 9 talking poses; only an NPC that is idle, ready or in a pose changes. The animation is the ready set (-1, 0), the
    /// pose's set (8, 9) or, for any other mode, <paramref name="stale"/>: what the caller's register held.
    /// </summary>
    // orig: SetNPCMode_ (npc.c); as the original behaves, its jump table (mode + 1)
    // BUG: modes 1 to 7 and above 9 change no action and store the caller's edi as the animation (here the caller's stand-in, <paramref name="stale"/>)
    public void SetMode(int slot, int mode, int stale)
    {
        var c = npc.Creatures[slot];
        c.AiFlags &= ~CreatureFlags.IdleWhenFreed;
        if (mode == -1)
        {
            c.AiFlags |= CreatureFlags.IdleWhenFreed;
        }
        if (c.Action != 0 && c.Action != ReadyAction && c.Action is not (1 or TalkPoseA or TalkPoseB))
        {
            return;
        }
        int animation;
        switch (mode)
        {
            case -1:
                animation = seams.Animations.ReadyAnimation(slot, 0);
                c.Action = ReadyAction;
                c.ActionArg = -1;
                break;
            case 0:
                animation = seams.Animations.ReadyAnimation(slot, 0);
                c.Action = 0;
                c.ActionArg = 0;
                break;
            case TalkPoseA or TalkPoseB:
                c.Action = (ushort)mode;
                c.ActionArg = (short)mode;
                animation = PoseAnimation(slot);
                break;
            default:
                animation = stale;
                break;
        }
        c.Gait = 0;
        c.ActionAnimation = (short)animation;
        c.PhaseClock = 0;
        seams.Animations.QueueAnimations(slot, (short)animation, seams.Animations.ReadyAnimation(slot, 0), NoSet, NoSet);
    }

    /// <summary>The animation of a talking pose: the template's first set (pose 8) or second (pose 9) if loaded, else the other, else the ready set.</summary>
    // orig: GetNPCModeAnim_ (npc.c); as the original behaves
    // C: the ready set is asked for first, and again when neither set is loaded
    public int PoseAnimation(int slot)
    {
        var ready = seams.Animations.ReadyAnimation(slot, 0);
        var c = npc.Creatures[slot];
        if (c.Action is not (TalkPoseA or TalkPoseB))
        {
            return ready;
        }
        var type = c.Type ?? throw new ScriptFault($"creature {slot} has no template");
        var (first, second) = c.Action == TalkPoseA ? (type.NpcAnimationA, type.NpcAnimationB) : (type.NpcAnimationB, type.NpcAnimationA);
        if (seams.Animations.HasAnimation(slot, first))
        {
            return first;
        }
        if (seams.Animations.HasAnimation(slot, second))
        {
            return second;
        }
        return seams.Animations.ReadyAnimation(slot, 0);
    }

    // orig: SetNpcAlone_ (npc.c); the acts a full queue keeps: a member leaving (1), a reply (8), a resume (10); and the act it queues: all gone (11)
    private const short LeftAct = 1, ReplyAct = 8, ResumeAct = 10;
    internal const short AllGoneAct = 11;

    /// <summary>
    /// The NPC is left alone: it runs normally again, its waits and messages are dropped, it goes ready, it idles for its idle time, it loses its target and its
    /// busy flag; if it lives, an "all gone" act is queued (a full queue first drops its last act that is not a leaving, a reply or a resume).
    /// </summary>
    // orig: SetNpcAlone_ (npc.c); as the original behaves
    // C: when every act of a full queue is a leaving, a reply or a resume, the last one is dropped all the same
    public void Alone(int slot)
    {
        var c = npc.Creatures[slot];
        if (c.Mind is not { } mind)
        {
            return;
        }
        mind.RunState = 0;
        mind.Waits.Clear();
        seams.KillMessages(slot, -1);
        seams.ReleaseMessages(slot);
        SetMode(slot, 0, 0);
        c.Npc = (c.Npc ?? default) with { BusyTime = mind.IdleSeconds * 1000 };
        mind.Present = 0;
        c.Target = -1;
        c.AiFlags &= ~CreatureFlags.NpcBusy;
        c.TargetFlag = 0;
        if (c.DeathState >= 3)
        {
            return;
        }
        if (c.NpcActionCount >= NpcMind.QueueSize)
        {
            c.NpcActionCount = NpcMind.QueueSize - 1;
            DropOneAct(c);
        }
        c.NpcActions[c.NpcActionCount] = new NpcAction(0, AllGoneAct, 0);
        c.NpcActionCount++;
    }


    // orig: SetNpcAlone_ (npc.c); the search from the last act down for one to drop, its talk freed and the acts above it moved down
    private static void DropOneAct(Creature c)
    {
        var acts = c.NpcActions;
        for (var i = c.NpcActionCount; i >= 0; i--)
        {
            if (acts[i].Act is LeftAct or ResumeAct or ReplyAct)
            {
                continue;
            }
            acts[i] = acts[i] with { Talk = null };
            for (var j = i; j < c.NpcActionCount; j++)
            {
                acts[j] = acts[j + 1];
            }
            return;
        }
    }

    /// <summary>
    /// A member's group leaves the NPC: each member of the group loses the NPC's messages and its pending reply to it, and is seen off if it was linked or had a
    /// reply pending; when no member of the party is linked any more, the NPC is left alone.
    /// </summary>
    // orig: NpcLeaveGroup_ (npc.c); as the original behaves
    // C: whether any member stays linked is asked of every member, in or out of the group
    public void LeaveGroup(int slot, int member)
    {
        var c = npc.Creatures[slot];
        var group = npc.Record(member).Group;
        var linked = false;
        foreach (var m in npc.PartyOrder)
        {
            if (npc.Record(m).Group == group)
            {
                seams.KillMessages(slot, m);
                if (seams.DropReply(m, slot) || c.NpcGreeted[m] != 0)
                {
                    seams.Adios(slot, m);
                }
            }
            if (c.NpcGreeted[m] != 0)
            {
                linked = true;
            }
        }
        if (!linked)
        {
            Alone(slot);
        }
    }

    /// <summary>
    /// The running NPC finds a target within <paramref name="reach"/>: of kind 0 the member talked to if it is near enough, else the nearest member; of a kind above
    /// 0 the nearest creature of that kind; below 0 any creature. A current target still in reach is kept. None found: no target, and it attends nobody.
    /// </summary>
    // orig: NPCFindTarget_ (npc.c); as the original behaves: two walks of MonstersInRadius_'s list
    // C: "nearer" is fcomp's: a NaN distance counts as nearer
    public void FindTarget(int kind, float reach)
    {
        var self = npc.Self;
        var first = seams.CreaturesNear(self.Position, reach);
        if (kind == 0)
        {
            for (var i = first; i != -1; i = npc.Creatures[i].NextInRadius)
            {
                if (i == npc.Dialogue.Member && X87.Below(npc.Creatures[i].RadiusDistance, reach))
                {
                    self.PathCost = 0;
                    self.Target = npc.Dialogue.Member;
                    self.TargetFlag = 1;
                    return;
                }
            }
        }
        var best = -1;
        var nearest = reach;
        for (var i = first; i != -1; i = npc.Creatures[i].NextInRadius)
        {
            var c = npc.Creatures[i];
            if (i == npc.Npc || (kind == 0 && i >= Party.Size) || (kind > 0 && c.Kind != kind))
            {
                continue;
            }
            if (i == self.Target)
            {
                return;
            }
            if (X87.Below(c.RadiusDistance, nearest))
            {
                best = i;
                nearest = c.RadiusDistance;
            }
        }
        self.Target = best;
        self.TargetFlag = 1;
        if (best == -1)
        {
            self.TargetFlag = 0;
            npc.Attend(0xFF);
            return;
        }
        self.PathCost = 0;
    }

    // orig: NPCFindMavinTarget_ (npc.c); the item the Mavin looks for (196)
    private const int MavinItem = 0xC4;

    /// <summary>The running NPC targets the first member in the party's order who carries the Mavin's item; none: no target, and it attends nobody.</summary>
    // orig: NPCFindMavinTarget_ (npc.c); as the original behaves
    public void FindMavinTarget()
    {
        var self = npc.Self;
        foreach (var m in npc.PartyOrder)
        {
            if (seams.ItemSlot(npc.Record(m), MavinItem) >= 0)
            {
                self.Target = m;
                self.TargetFlag = 1;
                return;
            }
        }
        self.Target = -1;
        self.TargetFlag = 0;
        npc.Attend(0xFF);
    }
}

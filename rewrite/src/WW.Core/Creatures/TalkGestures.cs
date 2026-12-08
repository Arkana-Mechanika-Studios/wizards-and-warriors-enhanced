using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>What the NPCs' talking gestures call and do not own: the creature's animation sets.</summary>
// new: the boundary of NpcTalkAnim_ and NpcTalkAnimEnd_ (npc.c) towards asets.c and monster.c
public interface ITalkGestureSeams
{
    /// <summary>The animation sets: the loaded sets and the queue.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>The animation of the NPC's talking pose (its mode's set, else its ready set).</summary>
    // orig: GetNPCModeAnim_ (npc.c) seam
    int PoseAnimation(int mon);
}

/// <summary>
/// The NPCs' talking gestures: while an NPC speaks it plays its talk sets (230 to 232, in a random order, then its pose) and, when the talk starts, its
/// mode's animation becomes the talking one; when the talk ends the mode's animation is set back from its pose. A creature that is not a living NPC standing
/// in a talking mode (none, 8, 9 or 12) makes no gesture; nor does NPC 76, nor NPC 23 in mode 8.
/// </summary>
// orig: NpcTalkAnim_, NpcTalkAnimEnd_ (npc.c), ASetRandSeq_, Anim_Talk_ (asets.c); as the original behaves;
// tests: fq_cs_specs_replay5 (Replay5Adapters)
public sealed class TalkGestures(CreatureTable table, GameRandom random, ITalkGestureSeams seams)
{
    /// <summary>The first of the three talk sets (230, 231, 232).</summary>
    public const int TalkSets = 230;

    private const int TalkSetCount = 3, NoSet = -1;
    // NPC 76 never gestures, NPC 23 not in mode 8; the talking modes: none, 8, 9, 12 (and -1)
    private const short Mute = 0x4C, Seated = 0x17;
    private const ushort Idle = 0, ModeA = 8, ModeB = 9, ModeC = 12, NoMode = 0xFFFF;
    // the model 74 gestures while flying
    private const short FlyingTalker = 0x4A;
    // AiFlags: +0xC 8 a mount's rider set (meaning UNCERTAIN), +0xE 0x80 gesturing, +0xF 4 and 0x20 and 0x40
    // Anim_Talk_'s sets: mounted 135, ridden 181, under water 195, flying 33
    private const int MountedTalk = 135, RiddenTalk = 181, UnderwaterTalk = 195, FlyingTalk = 33;

    /// <summary>
    /// The NPC gestures: its talk sets are drawn in a random order (with one more draw for the third when only two are loaded) and queued after the one
    /// playing, its pose last; with <paramref name="start"/> its mode's animation becomes the talking one. It is marked as gesturing.
    /// </summary>
    // orig: NpcTalkAnim_ (npc.c); as the original behaves
    public void Talk(int npc, bool start)
    {
        var c = table[npc];
        if (!Talks(c))
        {
            return;
        }
        var flyingTalker = c.Type is { TypeId: FlyingTalker };
        if ((c.Flags & MoveFlags.Hover) != 0 && !flyingTalker)
        {
            return;
        }
        var pose = seams.PoseAnimation(npc);
        var order = new int[TalkSetCount];
        var count = RandomSets(npc, TalkSets, TalkSetCount, order);
        var first = count > 0 ? order[0] : pose;
        var second = count > 1 ? order[1] : count > 0 ? order[0] : NoSet;
        var third = count > 2 ? order[2] : count > 1 ? order[random.Next(2)] : count > 0 ? order[0] : NoSet;
        var fourth = count > 0 ? pose : NoSet;
        if (start)
        {
            c.ActionAnimation = (short)TalkAnimation(npc, first);
            c.AiFlags |= CreatureFlags.AnimationModeSet;
        }
        seams.Animations.QueueAnimations(npc, first, second, third, fourth);
        c.AiFlags |= CreatureFlags.Gesturing;
    }

    /// <summary>The NPC stops gesturing: if it was, and it still talks, its mode's animation is set back from its pose and played after the one playing.</summary>
    // orig: NpcTalkAnimEnd_ (npc.c); as the original behaves
    public void End(int npc)
    {
        var c = table[npc];
        if ((c.AiFlags & CreatureFlags.Gesturing) == 0)
        {
            return;
        }
        c.AiFlags &= ~CreatureFlags.Gesturing;
        if (!Talks(c))
        {
            return;
        }
        c.ActionAnimation = (short)TalkAnimation(npc, seams.PoseAnimation(npc));
        c.AiFlags |= CreatureFlags.AnimationModeSet;
        seams.Animations.QueueAnimations(npc, c.ActionAnimation, NoSet, NoSet, NoSet);
    }

    /// <summary>
    /// The loaded ones of <paramref name="n"/> sets from <paramref name="first"/> are written to <paramref name="order"/> in a random order: a draw among
    /// all of them, again until each is taken (a draw of one taken is drawn again). Their number; none for a creature with its rider's sets.
    /// </summary>
    // orig: ASetRandSeq_ (asets.c); as the original behaves
    public int RandomSets(int mon, int first, int n, int[] order)
    {
        if ((table[mon].AiFlags & CreatureFlags.Rider) != 0)
        {
            return 0;
        }
        if (n < 1)
        {
            n = 1;
        }
        var loaded = new int[n];
        var count = 0;
        for (var set = first; set < first + n; set++)
        {
            if (seams.Animations.HasAnimation(mon, set))
            {
                loaded[count++] = set;
            }
        }
        for (var placed = 0; placed < count;)
        {
            var k = random.Next(count);
            if (loaded[k] != NoSet)
            {
                order[placed++] = loaded[k];
                loaded[k] = NoSet;
            }
        }
        return count;
    }

    /// <summary>
    /// The set a creature talks with, given its pose's <paramref name="pose"/>: none when it may not; mounted, its mounted set; with its rider's sets, the
    /// ridden one; under water or flying, the sets for there; else the pose, then the talk sets 230 to 232, the first loaded (0 none).
    /// </summary>
    // orig: Anim_Talk_ (asets.c); as the original behaves
    public int TalkAnimation(int mon, int pose)
    {
        var c = table[mon];
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        if ((c.AiFlags & CreatureFlags.Mount) != 0 && (c.Flags & MoveFlags.Hover) != 0 && seams.Animations.HasAnimation(mon, MountedTalk))
        {
            return MountedTalk;
        }
        if ((c.AiFlags & CreatureFlags.Rider) != 0)
        {
            if (seams.Animations.HasAnimation(mon, RiddenTalk))
            {
                return RiddenTalk;
            }
        }
        else if ((c.Flags & MoveFlags.HeadUnder) != 0)
        {
            if (FirstLoaded(mon, pose, out var set))
            {
                return set;
            }
            if (seams.Animations.HasAnimation(mon, UnderwaterTalk))
            {
                return UnderwaterTalk;
            }
        }
        else if ((c.Flags & MoveFlags.Hover) != 0 && seams.Animations.HasAnimation(mon, FlyingTalk))
        {
            return FlyingTalk;
        }
        return FirstLoaded(mon, pose, out var found) ? found : 0;
    }

    // the pose, then the talk sets 230 to 232: the first loaded
    private bool FirstLoaded(int mon, int pose, out int set)
    {
        if (seams.Animations.HasAnimation(mon, pose))
        {
            set = pose;
            return true;
        }
        for (set = TalkSets; set < TalkSets + TalkSetCount; set++)
        {
            if (seams.Animations.HasAnimation(mon, set))
            {
                return true;
            }
        }
        return false;
    }

    // a living NPC (not 76; not 23 in mode 8) standing in a talking mode
    private static bool Talks(Creature c) =>
        c.InUse != 0 && c.Mind is not null && c.DeathState < DeathStates.Dead && c.Species != Mute && !(c.Species == Seated && c.Action == ModeA)
        && c.Action is Idle or NoMode or ModeA or ModeB or ModeC;
}

using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// A creature's animation runs on by the frame's ticks: a body turns as it falls, the frame steps (fast when it hurries), and an animation that has played to its end
/// ends the action it showed, which decides what the creature does next and how long it waits.
/// </summary>
// orig: MonsterAnimate_ (monster.c), CheckModeAnim_ (monster.c); as the original behaves; tests: WW.FunctionTests FightAdapters
public sealed class CreatureAnimation(CreatureTable table, ObjectWorld world, Party party, FightRules rules, IFightSeams seams)
{
    private const short NeverWalksType = 0x21;
    private const byte LyingBit = 0x04, PinnedBit = 0x08;
    private const int MostTurn = 32, LeastTurn = 4;
    private const int HurryStep = 3, NearStart = 8, FirstFrames = 100;
    private const int SleepSequence = 0xAC;
    private const int QuickBonus = 20, MinimumWait = 500;
    private const byte FollowsOffHand = 2;
    private const double WaitScale = 1e-4;
    private const short NoSequence = -1;

    /// <summary>The animation runs on by some ticks: a falling body's turn, then the frames, ending its animation and starting the next when it is done.</summary>
    // orig: MonsterAnimate_ (monster.c); as the original behaves
    // C: a waiting creature that is held does not animate; the turn is half the body's word, within 32, times the ticks, applied above 4; a hurrying animation
    // steps 3 frames, 100 near its start, never past its end; at the end the next queued sequence is taken only when the action's end says so
    public void Animate(int mon, int ticks)
    {
        var c = table[mon];
        if (c.DeathState < DeathStates.Dead && c.Action == CreatureAction.Waiting && (c.DeathState == DeathStates.Stone || c.Afflictions[Affliction.Asleep] != 0 || c.Afflictions[Affliction.Paralyzed] != 0))
        {
            return;
        }
        var body = world.CreatureObjects[mon];
        var neverWalks = c.Type is { TypeId: NeverWalksType };
        if (!body.HasTurningObject && !neverWalks && (((byte)c.Flags2 & LyingBit) != 0 || c.AnimSeq == seams.Animations.DeathAnimation(mon, AnimationSequences.Death)))
        {
            Turn(c, ticks);
        }
        var step = 1;
        if ((c.AiFlags & CreatureFlags.AnimationModeSet) != 0)
        {
            step = HurryStep;
            var seq = body.Sequences[c.AnimSeq];
            if (body.Frame - seq.First < NearStart)
            {
                step = FirstFrames;
            }
            else
            {
                var left = seq.Last - body.Frame;
                if (left < 1)
                {
                    left = 1;
                }
                if (left < step)
                {
                    step = left;
                }
            }
        }
        for (var i = 0; i < ticks; i++)
        {
            body.Frame += step;
            if (body.Sequences[c.AnimSeq].Last >= body.Frame)
            {
                continue;
            }
            c.AiFlags &= ~CreatureFlags.AnimationModeSet;
            step = 1;
            if (ActionEnds(mon) && c.AnimSeqBack != NoSequence)
            {
                c.AnimSeq = c.AnimSeqBack;
                c.AnimSeqBack = c.LaterSequences[0];
                c.LaterSequences[0] = c.LaterSequences[1];
                c.LaterSequences[1] = c.LaterSequences[2];
                c.LaterSequences[2] = NoSequence;
            }
            body.Frame = body.Sequences[c.AnimSeq].First;
        }
    }

    // a falling body turns by half its turning word, within 32 a tick; a body that lies or is pinned keeps its word
    private static void Turn(Creature c, int ticks)
    {
        var turn = c.CorpseTurn / 2;
        turn = turn > MostTurn ? MostTurn : turn < -MostTurn ? -MostTurn : turn;
        turn *= ticks;
        if (Abs(turn) <= LeastTurn)
        {
            return;
        }
        c.Angle = (float)(turn + (double)c.Angle);
        if (((byte)c.Flags2 & (LyingBit | PinnedBit)) == 0)
        {
            c.CorpseTurn -= (short)turn;
        }
    }

    // C: cdq, xor, sub
    private static int Abs(int v) => v < 0 ? -v : v;     // the original's neg: int.MinValue stays itself (Math.Abs would throw)

    /// <summary>
    /// The animation of the creature's action has played out: what it does next. True when its next queued animation is to play. A blow or a spell ends in a wait,
    /// shorter for quick fighters and casters; a block or a flinch returns to the action before it; a dead body lies down and comes to rest.
    /// </summary>
    // orig: CheckModeAnim_ (monster.c); as the original behaves
    // C: a creature whose thrown item left its hand grows it back first; an off-hand blow to follow skips the wait; the wait is only raised, compared unsigned
    public bool ActionEnds(int mon)
    {
        var c = table[mon];
        if (c.ThrownWord != 0)
        {
            seams.RegrowItem(mon);
        }
        var quick = 0;
        switch (c.Action)
        {
            case 5 or 6:
                c.Action = (ushort)c.ActionArg;
                c.AnimSeq = c.ActionAnimation;
                if (c.Action == CreatureAction.Walking)
                {
                    c.Action = CreatureAction.Ready;
                    c.ActionArg = 0;
                    c.AttackHand = 0;
                    c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
                    c.AnimSeq = c.ActionAnimation;
                }
                return false;
            case CreatureAction.Casting:
                if (seams.Traits.TraitUsable(mon, (int)Trait.Quickspeak))
                {
                    quick = QuickBonus;
                }
                if (mon < CreatureTable.PartySlots)
                {
                    quick += party[mon]!.SkillLevel(Skill.Incantation);
                }
                return Wait(mon, c, quick);
            case CreatureAction.Attacking:
                if ((c.BlowFlags & FollowsOffHand) != 0)
                {
                    c.Action = CreatureAction.Ready;
                    c.ActionArg = 0;
                    c.AttackHand = 0;
                    c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
                    c.AnimSeq = c.ActionAnimation;
                    c.PhaseClock = 0;
                    return true;
                }
                if (seams.Traits.TraitUsable(mon, (int)Trait.TigerStrike))
                {
                    quick = QuickBonus;
                }
                if (mon < CreatureTable.PartySlots)
                {
                    quick += party[mon]!.SkillLevel(Skill.Prowess);
                }
                return Wait(mon, c, quick);
            case 4 or 10 or 15:
                return Wait(mon, c, quick);
            case 7:
                return LieDown(mon, c);
            case CreatureAction.Resting:
                c.ActionArg = (short)((c.AiFlags & CreatureFlags.IdleWhenFreed) != 0 ? -1 : 0);
                c.Action = (ushort)c.ActionArg;
                c.AttackHand = 0;
                c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Idle);
                c.AnimSeq = c.ActionAnimation;
                return true;
            case 16:
                c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, SleepSequence);
                c.AnimSeq = c.ActionAnimation;
                return false;
            default:
                return true;
        }
    }

    // the action ends in a wait in the ready stance, shortened by the quick percent, at least half a second, scaled by the speed of game time
    // C: a blow's time has the special blow and the quickness applied, as the attack wait's
    private bool Wait(int mon, Creature c, int quick)
    {
        var t = rules.ActionTimeOf(mon);
        if (c.Action == CreatureAction.Attacking)
        {
            t = rules.AdjustActionTime(mon, t);
        }
        c.Action = CreatureAction.Waiting;
        c.ActionTimer = 0;
        if (quick > 0)
        {
            t -= t * quick / 100;
        }
        if (t < MinimumWait)
        {
            t = MinimumWait;
        }
        var wait = X87.Chop(t * ((double)rules.PhaseMultiplier * (float)WaitScale));
        if ((uint)wait > c.PhaseClock)
        {
            c.PhaseClock = (uint)wait;
        }
        c.AttackHand = 0;
        c.ActionArg = (short)CreatureAction.Waiting;
        c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        return true;
    }

    // a dead body: lying down it marks its object; a falling one that reaches its last pose comes to the ground
    private bool LieDown(int mon, Creature c)
    {
        if (c.AnimSeq == seams.Animations.DeadDownAnimation(mon, AnimationSequences.DeadDown))
        {
            world.CreatureObjects[mon].ShadowTexture = WorldObject.NoShadow;
        }
        if ((c.AiFlags & CreatureFlags.RiderGone) != 0 && c.AnimSeqBack == seams.Animations.DeadDownAnimation(mon, AnimationSequences.DeadDown))
        {
            c.Position = c.Position with { Y = seams.Ground.AdjustBase(c.Position, 0f).Y };
            c.AiFlags &= ~CreatureFlags.RiderGone;
        }
        return true;
    }
}

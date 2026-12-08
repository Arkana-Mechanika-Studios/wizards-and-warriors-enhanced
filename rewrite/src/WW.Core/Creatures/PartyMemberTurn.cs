using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>
/// One party member's turn: the timers and afflictions, the marching order, orders, poison and crushing, the deed queued from the interface, then the order walk and what follows the move. The fight, the character sheet, the props and the NPCs' reach are named seams.
/// </summary>
// orig: MonsterUpdatePC_ (monster.c); as the original behaves, less the marching block (MarchingOrder), the orders (PartyOrders)
// orig: MonsterUpdatePC_ (monster.c); and its world_move_ (CreatureWalker)
// each of the parts left out is C# since an earlier round
// tests: WorldMoveOracleTests
public sealed class PartyMemberTurn(CreatureTable table, ObjectWorld world, PartyMotion party, CreatureDecisions decisions, CreatureTurn turn, GameRandom random, IMemberTurnSeams seams)
{
    private const byte MovedBit = 0x02;
    private const int LatchReadyMode = 0x1E;
    private const int LatchSlotMask = 0xFFFF;
    private const int ReadyIdleAnimation = 0x2F;
    private const int ReadyWaitMs = 3000;
    private const int LethalDamage = 1000;
    private const int WallSlidBit = 8;
    private const int DeedSpell = 0x10, DeedUse = 0x11, DeedFight = 0x15, DeedHide = 0x19, DeedBite = 0x1D, DeedSteal = 0x22, DeedSpecial = 0x46;
    private const short NoDeed = -1;
    private const byte DeedKept = 1;
    private const float Tenth1000 = 1e-4f;
    private const double BudgetPerSpeed = 16.0, BudgetDouble = 2.0;

    /// <summary>The whole turn of one member for one frame.</summary>
    public void Run(int member, int ticks, in MemberFrame frame)
    {
        var c = table[member];
        var body = world.CreatureObjects[member];
        var facts = frame.Turn;
        var ms = facts.Walk.FrameMs;
        var gameMs = facts.GameMs;
        decisions.ValidateTarget(member);
        c.Flags2 = (MoveFlags2)((byte)c.Flags2 & ~MovedBit);
        if (frame.OwnedHere)
        {
            seams.ReQuiver(member);
        }
        if (facts.Authority)
        {
            seams.CharacterUpkeep(member);
        }
        RunOutLight(member, gameMs, facts.PhaseMultiplier);
        party.SpiritEye[member] = RunOut(party.SpiritEye[member], gameMs, facts.PhaseMultiplier);
        turn.RunOutEnchants(member, c, gameMs, facts);
        if (c.FadeDirection != 0)
        {
            turn.Fade(member, c, body, ms);
        }
        if (ticks > 0)
        {
            seams.Animate(member, ticks);
        }
        Blink(member, c, ticks);
        if ((c.AiFlags & CreatureFlags.Vanishing) != 0)
        {
            turn.Vanish(member, c, body, facts);
            if ((c.AiFlags & CreatureFlags.Gone) != 0)
            {
                return;
            }
            c.AiFlags |= CreatureFlags.VanishStarted;
        }
        TellLatch(member, c, frame);
        if (c.PathCost > 0)
        {
            c.PathCost -= ms;
        }
        if (c.DeathState is DeathStates.Alive or DeathStates.Mount)
        {
            c.PhaseClock = (uint)gameMs >= c.PhaseClock ? 0 : c.PhaseClock - (uint)gameMs;
        }
        decisions.WearOffAfflictions(member, gameMs, facts.PhaseMultiplier);
        EndDisabled(c);
        if (c.Action != CreatureAction.Waiting)
        {
            decisions.SetAffliction(member, (int)Affliction.Asleep, 0);
            decisions.SetAffliction(member, (int)Affliction.Paralyzed, 0);
        }
        if (c.Action is CreatureAction.Ready or CreatureAction.Walking or CreatureAction.Waiting)
        {
            c.ActionTimer = 0;
        }
        var follows = false;
        if (!facts.MultiPlayer)
        {
            follows = seams.March(member);
        }
        seams.ExecuteOrders(member);
        var headChanged = SenseHead(member, member);
        if (!facts.Authority)
        {
            return;
        }
        if ((c.AiFlags & CreatureFlags.SpecialKind) != 0)
        {
            c.Air = c.AirMax;
        }
        else
        {
            if (c.DeathState == DeathStates.Alive && c.Afflictions[Affliction.PoisonStrength] != 0)
            {
                Poison(member, c, gameMs, facts.PhaseMultiplier);
            }
            if (facts.Walk.CrushTick && (c.AiFlags & CreatureFlags.Crushed) != 0)
            {
                Crush(member, c);
            }
        }
        turn.Breathe(member, c, gameMs, facts);
        var index = seams.PlayerIndex(member);
        var steered = index < 0 ? CreatureTable.NoTarget : frame.PlayerAop[index];
        c.AiFlags &= ~CreatureFlags.LostSight;
        RunQueuedDeed(member, c, follows);
        ReadyWait(member, c, ms, facts.Walk.Ramping);
        DropGoneTarget(c);
        if (follows)
        {
            return;
        }
        if ((member == steered && party.OrderType[steered] == 0) || (c.Riding != CreatureTable.NoTarget && table[c.Riding].DeathState == DeathStates.Mount))
        {
            if (c.DeathState != DeathStates.Alive)
            {
                return;
            }
            if (party.LatchedProp[member] != 0)
            {
                seams.DragProp(member, party.LatchedProp[member]);
            }
        }
        else if (!WalkAndMove(member, c, facts, headChanged))
        {
            return;
        }
        seams.NpcsNotice(member);
        seams.HoldTrigger(member);
    }

    // orig: GetPhysicsFlags_ (monster.c) as MonsterUpdatePC_ calls it: a change of the walker's head's water marks the panel
    private bool SenseHead(int member, int walker)
    {
        var changed = seams.SensePhysics(walker);
        if (changed)
        {
            party.PanelDirty[member] = true;
        }
        return changed;
    }

    // orig: MonsterUpdatePC_ (monster.c);: a rider's mount walks for it, then onward, what the move leaves
    // C: false: the turn ends here (a dead or falling member takes no notice of NPCs)
    // C: headChanged is the frame's one local (esp + 0x16C): the member's own GetPhysicsFlags_ after ExecutePCOrders_, then its mount's when it rides
    private bool WalkAndMove(int member, Creature c, in TurnFrame facts, bool headChanged)
    {
        seams.FollowOrders(member);
        var sub = member;
        var mover = c;
        if (c.Riding != CreatureTable.NoTarget)
        {
            sub = c.Riding;
            mover = table[sub];
            mover.Flags2 = (MoveFlags2)((byte)mover.Flags2 & ~MovedBit);
            mover.WalkDistance = c.WalkDistance;
            if (c.WalkDistance > 0)
            {
                var ownLift = world.CreatureObjects[member].ModelLift;
                mover.WalkGoal = new Vec3(c.WalkGoal.X, (float)((double)c.WalkGoal.Y + world.CreatureObjects[sub].ModelLift - ownLift), X87.LoadStore(c.WalkGoal.Z));
            }
            else
            {
                mover.WalkGoal = new Vec3(X87.LoadStore(world.CreatureObjects[sub].CollisionBase.X), X87.LoadStore(world.CreatureObjects[sub].CollisionBase.Y), X87.LoadStore(world.CreatureObjects[sub].CollisionBase.Z));
                mover.PathState[0] = 0;
                mover.PathState[2] = 0;
            }
            headChanged = SenseHead(member, sub);
        }
        var before = mover.Position;
        var wallHit = 0;
        if (seams.WalkOrdered(member, sub, headChanged) is { } move)
        {
            before = move.OldPosition;
            wallHit = seams.MoveOrdered(move);
        }
        if (facts.MultiPlayer && facts.Controller)
        {
            seams.NetPush();
        }
        seams.PushedObjects();
        if (c.DeathState != DeathStates.Alive)
        {
            return false;
        }
        if (facts.Walk.Ramping)
        {
            SpendBudget(c, before, mover.Position);
        }
        if ((wallHit & WallSlidBit) != 0)
        {
            mover.PathCost = 0;
        }
        if (sub != member)
        {
            seams.MountFollows(sub, mover.Mount);
        }
        else if (mover.Mount != CreatureTable.NoTarget)
        {
            seams.MountFollows(member, mover.Mount);
        }
        if (party.LatchedProp[member] != 0)
        {
            seams.DragProp(member, party.LatchedProp[member]);
        }
        return facts.Authority;
    }

    // orig: MonsterUpdatePC_ (monster.c);: in the fight ramp, what the step cost, along the floor
    // C: the distance is DeltaVec_'s with the old place lifted to the new height; the budget does not go below 0
    private static void SpendBudget(Creature c, Vec3 before, Vec3 now)
    {
        var distance = PartyOrders.Distance(before with { Y = now.Y }, now);
        c.MoveBudget = (float)((double)c.MoveBudget - distance);
        if (X87.Above(0f, c.MoveBudget))
        {
            c.MoveBudget = 0f;
        }
    }

    // orig: MonsterUpdatePC_ (monster.c);: the light spell's two timers
    private void RunOutLight(int member, int gameMs, float phaseMultiplier)
    {
        if (party.SpellLight[member] == 0)
        {
            return;
        }
        party.SpellLight[member] = RunOut(party.SpellLight[member], gameMs, phaseMultiplier);
        if (party.SpellLight[member] == 0)
        {
            party.SpellBrite[member] = 0;
        }
    }

    // orig: MonsterUpdatePC_ (monster.c); the timers of
    // C: the scale is the phase speed times 1e-4 rounded to a float, in a 32-bit slot; a signed int is loaded (a poison timer's is unsigned)
    private static int RunOut(int left, int gameMs, float phaseMultiplier)
    {
        if (left == 0)
        {
            return 0;
        }
        var scale = (float)(phaseMultiplier * (double)Tenth1000);
        var period = X87.Chop(left * (double)scale);
        return gameMs < period ? X87.Chop((period - gameMs) / (double)scale) : 0;
    }

    // orig: MonsterUpdatePC_ (monster.c);: the blink of a member, which draws with no type's eye rule
    private void Blink(int member, Creature c, int ticks)
    {
        if (c.DeathState != DeathStates.Alive)
        {
            turn.ShowEyes(member, c, CreatureTurn.EyeOpen);
            return;
        }
        if (turn.BlinkDraw(c, ticks) is { } eyes)
        {
            turn.ShowEyes(member, c, eyes);
        }
    }

    // orig: MonsterUpdatePC_ (monster.c);: a member whose drag ends with the fight in question lets go
    private void TellLatch(int member, Creature c, in MemberFrame frame)
    {
        var latch = party.LatchedProp[member];
        if (latch == 0)
        {
            return;
        }
        var ends = frame.ReadyMode[member] != LatchReadyMode || c.DeathState != DeathStates.Alive;
        if (!ends && ObjectRef.Of(latch).IsCreature)
        {
            var dragged = table[latch & LatchSlotMask];
            ends = dragged.InUse == 0 || dragged.DeathState < 1;
        }
        if (ends)
        {
            seams.LatchTold(member);
        }
    }

    // orig: MonsterUpdatePC_ (monster.c);: the disabled state ends with its game time
    // C: the budget is the walking speed times 16 times 2, in doubles rounded to a float
    private static void EndDisabled(Creature c)
    {
        if (c.Action != CreatureAction.Waiting || c.PhaseClock >= 1)
        {
            return;
        }
        var next = (c.AiFlags & CreatureFlags.IdleWhenFreed) != 0 ? -1 : 0;
        c.ActionArg = (short)next;
        c.Action = (ushort)next;
        c.PhaseClock = 0;
        c.MoveBudget = (float)(c.WalkSpeed * BudgetPerSpeed * BudgetDouble);
    }

    // orig: MonsterUpdatePC_ (monster.c);: the poison's tick
    // C: the timer is loaded as an unsigned 64-bit value; below the poison's amount the member's hit points are taken to 1 and it takes lethal damage from the fight's code
    private void Poison(int member, Creature c, int gameMs, float phaseMultiplier)
    {
        var scale = (float)(phaseMultiplier * (double)Tenth1000);
        var period = X87.Chop((double)(uint)c.Afflictions[Affliction.PoisonClock] * scale);
        if (period > gameMs)
        {
            decisions.SetAffliction(member, (int)Affliction.PoisonClock, X87.Chop((period - gameMs) / (double)scale));
            return;
        }
        decisions.SetAffliction(member, (int)Affliction.PoisonClock, c.Afflictions[Affliction.PoisonPeriod]);
        if ((uint)(int)c.HitPoints > (uint)c.Afflictions[Affliction.PoisonStrength])
        {
            c.HitPoints = (short)(c.HitPoints - (short)c.Afflictions[Affliction.PoisonStrength]);
            c.MemberHitPoints = c.HitPoints;
            party.PanelDirty[member] = true;
            seams.NetState(member);
            return;
        }
        c.HitPoints = 1;
        seams.Hurt(member, LethalDamage, CreatureTable.NoTarget);
    }

    // orig: MonsterUpdatePC_ (monster.c);: being crushed: 1d5+1 and a random sound of ten (_crushSfx)
    // the two draws in that order
    // orig: DamageDice_ (combat.c); DiceRoll_ (deep6.c), as the original behaves
    private void Crush(int member, Creature c)
    {
        c.AiFlags &= ~CreatureFlags.Crushed;
        var amount = 1 + random.Next(5) + 1;
        var sound = Fight.TurnDamage.CrushSounds[random.Next(Fight.TurnDamage.CrushSounds.Length)];
        seams.Hurt(member, amount, sound);
    }

    // orig: MonsterUpdatePC_ (monster.c);: the deed queued from the interface
    // the queue of the member's own fight is not ported
    private void RunQueuedDeed(int member, Creature c, bool follows)
    {
        var q = party.ActionQueue[member];
        if (q.Action == NoDeed)
        {
            return;
        }
        if (q.Target == member)
        {
            c.LockedTarget = CreatureTable.NoTarget;
        }
        else
        {
            c.LockedTarget = q.Target;
            if (q.Target is >= 0 and < CreatureTable.PartySlots && table[q.Target].Group == c.Group)
            {
                c.LockedTarget = CreatureTable.NoTarget;
            }
        }
        if ((c.AiFlags & CreatureFlags.GhostLike) != 0)
        {
            c.LockedTarget = CreatureTable.NoTarget;
        }
        if (c.Action is not (CreatureAction.Ready or CreatureAction.Walking))
        {
            return;
        }
        var skip = follows;
        if (q.Target == CreatureTable.NoTarget)
        {
            party.ActionLock[member] = 0;
            party.ActionQueue[member] = q with { Action = NoDeed };
            skip = false;
        }
        else if (seams.ActionInvalid(member))
        {
            party.ActionLock[member] = 0;
            party.ActionQueue[member] = q with { Action = NoDeed };
            skip = false;
        }
        if (skip)
        {
            return;
        }
        q = party.ActionQueue[member];
        party.PanelDirty[member] = true;
        switch (q.Action)
        {
            case DeedFight:
                seams.Fight(member, q.Target);
                seams.DeedTold(member, DeedAck.Fight);
                break;
            case DeedSpell:
                c.CurrentSpell = q.Argument;
                seams.CastSpell(member, q.Target);
                seams.DeedTold(member, DeedAck.Spell);
                break;
            case DeedUse:
                c.CurrentItem = q.Argument;
                seams.Use(member, q.Target);
                seams.DeedTold(member, DeedAck.Use);
                break;
            case DeedSteal:
                seams.Steal(member, q.Target);
                seams.DeedTold(member, DeedAck.Steal);
                break;
            case DeedBite:
                seams.Bite(member, q.Target);
                seams.DeedTold(member, DeedAck.Fight);
                break;
            case DeedHide:
                seams.Hide(member);
                seams.DeedTold(member, DeedAck.Fight);
                break;
            case DeedSpecial:
                seams.SpecialDeed(member, q.Target, q.Argument);
                seams.DeedTold(member, DeedAck.Fight);
                break;
            default:
                seams.DeedTold(member, DeedAck.Fight);
                party.ActionQueue[member] = q with { Action = NoDeed, Target = NoDeed };
                c.Target = CreatureTable.NoTarget;
                c.TargetFlag = 0;
                party.ActionLock[member] = 0;
                party.ClearOrder(member);
                seams.OrdersCleared(member);
                break;
        }
        party.ClearOrder(member);
        seams.OrdersCleared(member);
        q = party.ActionQueue[member];
        if ((q.Flags & DeedKept) != 0)
        {
            return;
        }
        party.ActionQueue[member] = q with { Action = NoDeed, Target = NoDeed };
        c.Target = CreatureTable.NoTarget;
        party.ActionLock[member] = 0;
        c.TargetFlag = 0;
    }

    // orig: MonsterUpdatePC_ (monster.c);: a member at its ready stance looks around now and then
    private void ReadyWait(int member, Creature c, int ms, bool ramping)
    {
        if (c.AnimSeq != ReadyIdleAnimation || ramping)
        {
            party.ReadyWait[member] = ReadyWaitMs;
            return;
        }
        if ((uint)party.ReadyWait[member] > (uint)ms)
        {
            party.ReadyWait[member] -= ms;
            return;
        }
        party.ReadyWait[member] = ReadyWaitMs;
        seams.ReadyIdle(member);
    }

    // orig: MonsterUpdatePC_ (monster.c);: a target that left play or is past dying is dropped
    private void DropGoneTarget(Creature c)
    {
        if (c.Target == CreatureTable.NoTarget)
        {
            return;
        }
        var t = table[c.Target];
        if (t.InUse == 0 || t.DeathState >= DeathStates.Dead || (t.AiFlags & CreatureFlags.Gone) != 0)
        {
            c.Target = CreatureTable.NoTarget;
            c.TargetFlag = 0;
        }
    }
}

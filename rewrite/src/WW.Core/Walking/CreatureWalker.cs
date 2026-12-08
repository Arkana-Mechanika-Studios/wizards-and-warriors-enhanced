using WW.Core.Creatures;
using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;
using MoveFlags = WW.Core.Physics.MoveFlags;

namespace WW.Core.Walking;

/// <summary>
/// One frame of a creature's walking: when it thinks (every 1000 ms), where it steers, the state words of walking, running, flying and landing, the turn and the step.
/// <b>The result of the frame is the wanted place (<see cref="Creature.Position"/>) and the <see cref="WalkMove"/> that puts it into the world.</b>
/// </summary>
// new: holds the walking part of MonsterUpdateMON_ and the order walk of MonsterUpdatePC_ (monster.c); tests: WorldMoveOracleTests
public sealed class CreatureWalker(ObjectWorld world, PathFinder paths, TargetSearch targets, IWalkSeams seams, GameRandom random)
{
    /// <summary>A flier's cruising height when its type gives none.</summary>
    public const int DefaultCruise = 1536;

    private const float Arrived = 32.0f;
    private const int ThinkMs = 1000;
    private const int RetrySoonMs = 2000;
    private const int RetryLongMs = 5000;
    private const int TargetSearchRadius = 0x2800;
    private const int FarTarget = 6000;
    private const int NearTarget = 2000;
    private const int MustRunKind = 26;
    private const int SpeciesThatWandersOff = 65;
    private const int NeverWalksType = 33;
    private const short GaitWalk = 0;
    private const short GaitRun = 4;
    private const short GaitFly = 5;
    private const float RunMultiplier = 2.5f;
    private const int AirborneRadius = 128;
    private const int GroundRadius = 768;
    private const float Hover = 1536.0f;
    private const double RiseRate = 2048.0;
    private const double SinkRate = 1024.0;
    private const double CeilingMargin = 512.0;
    private const int LookMinSeconds = 5;
    private const int LookSpreadSeconds = 8;
    private const short FlyingAnim1 = 33;
    private const short FlyingAnim2 = 31;

    private static int Medium(Creature c)
    {
        var flying = (c.Flags & MoveFlags.Hover) != 0;
        var swimming = (c.Flags & MoveFlags.HeadUnder) != 0;
        return flying ? swimming ? 3 : 1 : swimming ? 2 : 0;
    }

    private Creature Slot(int slot) => world.CreatureObjects[slot].Creature!;

    private WorldObject Body(int slot) => world.CreatureObjects[slot];

    /// <summary>The walking part of one creature's frame. Null when the type never walks: there is no move.</summary>
    // orig: MonsterUpdateMON_ (monster.c); its code to its world_move_; as the original behaves; tests: WorldMoveOracleTests
    public WalkMove? UpdateMonster(int mon, int sub, WalkFrame frame, int physics, WalkVoice voice, bool isTalking)
    {
        paths.Frame = frame;
        var creature = Slot(mon);
        var mover = Slot(sub);
        var body = Body(sub);
        var before = mover.Position;
        var medium = 0;
        var moved = false;
        if (creature.DeathState == 0)
        {
            var type = creature.Type;
            if (type is not null && ((type.KindFlags & 0x02) != 0 || (type.KindFlags & 0x40) != 0 || (type.KindFlags & 0x80) != 0 || (type.KindFlags2 & 1) != 0))
            {
                creature.Target = -1;
                creature.TargetFlag = 0;
            }
            if (mover.Action > 1)
            {
                mover.SteerPoint = body.CollisionBase;
            }
            else if (mover.PathCost <= 0)
            {
                Think(mon, sub, creature, mover);
            }
            Growl(mon, creature, voice, isTalking);
            if (type?.TypeId == NeverWalksType)
            {
                return null;
            }
            FlightRoll(mon, sub, mover, frame);
            medium = Medium(mover);
            var steer = SteerHeight(mon, sub, creature, mover, medium);
            medium = Medium(mover);
            WalkStep(mon, sub, creature, mover, body, steer, medium, frame, physics, voice);
            if (creature.Target != -1 && (ushort)mover.Action != CreatureAction.Walking)
            {
                seams.FaceTarget(sub, creature.Target);
            }
            moved = true;
        }
        else if (creature.Type?.TypeId == NeverWalksType)
        {
            return null;
        }
        _ = moved;
        CruiseHeight(mon, sub, creature, mover, medium, frame);
        return new WalkMove(body, before, (mover.Flags & MoveFlags.Hover) != 0 ? AirborneRadius : GroundRadius, (byte)((creature.AiFlags & CreatureFlags.RiderGone) != 0 ? 1 : 3));
    }

    // orig: MonsterUpdateMON_ (monster.c);: the 1 in 8 goal, the wander, the target search, the path
    private void Think(int mon, int sub, Creature creature, Creature mover)
    {
        mover.PathCost = ThinkMs;
        if ((creature.Kind == MustRunKind || creature.Species == SpeciesThatWandersOff) && random.Next(8) == 0)
        {
            creature.WalkGoal = Body(mon).CollisionBase;
        }
        paths.Wander(mon);
        var hunts = creature.Afflictions[Affliction.Charmed] > 0 && creature.Afflictions[Affliction.Charmed] <= 6;
        if (creature.Afflictions[Affliction.Insane] != 0 && random.Next(2) != 0)
        {
            hunts = true;
        }
        targets.Find(mon, hunts, TargetSearchRadius);
        paths.PathToTarget(sub, mon, creature.Target);
    }

    // orig: MonsterUpdateMON_ (monster.c);: the growl timer
    private void Growl(int mon, Creature creature, WalkVoice voice, bool isTalking)
    {
        if (voice.Growl > 0)
        {
            return;
        }
        if ((creature.Species == 0 || !isTalking) && ((creature.AiFlags & CreatureFlags.Untargetable) != 0 || (creature.Target != -1 && creature.WalkDistance < FarTarget)) && random.Next(5) == 3)
        {
            seams.Sound(mon, 1);
        }
        voice.Growl = random.Next(10000) + 10000;
    }

    // orig: MonsterUpdateMON_ (monster.c);: fliers take off and land at random, on the crush tick
    private void FlightRoll(int mon, int sub, Creature mover, WalkFrame frame)
    {
        if ((mover.Action != CreatureAction.Walking && mover.Action != CreatureAction.Ready && mover.Action != CreatureAction.Waiting) || (mover.AiFlags & CreatureFlags.Mount) == 0 || (mover.Type?.FlyChance ?? 0) == 0 || !frame.CrushTick)
        {
            return;
        }
        var chance = mover.Type!.FlyChance;
        if ((mover.Flags & MoveFlags.Hover) != 0)
        {
            if (random.Next(30) == 15 && random.Next(100) > chance)
            {
                if (mover.Action == CreatureAction.Walking)
                {
                    mover.Gait = GaitWalk;
                }
                Land(sub, mover);
            }
        }
        else if (random.Next(30) == 15 && random.Next(100) < chance)
        {
            if (mover.Action == CreatureAction.Walking)
            {
                mover.Gait = GaitFly;
            }
            TakeOff(sub, mover);
        }
    }

    // orig: MonsterUpdateMON_ (monster.c);: the steering point's height
    private Vec3 SteerHeight(int mon, int sub, Creature creature, Creature mover, int medium)
    {
        var steer = mover.SteerPoint;
        if (medium == 0)
        {
            return steer with { Y = Body(sub).CollisionBase.Y };
        }
        if (medium == 1)
        {
            var raised = FlierHeight(Body(sub), mover);
            steer = seams.Ground.AdjustBase(steer, raised);
            if (steer.Y < mover.SteerPoint.Y)
            {
                steer = steer with { Y = mover.SteerPoint.Y };
            }
            if (creature.Target == -1 || (creature.AiFlags & CreatureFlags.Fleeing) != 0 || (mover.AiFlags & CreatureFlags.BigFlier) != 0)
            {
                if (steer.Y > Body(sub).CollisionBase.Y)
                {
                    steer = steer with { Y = Body(sub).CollisionBase.Y };
                }
            }
        }
        if (medium == 1 || creature.Target != -1)
        {
            mover.Flags2 |= MoveFlags2.Moved;
        }
        return steer;
    }

    // the cruise height plus the model's lift, chopped to an integer (__CHP then fistp), and returned as a float
    private static float FlierHeight(WorldObject body, Creature mover)
    {
        int altitude = mover.Type is { CruiseHeight: > 0 } t ? t.CruiseHeight : 0;
        if (altitude <= 0)
        {
            altitude = DefaultCruise;
        }
        return X87.Chop((double)altitude + body.ModelLift);
    }

    // orig: MonsterUpdateMON_ (monster.c);: the water stop, arrival, the state words and the step
    // C: the distance is compared with 32 on the float's bits (signed integers), so a negative zero never counts as arrived later than 0; the step length is a float
    private void WalkStep(int mon, int sub, Creature creature, Creature mover, WorldObject body, Vec3 steer, int medium, WalkFrame frame, int physics, WalkVoice voice)
    {
        var delta = VectorMath.Delta(body.CollisionBase, steer);
        var distance = (float)X87.Sqrt(VectorMath.Dot(delta, delta));
        var pathCostNext = 0;
        if (mover.WalkSpeed == 0f)
        {
            distance = 0f;
            pathCostNext = RetryLongMs;
            mover.SteerPoint = body.CollisionBase;
        }
        var type = mover.Type!;
        if (X87.BitsAbove(distance, Arrived))
        {
            var water = seams.IsWater(mover.SteerPoint, sub);
            var blocked = water ? (type.KindFlags & 8) == 0 && (type.KindFlags & 0x20) == 0 : (type.KindFlags & 8) != 0 && (type.KindFlags & 0x20) == 0;
            if (blocked)
            {
                distance = 0f;
                pathCostNext = RetrySoonMs;
                mover.SteerPoint = body.CollisionBase;
            }
        }
        if (!X87.BitsAbove(distance, Arrived))
        {
            ArriveOrLand(sub, mover, frame, physics, pathCostNext);
            return;
        }
        if (medium != 0)
        {
            mover.Flags2 |= MoveFlags2.Moved;
        }
        if (mover.Action == CreatureAction.Ready && mover.WalkSpeed > 0f)
        {
            StartWalking(sub, mover);
        }
        if (mover.Action != CreatureAction.Walking)
        {
            if (mover.AnimSeq is FlyingAnim1 or FlyingAnim2 && (type.KindFlags & 1) == 0 && (mover.AiFlags & CreatureFlags.Mount) == 0 && type.FlyChance != 0)
            {
                mover.Gait = GaitWalk;
                Land(sub, mover);
            }
            return;
        }
        if ((mover.AiFlags & CreatureFlags.Untargetable) == 0 && seams.AnimationDone(mover.AnimSeq))
        {
            mover.ActionArg = 1;
            mover.Gait = GaitWalk;
            seams.Animate(sub, WalkAnimation.Walk);
        }
        ChooseGait(mon, sub, creature, mover, type, frame);
        IdleSound(mon, creature, voice);
        if (!CanStepAfterTurn(sub, mover, body, steer, delta, medium))
        {
            return;
        }
        var speed = mover.WalkSpeed;
        if (mover.Gait == GaitRun)
        {
            speed = (float)(speed * (double)RunMultiplier);
        }
        var stepLength = (float)(frame.FrameMs * (double)speed / frame.UpdateFrequency);
        var whole = X87.Chop(distance);
        if (!(whole < (double)stepLength) && whole > 32)
        {
            var towards = VectorMath.Delta(body.CollisionBase, mover.SteerPoint);
            var step = VectorMath.Scale(VectorMath.Normalized(towards), stepLength);
            mover.Position = VectorMath.Sum(mover.Position, step);
            if (step.Y < 0f && X87.Abs((double)step.X) < X87.Abs((double)step.Y) && X87.Abs((double)step.Z) < X87.Abs((double)step.Y))
            {
                mover.Flags |= MoveFlags.Straight;
            }
        }
        else
        {
            mover.PathCost = 0;
            mover.Position = mover.Position with { X = mover.SteerPoint.X, Z = mover.SteerPoint.Z };
        }
    }

    // orig: EndFly_ (monster.c); as the original behaves: the hover bit is cleared first, then the landing animation
    private void Land(int sub, Creature mover)
    {
        mover.Flags &= ~MoveFlags.Hover;
        seams.Animate(sub, WalkAnimation.Landing);
    }

    // orig: StartFly_ (monster.c); as the original behaves: the hover bit is set first, then the take-off animation
    private void TakeOff(int sub, Creature mover)
    {
        mover.Flags |= MoveFlags.Hover;
        seams.Animate(sub, WalkAnimation.TakeOff);
    }

    private void StartWalking(int sub, Creature mover)
    {
        mover.Action = CreatureAction.Walking;
        mover.ActionArg = 1;
        mover.Gait = GaitWalk;
        mover.PhaseClock = 0;
        seams.Animate(sub, WalkAnimation.Walk);
    }

    private void ArriveOrLand(int sub, Creature mover, WalkFrame frame, int physics, int pathCostNext)
    {
        if (!(frame.HereIsAuthority || (mover.AiFlags & CreatureFlags.FrameOnly) == 0))
        {
            return;
        }
        if (mover.Action == CreatureAction.Walking)
        {
            mover.PathCost = pathCostNext;
        }
        var type = mover.Type!;
        if (mover.AnimSeq is FlyingAnim1 or FlyingAnim2 && (type.KindFlags & 1) == 0 && (mover.AiFlags & CreatureFlags.Mount) == 0 && type.FlyChance != 0)
        {
            if (mover.Action == CreatureAction.Walking)
            {
                mover.Action = CreatureAction.Ready;
                mover.ActionArg = 0;
                mover.PhaseClock = 0;
                mover.Gait = GaitWalk;
            }
            Land(sub, mover);
        }
        else
        {
            StopWalk(sub, mover, physics);
        }
    }

    // orig: Monster_StopWalk_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: a creature that is ready (action 0) gets its ready animation again when the last animation is done or its head's water bit changed; animations 230 to 232 are left alone
    private void StopWalk(int sub, Creature mover, int physics)
    {
        if (mover.Action == CreatureAction.Walking)
        {
            mover.Action = CreatureAction.Ready;
            mover.ActionArg = 0;
            mover.Gait = GaitWalk;
            mover.PhaseClock = 0;
            seams.ReadyAnimation(sub);
            return;
        }
        if (mover.Action != CreatureAction.Ready || mover.AnimSeq is 230 or 231 or 232)
        {
            return;
        }
        if (seams.AnimationDone(mover.AnimSeq) && physics == 0)
        {
            return;
        }
        seams.ReadyAnimation(sub);
    }

    // orig: MonsterUpdateMON_ (monster.c);: a creature that can both walk and fly, then a runner's gait
    private void ChooseGait(int mon, int sub, Creature creature, Creature mover, CreatureType type, WalkFrame frame)
    {
        if ((type.KindFlags & 1) == 0 && (mover.AiFlags & CreatureFlags.Mount) == 0 && type.FlyChance != 0)
        {
            if (mover.Gait != GaitWalk || (mover.AiFlags & CreatureFlags.LostSight) == 0)
            {
                if (mover.Gait == GaitFly)
                {
                    var odds = creature.Target != -1 && type.CruiseHeight > creature.WalkDistance ? 0 : 20;
                    if (frame.CrushTick && random.Next(odds) == 0 && random.Next(100) >= type.FlyChance)
                    {
                        mover.Gait = GaitWalk;
                        Land(sub, mover);
                    }
                }
            }
            else
            {
                var odds = creature.Target != -1 && 2 * type.CruiseHeight < creature.WalkDistance ? 6 : 20;
                if (frame.CrushTick && random.Next(odds) == 0 && random.Next(100) < type.FlyChance)
                {
                    mover.Gait = GaitFly;
                    TakeOff(sub, mover);
                }
            }
            return;
        }
        if ((type.GaitFlags & 8) != 0)
        {
            ChooseRunning(sub, creature, mover, MustRunKind);
        }
    }

    private void ChooseRunning(int sub, Creature creature, Creature mover, int mustRunKind)
    {
        if (mover.Gait == GaitWalk)
        {
            if ((creature.Target != -1 && creature.WalkDistance > FarTarget) || (creature.Target == -1 && mover.Kind == mustRunKind))
            {
                mover.Gait = GaitRun;
                seams.Animate(sub, WalkAnimation.Run);
            }
        }
        else if (mover.Gait == GaitRun && ((creature.Target == -1 && mover.Kind != mustRunKind) || (creature.Target != -1 && creature.WalkDistance < NearTarget)))
        {
            mover.Gait = GaitWalk;
            seams.Animate(sub, WalkAnimation.Walk);
        }
    }

    // orig: MonsterUpdateMON_ (monster.c); the idle sound timer
    private void IdleSound(int mon, Creature creature, WalkVoice voice)
    {
        if (voice.Idle > 0)
        {
            return;
        }
        if ((creature.AiFlags & CreatureFlags.Untargetable) != 0 || (creature.Target != -1 && creature.WalkDistance < FarTarget))
        {
            seams.Sound(mon, 0);
        }
        voice.Idle = random.Next(10000) + 10000;
    }

    private bool CanStepAfterTurn(int sub, Creature mover, WorldObject body, Vec3 steer, Vec3 delta, int medium)
    {
        var turned = 1;
        if (X87.Abs(delta.X) > 1.0 || X87.Abs(delta.Z) > 1.0)
        {
            var heading = CreatureMotion.Heading(X87.Chop(body.CollisionBase.X), X87.Chop(body.CollisionBase.Z), X87.Chop(steer.X), X87.Chop(steer.Z));
            turned = seams.Turn(sub, heading);
        }
        if ((mover.AiFlags & CreatureFlags.Untargetable) != 0 || medium != 0)
        {
            turned = 1;
        }
        return turned >= 0;
    }

    // orig: MonsterUpdateMON_ (monster.c);: a flier without a target eases towards its cruising height
    private void CruiseHeight(int mon, int sub, Creature creature, Creature mover, int medium, WalkFrame frame)
    {
        if (medium != 1 || (creature.Target != -1 && (mover.AiFlags & CreatureFlags.BigFlier) == 0) || mover.Afflictions[Affliction.Paralyzed] != 0 || mover.Afflictions[Affliction.Asleep] != 0)
        {
            return;
        }
        int altitude = mover.Type is { CruiseHeight: > 0 } t ? t.CruiseHeight : DefaultCruise;
        var floor = seams.Ground.AdjustBase(mover.Position, altitude);
        if (!(mover.Position.Y < floor.Y))
        {
            return;
        }
        var y = (float)(mover.Position.Y + frame.FrameSeconds * RiseRate);
        var lowest = (float)(floor.Y - (double)(altitude / 2));
        if (y < lowest)
        {
            y = lowest;
        }
        else if (y > floor.Y)
        {
            y = floor.Y;
        }
        mover.Position = mover.Position with { Y = y };
    }

    /// <summary>The order walk: a member carrying out an order walks by the same rules at a fixed speed, and a flier keeps its hover band.</summary>
    // orig: MonsterUpdatePC_ (monster.c); the order walk to its world_move_; as the original behaves; tests: WorldMoveOracleTests
    public WalkMove UpdateOrdered(int mon, int sub, WalkFrame frame, int physics, ref int readyLook)
    {
        paths.Frame = frame;
        var creature = Slot(mon);
        var mover = Slot(sub);
        var body = Body(sub);
        var before = mover.Position;
        var medium = 0;
        if (creature.DeathState == 0)
        {
            if (mover.PathCost <= 0 && (creature.Afflictions[Affliction.Charmed] > 6 | (creature.Afflictions[Affliction.Insane] != 0 && random.Next(2) != 0)))
            {
                targets.Find(mon, false, TargetSearchRadius);
            }
            medium = Medium(mover);
            if (mover.Action > 1)
            {
                mover.SteerPoint = body.CollisionBase;
            }
            else if (mover.PathCost <= 0)
            {
                mover.PathCost = ThinkMs;
                paths.PathToTarget(sub, mon, creature.Target);
            }
            var steer = SteerHeight(mon, sub, creature, mover, medium);
            OrderedStep(mon, sub, creature, mover, body, steer, medium, frame, physics, ref readyLook);
            if (creature.LockedTarget != -1 && (mover.Action == CreatureAction.Walking || seams.FaceTarget(sub, creature.LockedTarget) >= 0))
            {
                creature.LockedTarget = -1;
            }
        }
        if (medium == 1)
        {
            Hover1(mover, body, frame, before, creature);
        }
        return new WalkMove(body, before, GroundRadius, (byte)((creature.AiFlags & CreatureFlags.RiderGone) != 0 ? 1 : 3));
    }

    // orig: MonsterUpdatePC_ (monster.c); the arrival, the state words and the fixed-speed step of the order walk
    private void OrderedStep(int mon, int sub, Creature creature, Creature mover, WorldObject body, Vec3 steer, int medium, WalkFrame frame, int physics, ref int readyLook)
    {
        var delta = VectorMath.Delta(body.CollisionBase, steer);
        var distance = (float)X87.Sqrt(VectorMath.Dot(delta, delta));
        if (!X87.BitsAbove(distance, Arrived))
        {
            if (frame.HereIsAuthority || (mover.AiFlags & CreatureFlags.FrameOnly) == 0)
            {
                if (mover.Action == CreatureAction.Walking)
                {
                    mover.PathCost = 0;
                }
                StopWalk(sub, mover, physics);
            }
            if (creature.Action == 0 && creature.AnimSeq == 0)
            {
                if (readyLook <= frame.FrameMs)
                {
                    readyLook = 1000 * (random.Next(LookSpreadSeconds) + LookMinSeconds);
                    seams.LookAround(mon);
                }
                else
                {
                    readyLook -= frame.FrameMs;
                }
            }
            return;
        }
        if (medium != 0)
        {
            mover.Flags2 |= MoveFlags2.Moved;
        }
        if (mover.Action == CreatureAction.Ready)
        {
            StartWalking(sub, mover);
        }
        if (mover.Action != CreatureAction.Walking)
        {
            return;
        }
        if (seams.AnimationDone(mover.AnimSeq) || physics != 0)
        {
            seams.Animate(sub, WalkAnimation.Walk);
        }
        ChooseMemberGait(sub, creature, mover);
        var turned = 1;
        if (X87.Abs(delta.X) > 1.0 || X87.Abs(delta.Z) > 1.0)
        {
            var heading = CreatureMotion.Heading(X87.Chop(body.CollisionBase.X), X87.Chop(body.CollisionBase.Z), X87.Chop(steer.X), X87.Chop(steer.Z));
            turned = seams.Turn(sub, heading);
        }
        if (medium != 0)
        {
            turned = 1;
        }
        if (turned < 0)
        {
            return;
        }
        var walkSpeed = mover.Gait == GaitRun ? 256 : 128;
        var whole = X87.Chop(distance);
        var stepLength = (float)(frame.FrameMs * walkSpeed / (double)frame.UpdateFrequency);
        var chopped = X87.Chop(stepLength);
        if (chopped <= whole && whole > 32)
        {
            var towards = VectorMath.Delta(body.CollisionBase, mover.SteerPoint);
            var step = VectorMath.Scale(VectorMath.Normalized(towards), chopped);
            mover.Position = VectorMath.Sum(mover.Position, step);
            var cutY = X87.Chop(X87.Abs((double)step.Y));
            if (step.Y < 0f && X87.Abs((double)step.X) < cutY && X87.Abs((double)step.Z) < cutY)
            {
                mover.Flags |= MoveFlags.Straight;
            }
        }
        else
        {
            mover.PathCost = 0;
            mover.Position = mover.Position with { X = mover.SteerPoint.X, Z = mover.SteerPoint.Z };
        }
        if (frame.Ramping)
        {
            var taken = chopped < whole ? chopped : whole;
            if ((double)taken > creature.MoveBudget)
            {
                var budget = X87.Chop(creature.MoveBudget);
                seams.AdvanceJumpClock(mon);
                creature.MoveBudget = (float)((double)budget + creature.MoveBudget);
            }
        }
    }

    // orig: MonsterUpdatePC_ (monster.c); gait 0 walks, 4 runs: beyond 6000 from the target it runs, within 2000 walks
    private void ChooseMemberGait(int sub, Creature creature, Creature mover)
    {
        if (mover.Gait == GaitWalk)
        {
            if (creature.Target != -1 && creature.WalkDistance > FarTarget)
            {
                mover.Gait = GaitRun;
                seams.Animate(sub, WalkAnimation.Run);
            }
        }
        else if (mover.Gait == GaitRun && (creature.Target == -1 || creature.WalkDistance < NearTarget))
        {
            mover.Gait = GaitWalk;
            seams.Animate(sub, WalkAnimation.Walk);
        }
    }

    // orig: MonsterUpdatePC_ (monster.c); the hover band: below 1536 over the ground and above it less 768
    private void Hover1(Creature mover, WorldObject body, WalkFrame frame, Vec3 before, Creature creature)
    {
        var floor = seams.Ground.AdjustBase(mover.Position, Hover);
        if ((creature.Target == -1 || (mover.AiFlags & CreatureFlags.BigFlier) != 0) && mover.Afflictions[Affliction.Paralyzed] == 0 && mover.Afflictions[Affliction.Asleep] == 0 && mover.Position.Y < floor.Y)
        {
            var y = (float)(mover.Position.Y + frame.FrameSeconds * RiseRate);
            if (y < (float)(floor.Y - 768.0))
            {
                y = (float)(floor.Y - 768.0);
            }
            else if (y > floor.Y)
            {
                y = floor.Y;
            }
            mover.Position = mover.Position with { Y = y };
        }
        var ceiling = floor.Y + (double)Hover;
        if (mover.Position.Y > ceiling)
        {
            if (before.Y > ceiling + CeilingMargin)
            {
                var y = (float)(mover.Position.Y - frame.FrameSeconds * SinkRate);
                mover.Position = mover.Position with { Y = y < ceiling ? (float)ceiling : y };
            }
            else
            {
                mover.Position = mover.Position with { Y = (float)(ceiling - 1.0) };
            }
        }
    }
}

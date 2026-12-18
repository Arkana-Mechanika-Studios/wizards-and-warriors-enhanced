using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Creatures;
using MoveFlags = WW.Core.Physics.MoveFlags;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>
/// Where the steered member wants to go: the frame's turn and step (<see cref="SteeringVectors"/>) become its heading, its view's pitch and the wanted place it
/// hands to the move; after the move, what it achieved, the fall rule, and the fight ramp's movement budget or the walk towards a random encounter. Arithmetic
/// as float-policy.md decides: in double, in the original's order, rounded where the original stores; every comparison as the original branches on NaN.
/// </summary>
// orig: D6ProcessMoveIO_ (d6spoke.c), MoveInTheWorld_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
public sealed class PartySteering(ObjectWorld world, Party party, PartyMotion state, BodyInertia body, IPartySeams seams)
{
    /// <summary>The rules the game plays with: the Fixed rules' view stops short of vertical and the ground's walk follows the heading (switch V-pitch).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    private const byte MountAnimal = 0x02;
    private const byte Ship = 0x40;
    private const int Unset = -1;
    private const int FallingFlag = unchecked((int)0x80000000);
    private const float RunFactor = 2f;
    // orig: MoveInTheWorld_ (monster.c); the float 1.2 (0x3F99999A) pushed for trait 24
    private const float FleetFactor = 1.2f;
    private const float MoveRadius = 768f;
    private const byte WalkMode = 3;
    private const int BlockedBit = 0x08;
    // orig: MoveInTheWorld_ (monster.c); the doubles (1536)
    private const float HoverCeiling = 1536f;
    private const double HoverSoftBand = 512.0;
    private const double BelowCeiling = -1.0;
    private const double HoverPushSpeed = 1024.0;
    private const int FallStartHeight = 0x200;
    private const int FallScreamHeight = 0x800;
    private const int FallScreamLand = 0x400;
    private const int FallHurtHeight = 0x800;
    private const int SplashSound = 0x32;
    private const int ScreamSound = 0x2A3;
    private const int ThudIndoors = 0x2AE;
    // orig: UpdatePCCamRot_ (monster.c); the pitch limit 290: the float bits 0x43910000 going up, the float going down
    private const float PitchLimit = 290f;

    /// <summary>The pitch the Fixed rules stop the view at (switch V-pitch): 248 steps, about 87 degrees, short of straight up or down (256).</summary>
    // new: switch V-pitch (Fixed); the original's 290 goes past vertical and turns the view over
    public const float FixedPitchLimit = 248f;
    // orig: MaxMoveJumpClock_ (d6spoke.c); the floats (16)
    private const float BudgetScale = 16f;
    private const float BudgetDouble = 2f;
    private const float PhaseScale = 0.0001f;
    private const float JumpClockMs = 2000f;
    private const double GetWet = 0.75;
    private const float BelowFeet = -32f;
    private const int InWater = -3;
    private const int InSecondLiquid = -5;
    private const int OpenLeaf = -1;
    private const byte HoverCopy = 0x02;

    /// <summary>One frame's move of the steered member, with the fight ramp's budget or the walk towards a random encounter.</summary>
    // orig: D6ProcessMoveIO_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the budget is cut to an integer before MaxMoveJumpClock_ refills it, then added to the refilled budget
    public void ProcessMoveInput(int member, SteeringVectors v, PartyFrame frame)
    {
        var c = CreatureOf(member);
        if (c.Action == CreatureAction.Waiting || c.DeathState != 0)
        {
            v.Step = default;
        }
        if (frame.Ramping)
        {
            if (X87.Above(VectorMath.Magnitude(v.Step), c.MoveBudget))
            {
                var whole = X87.Chop(c.MoveBudget);
                MaxMoveJumpClock(member, true, frame);
                c.MoveBudget = (float)((double)whole + c.MoveBudget);
            }
            var made = MoveInTheWorld(member, v, frame);
            c.MoveBudget = (float)((double)c.MoveBudget - made);
            if (X87.Above(0.0, c.MoveBudget))
            {
                c.MoveBudget = 0f;
            }
            return;
        }
        state.MoveAccum = (float)((double)MoveInTheWorld(member, v, frame) + state.MoveAccum);
        if (X87.Below(frame.EncounterDistance, state.MoveAccum))
        {
            state.MoveAccum = 0f;
            seams.RandomEncounter(member);
        }
    }

    /// <summary>The fight ramp's jump: every party member's budget refilled to 32 times its walking speed, the steered player's members flagged, the clock set.</summary>
    // orig: MaxMoveJumpClock_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    public void MaxMoveJumpClock(int who, bool flag, PartyFrame frame)
    {
        var player = CreatureOf(who).Player;
        foreach (var slot in world.Party)
        {
            var m = CreatureOf(slot);
            m.MoveBudget = (float)((double)m.WalkSpeed * BudgetScale * BudgetDouble);
            if (flag && m.Player == player)
            {
                m.AiFlags |= CreatureFlags.JumpClock;
            }
        }
        state.AutoJumpClock = X87.Chop((double)frame.PhaseMultiplier * PhaseScale * JumpClockMs);
    }

    /// <summary>
    /// The steered member's move: its turn, its step into the world, the wanted place, the move, and the fall rule. <paramref name="v"/>'s step is turned
    /// into the world in place, as the original does. Returns the length of the step made, falling left out.
    /// </summary>
    // orig: MoveInTheWorld_ (monster.c); its rules as the original behaves (the sound and the animation parts are seams); tests: WorldMoveOracleTests
    public float MoveInTheWorld(int member, SteeringVectors v, PartyFrame frame)
    {
        var pm = CreatureOf(member);
        pm.Flags2 &= ~MoveFlags2.Moved;
        var rider = pm.Riding;
        if (rider != Unset && CreatureOf(rider).DeathState == DeathStates.Mount)
        {
            // a member on a seated vehicle only looks around
            UpdateCameraRotation(member, v.Turn);
            v.Turn = v.Turn with { X = 0f, Z = 0f };
            pm.Angles = VectorMath.Sum(pm.Angles, v.Turn);
            CreatureMotion.UpdateMatrix(pm);
            return 0f;
        }
        if (state.OrderType[member] != 0)
        {
            // any input cancels the order the member follows
            if (AnyBits(v.Step) || AnyBits(v.Turn))
            {
                ClearOrders(member);
            }
            return 0f;
        }
        Array.Clear(pm.PathState);
        var host = member;
        var h = pm;
        var animal = false;
        var ship = false;
        if (rider != Unset)
        {
            host = rider;
            h = CreatureOf(rider);
            if (h.Type is { } type)
            {
                animal = (type.KindFlags & MountAnimal) != 0 && h.DeathState != DeathStates.Mount;
                ship = (type.KindFlags & Ship) != 0;
            }
            h.Flags2 &= ~MoveFlags2.Moved;
            Array.Clear(h.PathState);
        }
        var hostBody = world.CreatureObjects[host];
        Turn(member, host, pm, h, hostBody, v);
        var old = h.Position;
        var (physics, changed) = SensePhysics(h, hostBody);
        if (changed)
        {
            state.PanelDirty[member] = true;
        }
        var running = Step(member, h, hostBody, v, frame, physics);
        var hover = HoverMode(h.Flags);
        if (hover != 0 && X87.BelowOrEqual(1.0, X87.Abs(v.Step.Y) + X87.Abs(v.Step.X) + X87.Abs(v.Step.Z)))
        {
            h.Flags2 |= MoveFlags2.Moved;
        }
        h.Angles = h.Angles with { Z = 0f, X = 0f };
        if (hover == 1)
        {
            HoldUnderCeiling(h, old, frame);
        }
        h.LastStep = VectorMath.Delta(old, h.Position);
        var request = new MoveRequest { OldPosition = old, Object = hostBody, Radius = MoveRadius, Mode = WalkMode };
        seams.Move(request);
        seams.AfterMove(member, host);
        body.DoBob = (request.WallHit & BlockedBit) == 0 ? 1 : 0;
        var moved = VectorMath.Delta(old, h.Position);
        var movedY = moved.Y;
        if (member < PartyMotion.Members)
        {
            state.DeltaMove[member] = moved;
        }
        if (hover == 1 || X87.Above(0.0, moved.Y))
        {
            moved = moved with { Y = 0f };
        }
        var length = (float)VectorMath.Magnitude(moved);
        var flat = (float)VectorMath.Magnitude(moved with { Y = 0f });
        var area = seams.AreaAt(h.Position);
        var ground = seams.Ground.AdjustBase(h.Position, 0f);
        var water = WaterBelow(ground, out var waterY);
        seams.MovementSound(new MovementSoundFacts(member, host, water, waterY, area, length, flat, running, animal, ship, pm.Position.Y, HeadDepth(pm, h)));
        Fall(member, h, hostBody, hover, movedY, ground.Y, water, waterY, area);
        Gait(h, host, length, running, changed);
        return length;
    }

    /// <summary>
    /// The steered body's action after its move: a step of 8 or more walks it (from standing it starts walking; a walker in a ready stance, or whose medium
    /// changed, starts its walk again), and it runs or walks as the run key says; a shorter step stops a walker and keeps the stander in its ready stance.
    /// </summary>
    // orig: MoveInTheWorld_ (monster.c); as the original behaves
    // orig: MoveInTheWorld_ (monster.c); the step's threshold, the float 8.0; its swimming roll
    // C: the camera's behaviour (scam_SetBehavior_ with 0, on a step) is the view's, not ported here; the swimming roll after it writes only _PCSwimRot, which
    // C: only the swim tilt (SetMonsterGraphObject_, BreathUnderwater_, under _g_SwimRot_ENABLE: 0 in the image, never written) and the network's messages read:
    // C: it is left out
    private void Gait(Creature h, int host, float length, bool running, bool mediumChanged)
    {
        const float StepThreshold = 8f;
        const short Walk = 0, Run = 4;
        // C: fcomp then jb: a step below 8, or none (NaN), stops
        if (!(length >= StepThreshold))
        {
            if (h.Action == CreatureAction.Walking)
            {
                h.Action = CreatureAction.Ready;
                h.ActionArg = 0;
                h.Gait = Walk;
                h.PhaseClock = 0;
                seams.Animations.PlayAnimation(host, seams.Animations.ReadyAnimation(host, 0), -1, -1, -1);
            }
            if (h.Action == CreatureAction.Ready && (seams.Animations.ReadyAnimation(host, 0) != h.AnimSeq || mediumChanged))
            {
                seams.Animations.PlayAnimation(host, seams.Animations.ReadyAnimation(host, 0), -1, -1, -1);
            }
            return;
        }
        if (h.Action == CreatureAction.Ready)
        {
            h.Action = CreatureAction.Walking;
            h.ActionArg = 1;
            h.PhaseClock = 0;
            h.Gait = Walk;
            seams.Animations.PlayAnimation(host, seams.Animations.WalkSequence(host), -1, -1, -1);
        }
        if (h.Action == CreatureAction.Walking && (AnimationChoices.IsReadyStance(h.AnimSeq) || mediumChanged))
        {
            h.ActionArg = 1;
            h.Gait = Walk;
            seams.Animations.PlayAnimation(host, seams.Animations.WalkSequence(host), -1, -1, -1);
        }
        if (h.Gait == Walk)
        {
            if (running)
            {
                h.Gait = Run;
                seams.Animations.PlayAnimation(host, seams.Animations.RunSequence(host), -1, -1, -1);
            }
        }
        else if (h.Gait == Run && !running)
        {
            h.Gait = Walk;
            seams.Animations.PlayAnimation(host, seams.Animations.WalkSequence(host), -1, -1, -1);
        }
    }

    // orig: MoveInTheWorld_ (monster.c); the turn, as the original behaves
    // C: a member takes its view's pitch and roll (a turning body none), others add the turn's; the turn then keeps only its heading
    private void Turn(int member, int host, Creature pm, Creature h, WorldObject hostBody, SteeringVectors v)
    {
        if (member < PartyMotion.Members)
        {
            UpdateCameraRotation(member, v.Turn);
            var view = state.CameraRotation[member];
            h.Angles = hostBody.Turning is not null ? h.Angles with { X = 0f, Z = 0f } : h.Angles with { X = view.X, Z = view.Z };
        }
        else
        {
            h.Angles = hostBody.Turning is not null
                ? h.Angles with { X = 0f, Z = 0f }
                : h.Angles with { X = (float)((double)v.Turn.X + h.Angles.X), Z = (float)((double)v.Turn.Z + h.Angles.Z) };
        }
        v.Turn = v.Turn with { Z = 0f, X = 0f };
        if (AnyBits(v.Step) || v.Turn.Y != 0f)
        {
            pm.LockedTarget = Unset;
        }
        if (pm.LockedTarget != Unset && (h.Action == CreatureAction.Walking || FaceTarget(host, pm.LockedTarget) >= 0))
        {
            pm.LockedTarget = Unset;
        }
        if (hostBody.Turning is not null)
        {
            seams.SteerShip(host, (float)((double)h.Angles.Y + v.Turn.Y));
            return;
        }
        h.Angles = VectorMath.Sum(h.Angles, v.Turn);
        CreatureMotion.UpdateMatrix(h);
    }

    // orig: MoveInTheWorld_ (monster.c); the step, as the original behaves
    // C: the run doubles the step only out of water, and not while a jump lifts the creature on levels 0, 3 and 11
    private bool Step(int member, Creature h, WorldObject hostBody, SteeringVectors v, PartyFrame frame, int physics)
    {
        var running = false;
        if (frame.Run)
        {
            running = !((frame.Spoke is 0 or 3 or 11) && (hostBody.State & PhysicsState.Jumping) != 0) && physics == 0;
            if (running)
            {
                v.Step = VectorMath.Scale(v.Step, RunFactor);
            }
        }
        if (HasTrait(member, (int)Trait.MercurysHeel))
        {
            v.Step = VectorMath.Scale(v.Step, FleetFactor);
        }
        v.Step = VectorMath.Rotate(v.Step, StepTurn(h, physics));
        h.Position = VectorMath.Sum(h.Position, v.Step);
        if (X87.Above(0.0, v.Step.Y))
        {
            // a mainly downward step: x and z each less than y, compared with the unrounded |y|
            var down = X87.Abs(v.Step.Y);
            if (X87.Below(X87.Abs(v.Step.X), down) && X87.Below(X87.Abs(v.Step.Z), down))
            {
                h.Flags |= MoveFlags.Straight;
            }
        }
        return running;
    }

    /// <summary>A pitch held within the Fixed rules' limit, <see cref="FixedPitchLimit"/> each way.</summary>
    // new: switch V-pitch
    public static float WithinFixedLimit(float pitch) => pitch > FixedPitchLimit ? FixedPitchLimit : pitch < -FixedPitchLimit ? -FixedPitchLimit : pitch;

    // the turn a step takes into the world: the creature's whole orientation (its heading, roll and the view's pitch), as the original; with switch V-pitch
    // (Fixed) a step on the ground (out of water, not hovering or levitating) takes the heading only, so the view's tilt neither slows nor turns it
    // new: switch V-pitch
    // orig: MoveInTheWorld_ (monster.c); the step turned by the orientation
    private Mat3 StepTurn(Creature h, int physics) =>
        GameRules.IsOn(RuleSets.RuleSwitches.ViewStopsShortOfVertical) && physics == 0 && (h.Flags & (MoveFlags.Hover | MoveFlags.Levitate | MoveFlags.InWater)) == 0
            ? TrigTables.Game.TurnY(Mat3.Identity, X87.Chop(h.Angles.Y))
            : h.Orientation;

    // orig: MoveInTheWorld_ (monster.c); the hover ceiling, as the original behaves
    // C: a flier more than 1536 over the floor is put just under it when it was close, or pressed down 1024 units a second and never below it
    private void HoldUnderCeiling(Creature h, Vec3 old, PartyFrame frame)
    {
        var floor = seams.Ground.AdjustBase(h.Position, HoverCeiling);
        var ceiling = (double)floor.Y + HoverCeiling;
        if (!X87.Above(h.Position.Y, ceiling))
        {
            return;
        }
        if (!X87.Above(old.Y, ceiling + HoverSoftBand))
        {
            h.Position = h.Position with { Y = (float)(ceiling + BelowCeiling) };
            return;
        }
        h.Position = h.Position with { Y = (float)((double)h.Position.Y - frame.Clock.Seconds * HoverPushSpeed) };
        var again = (double)floor.Y + HoverCeiling;
        if (X87.Below(h.Position.Y, again))
        {
            h.Position = h.Position with { Y = (float)again };
        }
    }

    // orig: MoveInTheWorld_ (monster.c); the swim test: the member's top over the host's water surface, cut to whole units
    private static int HeadDepth(Creature pm, Creature h) => X87.Chop((double)pm.Position.Y + pm.Height - h.WaterY);

    // orig: MoveInTheWorld_ (monster.c); the fall rule, as the original behaves
    // C: drops are measured in whole units cut with __CHP; a fall starts more than 512 over the floor (over water: 512 or more to the surface)
    private void Fall(int member, Creature h, WorldObject hostBody, int hover, float movedY, float groundY, int water, float waterY, int area)
    {
        if (hover != 0 || (h.Flags & MoveFlags.InWater) != 0)
        {
            if ((h.Flags & MoveFlags.InWater) != 0 && (h.AiFlags & FallingFlag) != 0)
            {
                seams.FallSound(SplashSound, 4, Unset, h.Position);
            }
            h.FallStart = 0;
            state.ScreamFlag = 0;
            h.AiFlags &= ~FallingFlag;
        }
        if ((h.AiFlags & FallingFlag) != 0)
        {
            Land(member, h, hostBody, area);
            return;
        }
        state.ScreamFlag = 0;
        if (hover != 0 || !X87.AboveOrEqual(0.0, movedY) || !X87.Below(0.0, hostBody.FallTime) || (hostBody.State & PhysicsState.OnGround) != 0)
        {
            return;
        }
        var drop = AtLeastZero(X87.Chop((double)h.Position.Y - groundY));
        if (drop <= FallStartHeight)
        {
            h.FallStart = 0;
            return;
        }
        if (water != 0)
        {
            var toWater = AtLeastZero(X87.Chop((double)h.Position.Y - waterY));
            if (toWater < FallStartHeight)
            {
                h.FallStart = 0;
                return;
            }
            StartFall(h, toWater > FallScreamHeight);
            return;
        }
        StartFall(h, drop >= FallScreamHeight);
    }

    private void StartFall(Creature h, bool scream)
    {
        h.FallStart = X87.Chop(h.Position.Y);
        h.AiFlags |= FallingFlag;
        if (scream)
        {
            state.ScreamFlag = 1;
        }
    }

    // orig: MoveInTheWorld_ (monster.c); a falling creature, as the original behaves
    // C: levitating or on a ladder the fall starts again where it is; the thud and the damage come when it stands on the ground
    private void Land(int member, Creature h, WorldObject hostBody, int area)
    {
        if ((((int)h.Flags | ((int)h.Flags2 << 8)) & 0x1040) != 0)
        {
            h.FallStart = X87.Chop(h.Position.Y);
        }
        var drop = AtLeastZero(h.FallStart - X87.Chop(h.Position.Y));
        if (drop >= FallScreamLand && state.ScreamFlag != 0)
        {
            seams.FallSound(ScreamSound, 1, member, null);
            state.ScreamFlag = 0;
        }
        if ((hostBody.State & PhysicsState.OnGround) == 0)
        {
            return;
        }
        h.AiFlags &= ~FallingFlag;
        state.ScreamFlag = 0;
        if (drop >= FallStartHeight)
        {
            seams.FallSound(ThudIndoors + (area == Unset ? 1 : 0), 4, Unset, h.Position);
            if (drop >= FallHurtHeight)
            {
                seams.FallDamage(member, drop, area);
            }
        }
        h.FallStart = 0;
    }

    /// <summary>A member's view turned by the frame's turn: the pitch and roll added, the pitch kept within 290 steps (the Fixed rules: 248, switch V-pitch).</summary>
    // orig: UpdatePCCamRot_ (monster.c); as the original behaves, its comparisons as the original behaves; tests: WorldMoveOracleTests
    // C: going up the limit is an integer test of the float's bits; going down a float test that a NaN also passes
    public void UpdateCameraRotation(int member, Vec3 turn)
    {
        var view = state.CameraRotation[member];
        view = view with { X = (float)((double)turn.X + view.X), Z = (float)((double)turn.Z + view.Z) };
        if (GameRules.IsOn(RuleSets.RuleSwitches.ViewStopsShortOfVertical))
        {
            // new: switch V-pitch (Fixed): both ends held every time, a view a Classic save left past the limit too
            state.CameraRotation[member] = view with { X = WithinFixedLimit(view.X) };
            return;
        }
        if (X87.Below(0.0, turn.X))
        {
            if (X87.BitsAbove(view.X, PitchLimit))
            {
                view = view with { X = PitchLimit };
            }
        }
        else if (X87.Below(view.X, -PitchLimit))
        {
            view = view with { X = -PitchLimit };
        }
        state.CameraRotation[member] = view;
    }

    /// <summary>The water and swimming bits of a creature (0x10 in water, 8 head under) from its interior's leaf or the outdoor water; whether the head's bit changed.</summary>
    // orig: GetPhysicsFlags_ (monster.c); WaterSense; tests: WorldMoveOracleTests
    public (int Flags, bool Changed) SensePhysics(Creature m, WorldObject body) => new Creatures.WaterSense(seams).Sense(m, body);

    /// <summary>1 when there is water under a point (the outdoor water or an interior's), 2 for the second liquid; its surface.</summary>
    // orig: IsWaterBelow_ (monster.c); tests: WorldMoveOracleTests
    // C: the surface stays as the caller set it when an interior holds no liquid there
    public int WaterBelow(Vec3 point, out float surface)
    {
        surface = 0f;
        var area = seams.AreaAt(point);
        if (area == Unset)
        {
            return seams.IsUnderTerrainWater(point, out surface) ? 1 : 0;
        }
        var contents = seams.LeafContents(area, point);
        if (contents is InWater or InSecondLiquid)
        {
            surface = (float)seams.BspWaterY(point);
            return contents == InWater ? 1 : 2;
        }
        return 0;
    }

    /// <summary>A creature turns towards another one; 0 when there is none to face.</summary>
    // orig: FaceMyTarget_ (monster.c); tests: WorldMoveOracleTests
    // C: the heading is taken between the two collision bases, cut to integers
    public int FaceTarget(int slot, int target)
    {
        if (target == slot || target == Unset || !world.CreatureObjects.TryGetValue(target, out var them) || them.Creature is not { } t
            || t.InUse == 0 || (t.AiFlags & CreatureFlags.Gone) != 0)
        {
            return 0;
        }
        var me = world.CreatureObjects[slot].CollisionBase;
        var heading = CreatureMotion.Heading(X87.Chop(me.X), X87.Chop(me.Z), X87.Chop(them.CollisionBase.X), X87.Chop(them.CollisionBase.Z));
        return seams.TurnTowards(slot, heading);
    }

    /// <summary>Whether a living party member has a trait; slot 6 is let through as the original does.</summary>
    // orig: OKHasTrait_ (pcskill.c); as the original behaves; tests: WorldMoveOracleTests
    public bool HasTrait(int slot, int trait)
    {
        if (slot is < 0 or > PartyMotion.Members || !world.CreatureObjects.TryGetValue(slot, out var o) || o.Creature is not { } c || c.InUse == 0 || c.DeathState != 0)
        {
            return false;
        }
        // DIVERGENCE(undefined-memory): slot 6 reads the record after the party's six; here it has no traits
        return slot < Party.Size && party[slot] is { } member && member.HasTrait((Trait)trait);
    }

    /// <summary>A member's order is dropped and the network told.</summary>
    // orig: ClearPCOrders_ (pcorders.c); as the original behaves, the path for one member; tests: WorldMoveOracleTests
    public void ClearOrders(int member)
    {
        state.ClearOrder(member);
        seams.OrdersCleared(member);
    }

    private static int AtLeastZero(int v) => v < 0 ? 0 : v;

    private Creature CreatureOf(int slot) => world.CreatureObjects[slot].Creature!;

    // the movement mode: 0 walking, 1 flying, 2 head under water, 3 both
    private static int HoverMode(MoveFlags f) => ((f & MoveFlags.Hover) != 0 ? 1 : 0) | ((f & MoveFlags.HeadUnder) != 0 ? 2 : 0);

    // C: the original tests each component's bits without the sign (test 0x7FFFFFFF): a minus zero is no input, a NaN is
    private static bool AnyBits(Vec3 v) => v.X != 0f || v.Y != 0f || v.Z != 0f;
}

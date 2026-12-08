using WW.Core.Collision;
using MoveFlags = WW.Core.Physics.MoveFlags;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>
/// The steered member's body: each walking direction gathers inertia while its key is held (one step per 60 ms, at most 9) and loses it when let go (twice as fast
/// while the opposite key is held); the view bobs while walking and leans into a sideways step. Each frame it adds its share of the step and turn to the
/// <see cref="SteeringVectors"/> the next frame's move consumes, and starts a jump. Arithmetic in double, in the original's order, rounded where it stores.
/// </summary>
// orig: ViewCam_Walking_ (body.c)
// as the original behaves, with Body_Forward_ .. Body_Down_, Body_Bob_, Body_Jump_, GraphObj2Mon_ and Body_IncrementNum_ inlined; tests: WorldMoveOracleTests
public sealed class BodyInertia
{
    private const int MaxStep = 9;
    private const int StepMs = 60;
    private const int BobStepMs = 30;
    private const int BobSteps = 16;
    private const int BobSettle = 10;
    private const int BobRiseFrom = 5;
    private const int BobFallFrom = 6;
    private const float JumpLift = 2048f;
    private const double LookRate = 16.0;
    private const double StepRate = 128.0;
    private const double LeanRate = 0.75;
    private const byte TurningOnBoat = 0x02;

    // orig: _g_inertia_table (body.c)
    private static readonly IReadOnlyList<float> Inertia = [0.0f, 0.1f, 0.2f, 0.25f, 0.4f, 0.6f, 0.8f, 0.9f, 0.95f, 1.0f];
    // orig: _g_lean_table (body.c)
    /// <summary>How far the view leans at each inertia step of a sideways move.</summary>
    public static readonly IReadOnlyList<float> Lean = [0.0f, 1.0f, 2.0f, 3.0f, 4.0f, 5.0f, 6.0f, 7.0f, 8.0f, 9.0f];
    // orig: _g_bob_table (body.c)
    /// <summary>How high the view stands at each of the bob's 16 steps.</summary>
    public static readonly IReadOnlyList<float> BobHeight = [0.0f, 1.0f, 2.0f, 3.5f, 5.0f, 6.5f, 7.0f, 6.0f, 4.0f, 2.0f, 0.0f, -2.0f, -4.0f, -3.0f, -2.0f, -1.0f];

    /// <summary><c>g_it_forward</c>: the forward inertia step, 0 to 9.</summary>
    public int Forward;
    /// <summary><c>g_it_back</c>.</summary>
    public int Back;
    /// <summary><c>g_it_right</c>.</summary>
    public int Right;
    /// <summary><c>g_it_left</c>.</summary>
    public int Left;
    /// <summary><c>g_it_up</c>: gathered as the others, read by nothing in the chain.</summary>
    public int Up;
    /// <summary><c>g_it_down</c>.</summary>
    public int Down;
    /// <summary><c>g_it_bob</c>: the bob step, 0 to 15.</summary>
    public int Bob;
    /// <summary><c>body_ms_count</c>: milliseconds towards the next inertia step.</summary>
    public int BodyMs;
    /// <summary><c>bob_ms_count</c>: milliseconds towards the next bob step.</summary>
    public int BobMs;
    /// <summary><c>vc_dobob</c>: the last move ended on its feet (written by the move); the view bobs only then.</summary>
    public int DoBob;

    /// <summary>Takes another body's state: body.c's globals live on across a level's load (the walk's world is a new object after the town).</summary>
    // new: the walk makes a new world where the original keeps its globals; nothing of the load writes them
    public void CopyFrom(BodyInertia other)
    {
        (Forward, Back, Right, Left, Up, Down) = (other.Forward, other.Back, other.Right, other.Left, other.Up, other.Down);
        (Bob, BodyMs, BobMs, DoBob) = (other.Bob, other.BodyMs, other.BobMs, other.DoBob);
    }

    /// <summary>One frame of the body of <paramref name="body"/>, the steered member's object; nothing happens for an object that is not a creature.</summary>
    // orig: ViewCam_Walking_ (body.c); tests: WorldMoveOracleTests
    // C: Camera_UpdateMatrix_ follows (the camera, not ported); MountedOnBoat_ keeps a member on a boat from stepping back or sideways
    public void Walk(WorldObject body, MovementKeys keys, FrameClock clock, SteeringVectors vectors, ObjectWorld world)
    {
        if (body.Creature is not { } creature)
        {
            return;
        }
        var onBoat = CreatureMotion.MountedOnBoat(creature, world);
        var wading = (creature.Flags & MoveFlags.HeadUnder) != 0 && (body.State & PhysicsState.AtWall) == 0;
        if (((creature.Flags & MoveFlags.Hover) != 0 || wading) && keys.Jump && (creature.Flags & MoveFlags.Impulse) == 0)
        {
            // C: the impulse is scaled to its speed, lifted, measured and made a direction again
            var push = VectorMath.Scale(creature.ImpulseDirection, creature.ImpulseSpeed);
            push = push with { Y = (float)((double)push.Y + JumpLift) };
            creature.ImpulseSpeed = (float)VectorMath.Magnitude(push);
            creature.ImpulseDirection = VectorMath.Normalized(push);
            creature.Flags |= MoveFlags.Impulse;
        }
        BodyMs += clock.Milliseconds;
        var steps = BodyMs / StepMs;
        BodyMs -= steps * StepMs;
        BobMs += clock.Milliseconds;
        var bobSteps = BobMs / BobStepMs;
        BobMs -= bobSteps * BobStepMs;
        Forward = Gather(Forward, keys.Forward, keys.Back, steps);
        Back = Gather(Back, keys.Back, keys.Forward, steps);
        Right = Gather(Right, keys.MoveRight, keys.MoveLeft, steps);
        Left = Gather(Left, keys.MoveLeft, keys.MoveRight, steps);
        Down = Gather(Down, keys.Down, keys.Up, steps);
        BobOnce(keys, bobSteps);
        Up = Gather(Up, keys.Up, keys.Down, steps);
        if (keys.Jump)
        {
            body.State |= PhysicsState.JumpWish;
        }
        Turn(keys, clock, vectors, onBoat);
    }

    // orig: Body_Forward_ (body.c); the same rule as Body_Backward_, Body_Right_, Body_Left_, Body_Up_, Body_Down_
    private static int Gather(int step, bool held, bool opposite, int steps)
    {
        if (opposite)
        {
            return step - 2 * steps < 0 ? 0 : step - 2 * steps;
        }
        if (held)
        {
            return step + steps > MaxStep ? MaxStep : step + steps;
        }
        return step - steps < 0 ? 0 : step - steps;
    }

    // orig: Body_Bob_ (body.c)
    // C: with the bob switch off it settles to 10 from 6..9, runs on to 0 from 11..15, falls to 0 from 0..5
    private void BobOnce(MovementKeys keys, int steps)
    {
        if (DoBob != 0)
        {
            if (keys.Walks)
            {
                Bob = (Bob + steps) % BobSteps;
            }
        }
        else if (Bob != 0 || DoBob != BobSettle)
        {
            if (Bob > BobRiseFrom && Bob < BobSettle)
            {
                Bob = Bob + steps > BobSettle ? BobSettle : Bob + steps;
            }
            else if (Bob > BobSettle)
            {
                Bob += steps;
                if (Bob >= BobSteps)
                {
                    Bob = 0;
                }
            }
            else if (Bob < BobFallFrom)
            {
                Bob = Bob - steps < 0 ? 0 : Bob - steps;
            }
        }
    }

    // orig: ViewCam_Walking_ (body.c); its second half, as the original behaves
    private void Turn(MovementKeys keys, FrameClock clock, SteeringVectors v, bool onBoat)
    {
        v.ViewRoll = 0f;
        var turn = v.Turn;
        if (keys.LookLeft) { turn = turn with { Y = (float)((double)turn.Y - clock.Throttle * LookRate) }; }
        if (keys.LookRight) { turn = turn with { Y = (float)((double)clock.Throttle * LookRate + turn.Y) }; }
        if (keys.LookUp) { turn = turn with { X = (float)((double)turn.X - clock.Throttle * LookRate) }; }
        if (keys.LookDown) { turn = turn with { X = (float)((double)clock.Throttle * LookRate + turn.X) }; }
        v.Turn = turn;
        v.MouseAdjust = turn;
        var step = v.Step;
        step = step with { Z = (float)(Inertia[Forward] * StepRate * clock.Throttle + step.Z) };
        if (!onBoat)
        {
            step = step with { Z = (float)(step.Z - Inertia[Back] * StepRate * clock.Throttle) };
            step = step with { X = (float)(step.X - Inertia[Left] * StepRate * clock.Throttle) };
            v.ViewRoll = (float)(v.ViewRoll - Lean[Left] * LeanRate);
            step = step with { X = (float)(Inertia[Right] * StepRate * clock.Throttle + step.X) };
            v.ViewRoll = (float)(Lean[Right] * LeanRate + v.ViewRoll);
        }
        v.Step = step;
    }
}

using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The effects that stay on the ground and work on what is near: the fire wall (fifteen fires across the caster's way), the fire drop, the swarm (which flies to
/// its victim and stings around it) and the pixie (which circles its victim).
/// </summary>
// new: the animate halves of spelleff.c, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersN
public sealed class FieldEffects(EffectTable effects, CreatureTable creatures, ObjectWorld world, EffectSteering steering, GameRandom random, TrigTables trig,
    IEffectSeams seams)
{
    private const int EmitterMove = 1, EmitterStop = 4;

    // orig: FireWall_Animate_, FireDrop_Animate_, Swarm_Animate_, Pixie_Animate_ (spelleff.c); their emitters'
    // arguments (jp_CreateEmitter_'s): the fires last until their effect stops them (a wall's piece scaled by its height)
    private static readonly Particles.EmitterStart FireEmitter = new(0x18, 0, Flags: Particles.EmitterFlags.Endless),
        DropEmitter = new(0x14, 0, Flags: Particles.EmitterFlags.Endless), SwarmEmitter = new(6, 0x55, 0x56, 0x57), PixieEmitter = new(2);
    private const float GroundLift = 196f;

    // orig: FireWall_Animate_ (spelleff.c); its turn a quarter turn back its step between
    // the fire wall: its first piece 2,048 + 32 units off, the next ones on alternating sides
    // orig: FireWall_Animate_ (spelleff.c); its spell's strength 30
    // pieces its height curve between 0.2 and 1
    private const int WallReach = 0x800, WallSide = 32, WallPieces = 16;
    private const double QuarterTurnBack = -1.570795, CurveScale = 0.636620310097753, CurveTop = 1.1;
    private const float PieceStep = 0.19634938f, LowestFire = 0.2f, WallStrength = 30f, DropStrength = 15f, SwarmStrength = 1f;

    /// <summary>
    /// The fire wall: on its first frame it takes a free group and sets fifteen fires on the ground across its direction; every frame after, each fire works its
    /// spell around it (the machine with the rules). When its time runs out, its fires go out and it ends.
    /// </summary>
    // orig: FireWall_Animate_ (spelleff.c); as the original behaves
    // C: a wall that runs out on its first frame without a free group sets its fires in the group it just emptied
    public void FireWall(Effect e, bool authority)
    {
        FireWallGroup? group = null;
        e.Length = (float)(e.Length - (double)effects.FrameSeconds);
        if (X87.Above(0.0, e.Length))
        {
            if (e.Aux0 != -1)
            {
                group = effects.FireWalls[e.Aux0];
                for (var i = 0; i < group.Count; i++)
                {
                    seams.UpdateEmitter(group.Emitters[i], EmitterStop, default, default);
                }
                group.Count = 0;
            }
            e.State = EffectState.Destroy;
        }
        if (e.Frame != 0)
        {
            if (e.Aux0 == -1)
            {
                return;
            }
            var lit = effects.FireWalls[e.Aux0];
            for (var i = 0; i < lit.Count; i++)
            {
                if (e.Spell != -1)
                {
                    steering.RadialSpell(e.Owner, e.Spell, lit.Places[i], WallStrength, authority);
                }
            }
            return;
        }
        for (var g = 0; g < FireWallGroup.Groups; g++)
        {
            if (effects.FireWalls[g].Count == 0)
            {
                e.Aux0 = g;
                group = effects.FireWalls[g];
                break;
            }
        }
        if (group is null)
        {
            return;
        }
        SetFires(e, group);
        e.Frame = 1;
    }

    // orig: FireWall_Animate_ (spelleff.c); the fires: fcos and fsin of the turn, the curve's square of an unrounded and a rounded value
    private void SetFires(Effect e, FireWallGroup group)
    {
        var angle = (float)(EffectSteering.RadianHeading(e.Direction) + QuarterTurnBack);
        var side = WallSide;
        for (var piece = 1; piece < WallPieces; piece++)
        {
            double reach = side + WallReach;
            var offset = new Vec3((float)(X87.Cos(angle) * reach), 0f, (float)(X87.Sin(angle) * reach));
            var at = seams.Ground.AdjustBase(VectorMath.Sum(e.Position, offset), GroundLift);
            var curve = (piece * (double)PieceStep + QuarterTurnBack) * CurveScale;
            var height = (float)(CurveTop - curve * (float)curve);
            if (X87.BitsAbove(height, 1f))
            {
                height = 1f;
            }
            if (X87.BitsBelow(height, LowestFire))
            {
                height = LowestFire;
            }
            var fire = seams.Emit(FireEmitter with { Scale = height }, at);
            group.Emitters[group.Count] = fire;
            group.Places[group.Count] = at;
            angle = (float)((double)angle + PieceStep);
            group.Count++;
            side = -side;
        }
    }

    /// <summary>The fire drop: on its first frame it sets its fire on the ground; after, it works its spell around its place until its time runs out.</summary>
    // orig: FireDrop_Animate_ (spelleff.c); as the original behaves
    // C: a drop whose time runs out still works its spell that frame
    public void FireDrop(Effect e, bool authority)
    {
        e.Length = (float)(e.Length - (double)effects.FrameSeconds);
        if (!X87.Below(0.0, e.Length) && e.Phase != 0)
        {
            seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
            e.Aux0 = 0;
            e.State = EffectState.Destroy;
        }
        if (e.Phase == 0)
        {
            var at = seams.Ground.AdjustBase(e.Position, GroundLift);
            e.Aux0 = seams.Emit(DropEmitter, at);
            e.Phase = 1;
        }
        else if (e.Spell != -1)
        {
            steering.RadialSpell(e.Owner, e.Spell, e.Position, DropStrength, authority);
        }
    }

    /// <summary>
    /// The swarm flies from its graphic object at its victim (homing with no cone), stinging around it from its last second; on a hit, or when its travel would
    /// pass its length, it settles for four seconds on its victim (if the victim is within its reach plus 513 units) and stings around it, then ends.
    /// </summary>
    // orig: Swarm_Animate_ (spelleff.c); as the original behaves
    public void Swarm(Effect e, bool authority)
    {
        if (e.Phase == 0)
        {
            e.Word44 -= effects.FrameMs;
            var stinging = e.Word44 < SwarmStingMs;
            var step = effects.FrameMs * 0.001 * e.Speed;
            e.Travel = (float)(step + e.Travel);
            EffectSteering.Step(e);
            steering.TrackFromBody(e, 0f);
            if (e.Aux0 == 0)
            {
                e.Aux0 = seams.Emit(SwarmEmitter, e.Position);
            }
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            if (steering.MoveHit(e) != 0)
            {
                Settle(e);
            }
            if (!X87.AboveOrEqual(e.Length, effects.FrameMs * 0.001 * e.Speed + e.Travel))
            {
                e.Word44 = SwarmSettleMs;
                e.Phase = 1;
            }
            if (stinging && e.Spell != -1)
            {
                steering.RadialSpell(e.Owner, e.Spell, e.Position, SwarmStrength, authority);
            }
            return;
        }
        if (e.Phase != 1)
        {
            return;
        }
        if (e.Target >= 0 && creatures[e.Target].InUse != 0)
        {
            var c = creatures[e.Target];
            var y = X87.LoadStore(c.Position.Y);
            e.Position = new Vec3(X87.LoadStore(c.Position.X), (float)(c.Height * Creature.ChestShare + y), X87.LoadStore(c.Position.Z));
        }
        if (effects.FrameMs < e.Word44)
        {
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            e.Word44 -= effects.FrameMs;
            if (e.Spell != -1)
            {
                steering.RadialSpell(e.Owner, e.Spell, e.Position, SwarmStrength, authority);
            }
            return;
        }
        seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
        e.Aux0 = 0;
        e.Spell = -1;
        e.State = EffectState.Destroy;
    }

    private const int SwarmStingMs = 1000, SwarmSettleMs = 4000, SwarmMargin = 0x201;

    // orig: Swarm_Animate_ (spelleff.c); a hit: the victim is kept only within its model's reach (chopped) plus 513 units of the swarm, at its chest
    private void Settle(Effect e)
    {
        var t = e.Target;
        if (t >= 0 && creatures[t].InUse != 0)
        {
            var c = creatures[t];
            var reach = X87.Chop(world.CreatureObjects[t].ModelRadius);
            var chest = c.Position with { Y = (float)(c.Height * Creature.ChestShare + c.Position.Y) };
            var limit = (float)(reach + SwarmMargin);
            if (X87.Above(VectorMath.Magnitude(VectorMath.Delta(e.Position, chest)), limit))
            {
                e.Target = -1;
            }
        }
        else
        {
            e.Target = -1;
        }
        e.Word44 = SwarmSettleMs;
        e.Phase = 1;
    }

    /// <summary>
    /// The pixie circles its victim's head (at least 2,048 units up, cut by the level): it starts at a random point 256 units off, then turns 500 parts of 1,024
    /// a second around; after a second its spell lands (the machine with the rules); after ten seconds, or when its victim is gone, it ends.
    /// </summary>
    // orig: Pixie_Animate_ (spelleff.c); as the original behaves: Random_(1023) for the start, gSin and gCos, then fsin and fcos of the turn
    // C: the circle's turn starts at the random step itself; the height's floor is tested on the float's bits
    public void Pixie(Effect e, bool authority)
    {
        if (e.Target < 0 || creatures[e.Target].InUse == 0)
        {
            End(e);
            return;
        }
        var c = creatures[e.Target];
        var height = X87.BitsBelow(c.Height, PixieHeight) ? PixieHeight : c.Height;
        var top = c.Position with { Y = (float)((double)c.Position.Y + height) };
        seams.LevelHit(c.Position, ref top);
        if (e.Phase == 0)
        {
            var start = random.Next(PixieSteps);
            e.Size = start;
            var offset = VectorMath.Scale(new Vec3(trig.Sine(start), 0f, trig.Cosine(start)), PixieRadius);
            e.Position = VectorMath.Sum(offset, top);
            e.Aux0 = seams.Emit(PixieEmitter, e.Position);
            e.Phase = 1;
        }
        var turned = (float)(effects.FrameSeconds * (double)PixieSpeed + e.Size);
        var whole = X87.Chop(X87.Floor(effects.FrameSeconds * (double)PixieSpeed + e.Size));
        var fraction = (float)(turned - (double)whole);
        var exact = (whole & 0x3FF) + (double)fraction;
        e.Size = (float)exact;
        var x = (float)X87.Sin(exact * TwoPi * StepToTurn);
        var z = (float)X87.Cos(e.Size * TwoPi * StepToTurn);
        e.Position = VectorMath.Sum(VectorMath.Scale(new Vec3(x, 0f, z), PixieRadius), top);
        seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, e.Direction);
        e.Length = (float)((double)effects.FrameSeconds + e.Length);
        if (authority && !X87.BitsBelow(e.Length, 1f) && e.Spell != -1)
        {
            seams.LandSpell(e.Spell, e.Owner, e.Target, e.Position);
            e.Spell = -1;
        }
        if (X87.BitsAbove(e.Length, PixieTime))
        {
            End(e);
        }
    }

    // orig: Pixie_Animate_ (spelleff.c)
    // the pixie's lowest circle, its radius, its speed in parts of 1,024 a second, its turn and its life
    private const float PixieHeight = 2048f, PixieRadius = 256f, PixieSpeed = 500f, PixieTime = 10f;
    private const int PixieSteps = 0x3FF;
    private const double TwoPi = 6.28, StepToTurn = 0.0009765625;

    // orig: Pixie_Animate_ (spelleff.c); its end: the emitter stops
    private void End(Effect e)
    {
        seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
        e.Aux0 = 0;
        e.State = EffectState.Destroy;
    }

    // orig: Vortex_Animate_ (spelleff.c); its constants: it lives 10 s, strikes after 0.75 s, fades in over its first 2 s
    // and out over its last 2 in 8 levels; its swing turns 512 steps a second and reaches 400 units; its model runs 60 frames a second; its top emitter is 320 up
    private const float VortexLife = 10f, VortexStrikesAfter = 0.75f, VortexFade = 2f, VortexFrameRate = 60f, VortexTopRise = 320f, VortexStrength = 1f;
    private const double FadeShare = 0.5, FadeLevels = 8.0, SwingStepsPerSecond = 512.0, SwingReach = 400.0, MsToSeconds = 0.001;
    private const int EmitterFade = 0x10;

    // orig: Vortex_Animate_ (spelleff.c); its two jp_CreateEmitter_ arguments
    private static readonly Particles.EmitterStart VortexEmitter = new(7, 0x4D, 0x49, 0x38, Particles.EmitterFlags.Endless),
        VortexTopEmitter = new(0x19, 1, Flags: Particles.EmitterFlags.Endless);

    // orig: Vortex_Animate_ (spelleff.c); its collide_seg2world_ call: from the vortex's place straight down to -327,670 (0xC89FFEC0)
    private const float FarBelow = -327670f;

    /// <summary>
    /// The vortex: it wanders along the ground, swinging from side to side of its way, speeding up near creatures (<c>EFX_ModifyVelocity_</c>), homing from its
    /// graphic object, bouncing off the level (and taking a new victim when it does); from 0.75 s it works its spell around it every frame. It fades in and
    /// out, and ends after 10 s.
    /// </summary>
    // orig: Vortex_Animate_ (spelleff.c); as the original behaves
    // C: the swing of the last frame comes off the place before the age is tested, and the heading is flattened and normalized first, even on the last frame
    // C: the ages are tested on their bits (signed compares); a NaN age past 2 s runs the fade-out branch
    // C: the top emitter starts at the vortex's place: the raised copy is made but not passed (the original keeps it in a dead local)
    public void Vortex(Effect e, bool authority)
    {
        var body = e.Body!;
        var previous = e.Position;
        var target = e.Target;
        var bodyOffset = VectorMath.Delta(e.Position, body.Position);
        e.Position = VectorMath.Delta(e.VortexSwing, e.Position);
        e.Direction = VectorMath.Normalized(e.Direction with { Y = 0f });
        if (X87.BitsAbove(e.VortexAge, VortexLife))
        {
            if (e.Aux0 != 0)
            {
                seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
                seams.UpdateEmitter(e.Extra, EmitterStop, default, default);
                e.Aux0 = 0;
                e.Extra = 0;
            }
            e.State = EffectState.Destroy;
            e.Spell = -1;
            return;
        }
        e.VortexAge = (float)((double)effects.FrameSeconds + e.VortexAge);
        var striking = X87.BitsAbove(e.VortexAge, VortexStrikesAfter);
        seams.SeeThrough(body, VortexFadeLevel(e));
        Swing(e);
        steering.Accelerate(e);
        e.Travel = (float)(effects.FrameMs * MsToSeconds * e.Speed + e.Travel);
        EffectSteering.Step(e);
        steering.TrackFromBody(e, 0f);
        e.Direction = VectorMath.Normalized(e.Direction with { Y = 0f });
        MoveVortexEmitters(e);
        TurnVortexModel(e, body);
        if (striking && e.Spell != -1)
        {
            steering.RadialSpell(e.Owner, e.Spell, e.Position, VortexStrength, authority);
        }
        if (steering.BounceHit(e, previous) != 0 && target == e.Target)
        {
            e.Target = steering.NewTarget(e);
        }
        e.Position = seams.Settle(e.Position, e.Position with { Y = FarBelow });
        body.Position = VectorMath.Sum(bodyOffset, e.Position);
    }

    // orig: Vortex_Animate_ (spelleff.c); the fade: in over the first 2 s, out over the last 2 (its emitter told to fade too), clear between
    private int VortexFadeLevel(Effect e)
    {
        if (X87.BitsBelow(e.VortexAge, VortexFade))
        {
            return X87.Chop((1.0 - e.VortexAge * FadeShare) * FadeLevels);
        }
        var left = VortexLife - (double)e.VortexAge;
        if (!X87.Below(left, VortexFade))
        {
            return 0;
        }
        seams.UpdateEmitter(e.Aux0, EmitterFade, default, default);
        return X87.Chop((1.0 - left * FadeShare) * FadeLevels);
    }

    // orig: Vortex_Animate_ (spelleff.c); the swing: across the heading, by the sine of the size (which grows 512 a second) times 400
    // C: the size's floor is a double's (floor_), its sine the game's table (masked to 1,024 steps); the reach is rounded to a float when pushed
    private void Swing(Effect e)
    {
        e.Size = (float)(effects.FrameSeconds * SwingStepsPerSecond + e.Size);
        var across = new Vec3(e.Direction.Z, 0f, -e.Direction.X);
        var reach = (float)(trig.Sine(X87.Chop(X87.Floor(e.Size))) * SwingReach);
        e.VortexSwing = VectorMath.Scale(across, reach);
        e.Position = VectorMath.Sum(e.VortexSwing, e.Position);
    }

    // orig: Vortex_Animate_ (spelleff.c); its two emitters, made on the first frame, moved after (the top one 320 up)
    private void MoveVortexEmitters(Effect e)
    {
        if (e.Aux0 == 0)
        {
            e.Aux0 = seams.Emit(VortexEmitter, e.Position);
            e.Extra = seams.Emit(VortexTopEmitter, e.Position);
            return;
        }
        var at = e.Position;
        seams.UpdateEmitter(e.Aux0, EmitterMove, at, at);
        var top = at with { Y = (float)((double)at.Y + VortexTopRise) };
        seams.UpdateEmitter(e.Extra, EmitterMove, top, top);
    }

    // orig: Vortex_Animate_ (spelleff.c)
    // the model's frames: 60 a second, the whole ones taken from the scale; past the model's second range's last frame, back to its first
    // C: the floor is taken of the unrounded sum, the scale keeps the sum rounded to a float
    private void TurnVortexModel(Effect e, WorldObject body)
    {
        var sum = effects.FrameSeconds * (double)VortexFrameRate + e.Scale;
        e.Scale = (float)sum;
        var frames = X87.Chop(X87.Floor(sum));
        if (frames == 0)
        {
            return;
        }
        body.Frame += frames;
        var (first, last) = seams.ModelFrames(EffectModelKind.Vortex, second: true);
        if (last < body.Frame)
        {
            body.Frame = first;
        }
        e.Scale = (float)((double)e.Scale - frames);
    }
}

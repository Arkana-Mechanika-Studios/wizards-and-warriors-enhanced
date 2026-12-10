using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.SpellAnimation;

/// <summary>
/// How a spell effect comes into the world: a spell landing starts its effect from the caster at the victim's chest; the effect is told to the network and made
/// where the local player is in the level; an effect record takes a free slot, its kind's animate and draw halves, its speed, its models, and its caster's
/// place. Also the explosions that a missile or a death leaves.
/// </summary>
// orig: StartSpellEFX_ (combat.c), NetMsg_EFX_, ProcMsgEFX_ (network.c), EFX_Init_ (particle.c)
// orig: Effect_Create_ (spelleff.c)
// orig: SpellEff_CreateExplosion_ (spelleff.c); as the original behaves; tests: WW.FunctionTests AiAdaptersK
public sealed class EffectMaking(EffectTable effects, EffectFrame frame, CreatureTable creatures, ObjectWorld world, IEffectMakingSeams seams)
{
    /// <summary>The rules the game plays with: switches 1.1.17a, 1.1.17b and 1.1.17c (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>The attach point an effect starts from when the caller names none (<c>EFX_Init_</c>'s sixth argument).</summary>
    public const int NoAttach = -1;

    // every effect reaches 14,336 units (g_MaxDistanceInitArray holds that for every kind)
    internal const float Reach = 14336f;

    // a caster's effect starts at least 512 units out; with no caster, 768 up and 512 out
    private const float NearestStart = 512f, NoCasterRise = 768f;

    /// <summary>A spell landing starts its effect: from the caster's place (the victim's if the caster is out of play) to the victim's chest.</summary>
    // orig: StartSpellEFX_ (combat.c); as the original behaves. VecBaseToDestDirMat_ (deep6.c): C# (MissileGeometry.Facing), the facing told
    public void Start(int caster, int target, int kind)
    {
        var from = creatures[caster].InUse != 0 ? world.CreatureObjects[caster].CollisionBase : creatures[target].Position;
        var t = creatures[target];
        var to = t.Position with { Y = (float)(t.Height * Creature.ChestShare + t.Position.Y) };
        Tell(kind, from, Missiles.MissileGeometry.Facing(from, to), to, caster, target, -1, 0);
    }

    /// <summary>An effect is told with the facing its particle trail takes: made here when the local player is in the level, and sent to the other players.</summary>
    // orig: NetMsg_EFX_, ProcMsgEFX_ (network.c); as the original behaves: the message is applied here first, then sent; the facing is its +0x20
    // C: the target point's height goes through the message by fld and fstp, the rest as words
    public void Tell(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags, int attach = NoAttach)
    {
        to = to with { Z = X87.LoadStore(to.Z) };
        if (seams.LocalPlayerHere())
        {
            Make(kind, from, to, owner, target, spell, flags, attach, facing);
        }
        seams.TellOthers(kind, from, facing, to, owner, target, spell, flags);
    }

    /// <summary>
    /// An effect of a kind starts: an effect record in a free slot (its owner, target and spell set, its caster's place kept), or one of the other kinds through
    /// its seam (a particle trail along <paramref name="facing"/>'s third row). The slot, or -1.
    /// </summary>
    // orig: EFX_Init_ (particle.c); as the original behaves, its effect-record branches (the jump table); kinds 19, 28 and 71 make nothing
    // the facing is EFX_Init_'s ecx; only the trails read it, and only NetMsg_EFX_'s callers make trails
    public int Make(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, short flags, int attach = NoAttach, Mat3 facing = default)
    {
        switch (kind)
        {
            case 2 or 22 or 70:
                return Beam(kind, from, to, owner, target, spell, flags, LightningSpeed, lightning: true);
            case 9:
                return Beam(kind, from, to, owner, target, spell, flags, ZapSpeed, lightning: false);
            case 43:
                return Record(kind, from, to, owner, target, spell, flags, e => e.Extra = seams.CreateBubbles(to));
            case 46:
                seams.ChainLightning(from, to, owner, target, spell, flags);
                return -1;
            case 47:
                return Record(kind, from, to, owner, target, spell, flags, e =>
                {
                    e.Extra = seams.CreatePlasma(PlasmaKind.Smoke, PlasmaRise, PlasmaSpread, PlasmaMs);
                    e.Flags |= EffectFlags.DrawnLast;
                });
            case 19 or 28 or 71 or < 0 or > 96:
                return -1;
            default:
                if (!IsRecord(kind))
                {
                    return seams.StartOther(kind, from, facing, to, owner, target, spell, flags, attach);
                }
                return Record(kind, from, to, owner, target, spell, flags, e => KeepCasterPlace(e, owner, from));
        }
    }

    // orig: EFX_Init_ (particle.c); the kinds of its common effect branch (L_0047DF5C)
    private static bool IsRecord(int kind) => kind is 6 or 7 or (>= 10 and <= 18) or 20 or 21 or 23 or 26 or 27 or (>= 29 and <= 38) or (>= 40 and <= 42) or 44 or 45
        or (>= 48 and <= 50) or (>= 52 and <= 60) or (>= 64 and <= 66) or 72 or 76 or (>= 78 and <= 81) or (>= 83 and <= 95);

    // orig: EFX_Init_ (particle.c); its CreatePlasmaBitmap_ call for kind 47: smoke, a rise of 2,048, a spread of 10, 4,000 ms
    private const float PlasmaRise = 2048f;
    private const int PlasmaSpread = 10, PlasmaMs = 4000;

    // the speeds lightning and the zap take whatever their kind (g_VelocityInitArray's entries 2 and 9)
    private const float LightningSpeed = 3072f, ZapSpeed = 4096f;

    // orig: EFX_Init_ (particle.c); the common branch: a free slot, the record, its owner, target and spell
    private int Record(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, short flags, Action<Effect> then)
    {
        var slot = frame.FreeSlot();
        if (slot == -1)
        {
            return -1;
        }
        var e = Create(kind, from, to, Speed(kind), Reach, flags);
        effects[slot] = e;
        e.Owner = owner;
        e.Target = target;
        e.Spell = spell;
        then(e);
        return slot;
    }

    // orig: EFX_Init_ (particle.c); the lightning (kinds 2, 22, 70) and zap (9) branches: a beam cut at its reach keeps no target
    // BUG: lightning clears the mark of the particle trail whose number is the effect's slot
    private int Beam(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, short flags, float speed, bool lightning)
    {
        if (kind == 70)
        {
            seams.Burst(1, to);
        }
        var slot = frame.FreeSlot();
        if (slot == -1)
        {
            return -1;
        }
        var e = Create(lightning ? kind : 9, from, to, speed, Reach, flags);
        effects[slot] = e;
        e.Owner = owner;
        if (e.Target != -1)
        {
            e.Target = target;
        }
        e.Spell = spell;
        KeepCasterPlace(e, owner, from);
        if (lightning && !GameRules.IsOn(RuleSets.RuleSwitches.LightningKeepsTrails))
        {
            // the slot's number names an effect, not a trail: Fixed (1.1.17c) leaves the trails' marks alone, since a lightning has no trail of its own
            seams.ClearTrailMark(slot);
        }
        else
        {
            e.State = EffectState.Alive;
        }
        return slot;
    }

    // orig: EFX_Init_ (particle.c); the effect's height over its caster and its distance from it (at least 512), or 768 and 512 without a caster
    // C: the distance's floor is tested on its bits; its square sum is z first, then x
    private void KeepCasterPlace(Effect e, int owner, Vec3 from)
    {
        if (owner < 0)
        {
            e.OwnerRise = NoCasterRise;
            e.OwnerDistance = NearestStart;
            return;
        }
        var o = creatures[owner].Position;
        e.OwnerRise = (float)((double)from.Y - o.Y);
        var dz = (double)from.Z - o.Z;
        var dx = (double)from.X - o.X;
        e.OwnerDistance = (float)X87.Sqrt(dz * dz + dx * dx);
        if (X87.BitsBelow(e.OwnerDistance, NearestStart))
        {
            e.OwnerDistance = NearestStart;
        }
    }

    // orig: _g_VelocityInitArray (spelleff.c); each kind's speed, read from the EXE (kind 28 has none)
    internal static float Speed(int kind) => kind switch
    {
        2 => 3072f,
        28 => 0f,
        3 or 5 or 15 or 44 or (>= 52 and <= 60) => 1024f,
        0 or 4 or 11 or 20 or >= 61 => 2048f,
        _ => 4096f,
    };

    /// <summary>
    /// A new effect record: at <paramref name="from"/>, heading for <paramref name="to"/> (its length kept), with its kind's animate and draw halves and set-up;
    /// then the common tail: its words +0x3C, +0x40 at -1, +0x44 at 2,000, no caster rise, a distance of 768 and its launch heading.
    /// </summary>
    // orig: Effect_Create_ (spelleff.c); as the original behaves. eax kind, edx from, ebx to; speed, reach and flags on the stack
    // C: the length is the x87's square root of x, y then z squared, rounded once; the heading is each part times one over the rounded length
    public Effect Create(int kind, Vec3 from, Vec3 to, float speed, float reach, short flags)
    {
        var d = VectorMath.Delta(from, to);
        var length = (float)X87.Sqrt((double)d.X * d.X + (double)d.Y * d.Y + (double)d.Z * d.Z);
        var inverse = 1.0 / length;
        var e = new Effect
        {
            Position = from,
            Direction = new Vec3((float)(d.X * inverse), (float)(d.Y * inverse), (float)(d.Z * inverse)),
            Scale = 1f,
            Target = -2,
            Speed = speed,
            Kind = kind,
            Length = length,
            Range = reach,
            Flags = (ushort)flags,
        };
        SetUp(e, kind, from, to, length, reach);
        if (e.Body is { } body)
        {
            body.Light = unchecked((sbyte)0xE1);
        }
        e.Word44 = 2000;
        e.Word3C = -1;
        e.Word40 = -1;
        e.OwnerRise = 0f;
        e.OwnerDistance = 768f;
        e.LaunchDirection = new Vec3(X87.LoadStore(e.Direction.X), X87.LoadStore(e.Direction.Y), X87.LoadStore(e.Direction.Z));
        e.Aux[3] = 0;
        e.Aux[2] = 0;
        e.Aux[1] = 0;
        return e;
    }

    // orig: Effect_Create_ (spelleff.c)
    // the timers the kinds start with: the circle of fire, the magic shield, the twisted master, the flame drop
    private const float CircleOfFireTime = 30f, MagicShieldTime = 60f, TwistedMasterTime = 300f, FlameDropTime = 15f;

    // orig: Effect_Create_ (spelleff.c); its switch by kind (the jump table): halves, places, models and timers
    private void SetUp(Effect e, int kind, Vec3 from, Vec3 to, float length, float reach)
    {
        switch (kind)
        {
            case 2 or 22 or 70:
                Halves(e, EffectAnimation.Lightning, EffectDrawing.LightningDraw);
                CutBeam(e, length, reach);
                break;
            case 9:
                Halves(e, EffectAnimation.Zap, EffectDrawing.ZapDraw);
                CutBeam(e, length, reach);
                break;
            case 45:
                // BUG: the light beam is cut at its reach and its travel is then set back to its full length; Fixed (1.1.17a) keeps the cut
                Halves(e, EffectAnimation.LightBeam, EffectDrawing.LightBeamDraw);
                CutBeam(e, length, reach, GameRules.IsOn(RuleSets.RuleSwitches.LightBeamKeepsReach));
                break;
            case 6:
                Halves(e, EffectAnimation.MagicMissile, EffectDrawing.MMissileDraw);
                break;
            case 7:
                Halves(e, EffectAnimation.Burn, EffectDrawing.BurnDraw);
                e.Body = Body(EffectModelKind.BurnHoop, from, from, to, setFrame: false);
                seams.RestartBurnHoop();
                break;
            case 10:
                Halves(e, EffectAnimation.Fist, EffectDrawing.FistDraw);
                e.Body = Body(EffectModelKind.Fist, from, from, to);
                e.Size = 1024f;
                break;
            case 11:
                Halves(e, EffectAnimation.Skull, EffectDrawing.SkullDraw);
                e.Body = Body(EffectModelKind.Skull, from, from, to);
                break;
            case 12:
                Halves(e, EffectAnimation.Sphere, EffectDrawing.CSphereDraw);
                e.Body = Body(EffectModelKind.Disc, (@from with { Z = X87.LoadStore(@from.Z) }), from, to, lightsFully: true);
                e.Scale = 0.1f;
                break;
            case 13:
                Halves(e, EffectAnimation.Sparkball, EffectDrawing.SparkballDraw);
                break;
            case 14:
                Halves(e, EffectAnimation.Spikeball, EffectDrawing.SpikeballDraw);
                e.Size = 768f;
                break;
            case 15 or (>= 52 and <= 59):
                Halves(e, EffectAnimation.Cylinder, EffectDrawing.PCylinderDraw);
                e.Model = Model(EffectModelKind.Cylinder, CylinderSet(kind), 128f, from, from, to, EffectModelKind.Cylinder);
                e.Scale = 0.3f;
                break;
            case 16:
                Halves(e, EffectAnimation.Eyeball, EffectDrawing.EyeballDraw);
                e.Body = Body(EffectModelKind.Eye, from, from, to);
                break;
            case 17 or 18:
                Halves(e, EffectAnimation.Light, EffectDrawing.LightDraw);
                break;
            case 19:
                Halves(e, EffectAnimation.Butterflies, EffectDrawing.ButflowDraw);
                e.Body = Body(EffectModelKind.Eye, from, from, to);
                break;
            case 20:
                Halves(e, EffectAnimation.Vortex, EffectDrawing.VortexDraw);
                e.Body = Body(EffectModelKind.Vortex, from, from, to);
                seams.SeeThrough(e.Body, 8);
                e.Extra = 0;
                e.Scale = 0f;
                e.Size = 0f;
                e.Length = e.Speed;
                break;
            case 21 or 81:
                Halves(e, EffectAnimation.Vomit, EffectDrawing.VomitDraw);
                break;
            case 23:
                Halves(e, EffectAnimation.Scream, EffectDrawing.BreathFree);
                e.Length = 0f;
                break;
            case 26:
                Halves(e, EffectAnimation.Flare, EffectDrawing.FlareDraw);
                e.Travel = length;
                break;
            case 27:
                Halves(e, EffectAnimation.Dispel, EffectDrawing.DispellDraw);
                e.Extra = 0;
                e.Position = to;
                break;
            case 29 or 30 or 31 or 34 or 35 or 42:
                Halves(e, EffectAnimation.Blood, EffectDrawing.BloodDraw);
                e.Travel = length;
                e.Position = to;
                break;
            case 32:
                Halves(e, EffectAnimation.Nuke, EffectDrawing.NukeDraw);
                e.Body = Body(EffectModelKind.BurnHoop, from, from, to);
                break;
            case 33:
                Halves(e, EffectAnimation.Portal, EffectDrawing.PortalDraw);
                e.Length = 0f;
                e.Position = to;
                break;
            case 36:
                AtTarget(e, EffectAnimation.EarthExplosion, EffectDrawing.ERExplosionDraw, to);
                break;
            case 37:
                AtTarget(e, EffectAnimation.FlameExplosion, EffectDrawing.FLExplosionDraw, to);
                break;
            case 38:
                AtTarget(e, EffectAnimation.FireballExplosion, EffectDrawing.FBExplosionDraw, to);
                break;
            case 40:
                AtTarget(e, EffectAnimation.Idle, EffectDrawing.FireWallFree, to);
                e.Travel = length;
                break;
            case 41:
                AtTarget(e, EffectAnimation.FireWall, EffectDrawing.BloodFree, to);
                e.Length = CircleOfFireTime;
                e.Aux0 = -1;
                break;
            case 43:
                AtTarget(e, EffectAnimation.Bubbles, EffectDrawing.BubblesDraw, to);
                break;
            case 44:
                Halves(e, EffectAnimation.BlessCross, EffectDrawing.BlessCrossDraw);
                e.Model = Model(EffectModelKind.BlessCross, 0x2D, 256f, to, from, to, EffectModelKind.BlessCross);
                e.Extra = 0;
                e.Scale = 0.1f;
                break;
            case 47:
                AtTarget(e, EffectAnimation.Plasma, EffectDrawing.PlasmaDraw, to);
                break;
            case 48:
                // BUG: the collapse's model starts at the cylinder model's first frame; Fixed (1.1.17b) at its own
                Halves(e, EffectAnimation.Collapse, EffectDrawing.PCollapseDraw);
                e.Model = Model(EffectModelKind.Collapse, 0x2D, 512f, to, from, to, GameRules.IsOn(RuleSets.RuleSwitches.CollapseFirstFrame) ? EffectModelKind.Collapse : EffectModelKind.Cylinder);
                e.Scale = 1f;
                e.Size = 0.1f;
                e.Extra = 0;
                break;
            case 49:
                Halves(e, EffectAnimation.Circle, EffectDrawing.BCircleDraw);
                e.Model = Model(EffectModelKind.Circle, 0x32, 128f, to, from, to, EffectModelKind.Circle);
                break;
            case 50:
                // the undoing starts at the circle's last frame and runs back
                Halves(e, EffectAnimation.Uncircle, EffectDrawing.BCircleDraw);
                e.Model = Model(EffectModelKind.Circle, 0x32, 128f, to, from, to, EffectModelKind.Circle, lastFrame: true);
                break;
            case 60:
                AtTarget(e, EffectAnimation.StarExplosion, EffectDrawing.StarExplosionDraw, to);
                break;
            case 64:
                AtTarget(e, EffectAnimation.RockStormExplosion, EffectDrawing.RockStormExpDraw, to);
                break;
            case 65:
                AtTarget(e, EffectAnimation.IceStormExplosion, EffectDrawing.IceStormExpDraw, to);
                break;
            case 66:
                AtTarget(e, EffectAnimation.MagicShield, EffectDrawing.MagicShieldDraw, to);
                e.Length = MagicShieldTime;
                break;
            case 72:
                AtTarget(e, EffectAnimation.TwistedMaster, EffectDrawing.TMasterDraw, to with { Z = X87.LoadStore(to.Z) });
                e.Length = TwistedMasterTime;
                e.Scale = -1f;
                break;
            case 76 or 83:
                AtTarget(e, EffectAnimation.BloodBathExplosion, EffectDrawing.BloodBathExpDraw, to);
                break;
            case 78:
                AtTarget(e, EffectAnimation.Pixie, EffectDrawing.PixieDraw, to with { Z = X87.LoadStore(to.Z) });
                e.Length = 0f;
                e.Scale = -1f;
                break;
            case 79 or 80:
                Halves(e, EffectAnimation.ExplodingModel, EffectDrawing.ExplodingModelDraw);
                e.Body = Body(kind == 80 ? EffectModelKind.Crate : EffectModelKind.Barrel, to, from, to, upright: true);
                e.Length = 0f;
                break;
            case 84:
                AtTarget(e, EffectAnimation.Blind, EffectDrawing.BlindDraw, to);
                e.Extra = 0;
                e.Position = e.Position with { Y = (float)((double)to.Y + BlindRise) };
                break;
            case >= 85 and <= 88:
                Halves(e, EffectAnimation.ParticleCloud, EffectDrawing.ParticleCloudDraw);
                e.Extra = 0;
                e.Size = 1f;
                break;
            case >= 89 and <= 92:
                Halves(e, EffectAnimation.GasBall, EffectDrawing.GasBallDraw);
                e.Extra = 0;
                e.Size = 0.5f;
                break;
            case 93:
                Halves(e, EffectAnimation.Swarm, EffectDrawing.GazeFree);
                break;
            case 94:
                AtTarget(e, EffectAnimation.Freeze, EffectDrawing.FreezeDraw, to with { Z = X87.LoadStore(to.Z) });
                e.Length = 0f;
                break;
            case 95:
                AtTarget(e, EffectAnimation.FireDrop, EffectDrawing.FireDropDraw, to);
                e.Length = FlameDropTime;
                break;
        }
    }

    // orig: Effect_Create_ (spelleff.c); the blinding flash stands 768 units over its target point
    private const double BlindRise = 768.0;

    private static void Halves(Effect e, EffectAnimation animation, EffectDrawing drawing) => (e.Animation, e.Drawing) = (animation, drawing);

    // orig: Effect_Create_ (spelleff.c); the kinds that stand at their target point
    private static void AtTarget(Effect e, EffectAnimation animation, EffectDrawing drawing, Vec3 at)
    {
        Halves(e, animation, drawing);
        e.Position = at;
    }

    // orig: Effect_Create_ (spelleff.c); a beam reaches its target, or its reach without a target
    private static void CutBeam(Effect e, float length, float reach, bool keepsCut = true)
    {
        e.Aux[0] = 0;
        e.Travel = length;
        if (X87.Above(length, reach))
        {
            e.Target = -1;
            e.Travel = keepsCut ? reach : length;
        }
    }

    // orig: Effect_Create_ (spelleff.c); a graphic object at a place (at its model's first frame), facing the target, or upright
    private WorldObject Body(EffectModelKind model, Vec3 at, Vec3 from, Vec3 to, bool setFrame = true, bool lightsFully = false, bool upright = false)
    {
        var body = seams.CreateBody(model);
        if (lightsFully)
        {
            body.LightFlags |= 4;
        }
        if (setFrame)
        {
            body.Frame = seams.ModelFirstFrame(model);
        }
        body.Position = at;
        seams.Face(body, null, upright ? default : from, upright ? default : to, upright);
        return body;
    }

    // orig: Effect_Create_ (spelleff.c); a polygon model at a place (at a model's first frame), facing from the start to the target
    private EffectModel Model(EffectModelKind model, int item, float size, Vec3 at, Vec3 from, Vec3 to, EffectModelKind frameOf, bool lastFrame = false)
    {
        var m = seams.CreateModel(model, item, size);
        m.Frame = lastFrame ? seams.ModelLastFrame(frameOf) : seams.ModelFirstFrame(frameOf);
        m.Position = at;
        seams.Face(null, m, from, to);
        return m;
    }

    // orig: Effect_Create_ (spelleff.c); the cylinders' animated sets by kind
    private static int CylinderSet(int kind) => kind switch
    {
        15 => 0x2B, 52 => 0x2C, 53 => 0x2D, 54 => 0x2E, 55 => 0x2F, 56 => 0x30, 57 => 0x31, 58 => 0x2A, _ => 0x32,
    };

    /// <summary>
    /// The explosion a missile, a beast's death or a blast leaves: kinds 64 and 65 their own, 38 with sparks, 71 a great one (kind 38 with a burst and a ring).
    /// </summary>
    // orig: SpellEff_CreateExplosion_ (spelleff.c); as the original behaves
    public void Explosion(int kind, Vec3 at)
    {
        switch (kind)
        {
            case 64 or 65:
                Make(kind, at, at, -1, -1, -1, 0);
                break;
            case 38:
                Make(kind, at, at, -1, -1, -1, 0);
                _ = seams.Emit(ExplosionSparks, at);
                break;
            case 71:
                Make(38, at, at, -1, -1, -1, 0);
                _ = seams.Emit(GreatBlastEmitter, at);
                seams.Ring(kind, at, 4096f, 2f);
                break;
        }
    }

    // orig: SpellEff_CreateExplosion_ (spelleff.c); its jp_CreateEmitter_ arguments
    private static readonly Particles.EmitterStart ExplosionSparks = new(0x12, 0x4A), GreatBlastEmitter = new(8);
}

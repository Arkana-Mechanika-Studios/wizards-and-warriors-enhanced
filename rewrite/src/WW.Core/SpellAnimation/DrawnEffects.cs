using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>What the effects' drawing reads of the view: the camera's place and turn, the creature it follows, and whether that creature's own camera is used.</summary>
/// <param name="Position">The camera's place (its +0x00).</param>
/// <param name="Orientation">The camera's orientation (its +0x0C).</param>
/// <param name="CameraMan">The creature the view follows (<c>gCamMan</c>).</param>
/// <param name="OwnCamera"><c>gPCCamFlag</c>.</param>
// orig: DrawSpellEFX_ (efx.c); the camera it passes to each draw half, _gCamMan, _gPCCamFlag
public readonly record struct EffectView(Vec3 Position, Mat3 Orientation, int CameraMan, bool OwnCamera);

/// <summary>
/// The part of the effects' drawing that the rules see, run once a frame after the effects, the particles and the storms have moved: the beams draw the second
/// stream's random numbers, as the oracle build forks them: the lightning and the zap nine a frame, the light beam one and two of the C
/// run time's, the spark ball one; the lightning and the zap shorten their beam when the view is not their caster's or target's; the magic shield and the
/// twisted master end when their creature is gone and mark their first frame (the master's makes its ring, effect 51); a plasma with no bitmap ends; the
/// sphere's glow takes its size from its frame. Every other draw half only draws: presentation's.
/// </summary>
// orig: DrawSpellEFX_ (efx.c); the draw halves of spelleff.c that write an effect or draw a random number, as the original behaves
// the drawing itself is presentation's
public sealed class DrawnEffects(EffectTable effects, CreatureTable creatures, GameRandom random, IEffectSeams seams, IEffectPoolSeams pool)
{
    // orig: Lightning_Draw_, Zap_Draw_, LightBeam_Draw_, Sparkball_Draw_, MagicShield_Draw_ (spelleff.c)
    // the sets they ask FXC_GetItemData_ for (the first of a pair is the one whose length the random draw takes)
    private const int LightningBolts = 0x24, LightningGlows = 0x25, RedBolts = 0x26, RedGlows = 0x27, DarkBolts = 0x12, DarkGlows = 0x13;
    private const int ZapBolts = 0x1F, ZapGlows = 0x20, BeamBolts = 0x21, SparkSet = 0x1C, SparkBurst = 0x1D, ShieldSet = 0x29;

    // orig: Lightning_Draw_ (spelleff.c); the kinds whose sets differ from lightning's (2)
    private const int RedLightning = 70, DarkLightning = 22;

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c)
    private const float BeamShortening = -256f, ZapShortening = -512f;

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c); each end's jitter Random_(64) - 32 per axis, then a dead Random_(256)
    private const int Jitter = 64, DeadDraw = 256;

    // orig: Sparkball_Draw_ (spelleff.c); the spark's turn, Random_(0x400)
    private const int SparkTurn = 1024;

    // orig: TMaster_Draw_ (spelleff.c); the ring it starts on its first frame (EFX_Init_ kind 0x33), and the death state that ends it
    private const int MasterRing = 51, Dying = 3;

    // orig: TMaster_Draw_, MagicShield_Draw_ (spelleff.c); the creature's middle
    private const double Middle = 0.5;

    // orig: _sphereAlphaSize (spelleff.c); the sphere's glow by its body's frame, read by CSphere_Draw_
    private static ReadOnlySpan<int> SphereGlows => [256, 512, 768, 1024, 1500, 1025, 768, 512, 256, 64];

    // orig: CalcFirstPersonView_ (spelleff.c); the camera-space start of a beam seen from its caster's eyes, 0xC3AF0000 and 0x43C80000
    private static readonly Vec3 EyeStart = new(0f, -350f, 400f);

    /// <summary>The view the last <see cref="Run"/> drew for (presentation's draw halves read the view's creature from it).</summary>
    public EffectView View { get; private set; }

    /// <summary>Each live effect's draw half, those not drawn last first, then those drawn last (flag 8); an effect made on the way is drawn in its slot's turn.</summary>
    // orig: DrawSpellEFX_ (efx.c); as the original behaves: two passes over gEffect, the flags' low byte tested
    public void Run(EffectView view)
    {
        View = view;
        for (var i = 0; i < EffectTable.Slots; i++)
        {
            if (effects[i] is { } e && (e.Flags & EffectFlags.DrawnLast) == 0)
            {
                Draw(e, view);
            }
        }
        for (var i = 0; i < EffectTable.Slots; i++)
        {
            if (effects[i] is { } e && (e.Flags & EffectFlags.DrawnLast) != 0)
            {
                Draw(e, view);
            }
        }
    }

    /// <summary>One effect's draw half, the part that writes the effect or draws a random number.</summary>
    // orig: DrawSpellEFX_ (efx.c); its call through the record's +0x4C pointer
    public void Draw(Effect e, EffectView view)
    {
        switch (e.Drawing)
        {
            case EffectDrawing.LightningDraw: Lightning(e, view); break;
            case EffectDrawing.ZapDraw: Zap(e, view); break;
            case EffectDrawing.LightBeamDraw: LightBeam(e, view); break;
            case EffectDrawing.SparkballDraw: Sparkball(e); break;
            case EffectDrawing.CSphereDraw: Sphere(e); break;
            case EffectDrawing.PlasmaDraw: Plasma(e); break;
            case EffectDrawing.MagicShieldDraw: MagicShield(e); break;
            case EffectDrawing.TMasterDraw: TwistedMaster(e); break;
            case EffectDrawing.LightDraw: Light(e); break;
        }
    }

    /// <summary>
    /// The lightning (kinds 2, 22, 70): seen from the side, its beam is drawn 256 shorter, and when the effect itself is drawn (the view is neither its caster's
    /// nor its target's) that shortening is kept, down to 0; then nine random numbers: the first segment's picture, and each end's jitter and a dead draw.
    /// </summary>
    // orig: Lightning_Draw_ (spelleff.c); as the original behaves
    // C: the view's caster or target draws a copy (the caster's from its eyes); the copy's further shortening near the target reads an unset local and changes only
    // C: the copy, and the effect's second clamp after it tests what the first already clamped. Another kind would read its set at address 0
    public void Lightning(Effect e, EffectView view)
    {
        var bolts = seams.FrameCount(LightningBolts);
        seams.FrameCount(LightningGlows);
        if (!Beam(e, view, out var itself))
        {
            return;
        }
        Shorten(e, itself, BeamShortening);
        if (e.Kind == RedLightning)
        {
            bolts = seams.FrameCount(RedBolts);
            seams.FrameCount(RedGlows);
        }
        else if (e.Kind == DarkLightning)
        {
            bolts = seams.FrameCount(DarkBolts);
            seams.FrameCount(DarkGlows);
        }
        random.Next(bolts);
        Jitters();
    }

    /// <summary>
    /// The zap: as the lightning, its beam drawn 256 shorter, kept when the effect itself is drawn, down to 0; then, unless the view is its target's, 512 shorter
    /// still, with no floor; then nine random numbers.
    /// </summary>
    // orig: Zap_Draw_ (spelleff.c); as the original behaves
    // C: the view's target draws a copy whose shortening near the target reads an unset local; that branch's clamp of the effect tests what was clamped already.
    // C: the 512 is taken from the drawn record when the view is not the target's: kept only when that record is the effect itself
    public void Zap(Effect e, EffectView view)
    {
        var bolts = seams.FrameCount(ZapBolts);
        seams.FrameCount(ZapGlows);
        if (!Beam(e, view, out var itself))
        {
            return;
        }
        Shorten(e, itself, BeamShortening);
        if (itself)
        {
            e.Travel = (float)(e.Travel + (double)ZapShortening);
        }
        random.Next(bolts);
        Jitters();
    }

    /// <summary>The light beam, seen from the side: its first segment's picture (a random number) and its two ends' glows (two of the C run time's).</summary>
    // orig: LightBeam_Draw_ (spelleff.c); as the original behaves: the effect itself is drawn, never a copy
    public void LightBeam(Effect e, EffectView view)
    {
        var bolts = seams.FrameCount(BeamBolts);
        if (OnItsLine(view.Position, e.Position, e.Direction))
        {
            return;
        }
        random.Next(bolts);
        pool.CrtRandom();
        pool.CrtRandom();
    }

    /// <summary>The spark ball: while it flies (any phase but 1) its spark is drawn at a random turn.</summary>
    // orig: Sparkball_Draw_ (spelleff.c); as the original behaves
    public void Sparkball(Effect e)
    {
        seams.FrameCount(SparkSet);
        if (e.Phase != 1)
        {
            random.Next(SparkTurn);
        }
        else
        {
            seams.FrameCount(SparkBurst);
        }
    }

    /// <summary>The sphere, once opened (any phase but 0): while its body's frame is below 10 its glow's size is that frame's.</summary>
    // orig: CSphere_Draw_ (spelleff.c); as the original behaves: the body's frame (+0x20) indexes _sphereAlphaSize, its int stored as a float
    public void Sphere(Effect e)
    {
        var frame = e.Body!.Frame;
        if (e.Phase != 0 && frame < SphereGlows.Length)
        {
            e.Size = SphereGlows[frame];
        }
    }

    /// <summary>The light (kind 17): until its last phase it starts an emitter at its place every time it is drawn.</summary>
    // orig: Light_Draw_ (spelleff.c); as the original behaves: jp_CreateEmitter_ type 0x13, set 0x58, while phase is not 2; the rest draws
    public void Light(Effect e)
    {
        if (e.Phase != LightLastPhase && e.Kind == LightKind)
        {
            seams.Emit(LightSparks, e.Position);
        }
    }

    // orig: Light_Draw_ (spelleff.c); the phase that stops it, the kind it starts its emitter for, and that emitter
    private const int LightLastPhase = 2, LightKind = 17;
    private static readonly Particles.EmitterStart LightSparks = new(0x13, 0x58);

    /// <summary>A plasma whose bitmap is gone (a number below 0) ends.</summary>
    // orig: Plasma_Draw_ (spelleff.c); as the original behaves
    public static void Plasma(Effect e)
    {
        if (e.Extra < 0)
        {
            e.State = EffectState.Destroy;
        }
    }

    /// <summary>The magic shield ends when its creature is gone (below 0 or not in play); otherwise its first frame is marked (phase 1).</summary>
    // orig: MagicShield_Draw_ (spelleff.c); as the original behaves
    public void MagicShield(Effect e)
    {
        seams.FrameCount(ShieldSet);
        if (e.Target < 0 || creatures[e.Target].InUse == 0)
        {
            e.State = EffectState.Destroy;
        }
        else if (e.Phase == 0)
        {
            e.Phase = 1;
        }
    }

    /// <summary>
    /// The twisted master ends when its creature is gone or dying (death state 3 or more); on its first frame it starts its ring (effect 51) at the creature's
    /// middle, owned by nobody, and marks the frame (phase 1).
    /// </summary>
    // orig: TMaster_Draw_ (spelleff.c); as the original behaves: EFX_Init_ with the middle as both ends, owner, target and spell -1, flags 0
    public void TwistedMaster(Effect e)
    {
        if (e.Target < 0 || creatures[e.Target].InUse == 0 || creatures[e.Target].DeathState >= Dying)
        {
            e.State = EffectState.Destroy;
            return;
        }
        if (e.Phase == 0)
        {
            var c = creatures[e.Target];
            var middle = c.Position with { Y = (float)(c.Height * Middle + c.Position.Y) };
            seams.StartEffect(MasterRing, middle, middle, -1, -1, -1, 0);
            e.Phase = 1;
        }
    }

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c); the record drawn: a copy when the view is the caster's (seen from its eyes) or the
    // target's, the effect itself otherwise; false when the camera is on the beam's line (nothing more is drawn)
    private static bool Beam(Effect e, EffectView view, out bool itself)
    {
        var position = e.Position;
        var direction = e.Direction;
        itself = view.OwnCamera || (view.CameraMan != e.Owner && view.CameraMan != e.Target);
        if (!view.OwnCamera && view.CameraMan == e.Owner)
        {
            FromTheEyes(view, e, ref position, ref direction);
        }
        return !OnItsLine(view.Position, position, direction);
    }

    // orig: CalcFirstPersonView_ (spelleff.c); as the original behaves: the beam starts below and ahead of the eyes and points at its old tip
    // C: the tip is dir * travel then + pos (Vec3_MulScalar_, Vec3_AddVec3_); the start is Camera_UnTransformVert_'s turn and add; the new
    // C: length (VectorMagnitude_, stored) is the copy's, which nothing the rules see reads
    private static void FromTheEyes(EffectView view, Effect e, ref Vec3 position, ref Vec3 direction)
    {
        var tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), e.Position);
        position = VectorMath.Sum(ModelAttachments.Turned(EyeStart, view.Orientation), view.Position);
        direction = VectorMath.NormalizedByInverse(VectorMath.Delta(position, tip));
    }

    // orig: Lightning_Draw_, Zap_Draw_, LightBeam_Draw_ (spelleff.c); the camera's offset from the beam's line, its part along the
    // beam taken away (Vec3_SubVec3Copy_, Vec3_DotProduct_ stored as a float, Vec3_MulScalarCopy_, Vec3_SubVec3_), tested by VectorCompare_ against the origin
    private static bool OnItsLine(Vec3 camera, Vec3 position, Vec3 direction)
    {
        var offset = VectorMath.Delta(position, camera);
        var along = (float)VectorMath.Dot(offset, direction);
        return VectorMath.IsAboutZero(VectorMath.Delta(VectorMath.Scale(direction, along), offset));
    }

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c); the drawn record's beam shortened (fadd of the float, stored), then the effect's
    // C: own length set to 0 when below it (fldz, fcomp, jbe: a NaN stays)
    private static void Shorten(Effect e, bool itself, float by)
    {
        if (itself)
        {
            e.Travel = (float)(e.Travel + (double)by);
        }
        if (X87.Above(0.0, e.Travel))
        {
            e.Travel = 0f;
        }
    }

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c); each end's three jitters and the dead Random_(256) after them
    private void Jitters()
    {
        for (var end = 0; end < 2; end++)
        {
            random.Next(Jitter);
            random.Next(Jitter);
            random.Next(Jitter);
            random.Next(DeadDraw);
        }
    }
}

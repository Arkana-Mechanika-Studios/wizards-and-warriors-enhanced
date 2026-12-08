using WW.Core;
using WW.Core.Atmosphere;
using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The pictures of the spell effects' draw halves that draw sprites and beams (the lightning, the zap, the light beam, the missile, the balls, the lights, the
/// flares, the glows beside the fist, skull, disc, eye and nuke models, the plasma's and the twisted master's pictures and the like), each as its draw function
/// gives it: an effect-cache set, glow picture or picture of its own, a place, a size and a blend. A compressed set's picture is drawn at a size in the original's
/// screen pixels (<see cref="TransAnimDraw"/>). Only presentation: nothing here reads the game's random numbers or writes an effect; where the original picks with a
/// random number a fixed hash of the slot, the frame and the index stands in. The beams are in <c>EffectHalfSprites.Beams.cs</c>.
/// </summary>
// orig: MMissile_Draw_, Sparkball_Draw_, Spikeball_Draw_, Light_Draw_, Vomit_Draw_ (spelleff.c)
// orig: Flare_Draw_, Blood_Draw_, Dispell_Draw_, Portal_Draw_ (spelleff.c)
// orig: Blind_Draw_, GasBall_Draw_, Plasma_Draw_, TMaster_Draw_ (spelleff.c)
// orig: MagicShield_Draw_, Fist_Draw_, Skull_Draw_ (spelleff.c)
// orig: CSphere_Draw_, Eyeball_Draw_, Nuke_Draw_ (spelleff.c)
// C: from the software path's drawSprite_ and DrawTransAnim_ calls, as ExplosionSprites does; the card path's drawSpriteAnim_ draws the same pictures
// new: the sprite halves of the effects' draw functions as data for a host
public static partial class EffectHalfSprites
{
    // orig: drawSprite_ (spelleff.c)
    // C: the modes: 0 opaque, 1 to 3 the 75, 50 and 25 % levels, 4 alpha-blended (with the alpha argument), 5 weighted by transVal
    // orig: asm_TriChunkTranslucent_ (_mpoly.ASM); mode 5's chunk: each texel's colour weighted by _transVal over 256, index 0 not drawn
    // drawSprite_'s modes the effects drawn here pass: 0 opaque, 3 the TL25 chunk (the beams), 4 the alpha chunk, 5 the translucent chunk (the plasma, the twisted
    // master); 1 and 2, the TL75 and TL50 chunks, no effect drawn here passes
    private const int ModeOpaque = 0, ModeLevel25 = 3, ModeAlpha = 4;
    private const float OpaqueAlpha = 1f, FullAlphaArgument = 255f, TransWeights = 256f;

    // C: the camera-space z the draw functions add to a point after Camera_TransformVert_: a minus pulls it toward the camera, a plus pushes it away
    private const float PullSmall = 8f, PullFlare = 16f, PullBeamGlow = 32f, PullLarge = 256f, PullFlareBody = 384f, PullDispel = 512f;

    // C: the effect-cache items the draw halves ask FXC_GetItemData_ for (spelleff.c)
    private const int NukeBlastSet = 5, NukeRingSet = 6, PortalSet = 4, DispelSet = 0xE, SpikeSet = 0x1B, SparkSet = 0x1C, SparkBurstSet = 0x1D, BurstSet = 0x1E;
    private const int LightFlareSet = 0x15, LightEndSet = 0x16, LightFlameSet = 0x17, LightFlameEndSet = 0x18, GasSet = 0x19, MissileSet = 0x23, ShieldSet = 0x29;
    private const int BlindSet = 0x37, FirebirdBurstSet = 0x22, AcidVomitSet = 20, VomitSet = 40;

    // C: the effect kinds the draw halves compare (spelleff.c): the light (17), the acid vomit (21), the gas ball (90)
    private const int FlameLightKind = 17, AcidVomitKind = 21, GasBallKind = 90;

    // C: the half-sizes and lifts the draw halves' calls carry (constants of spelleff.c)
    private const float MissileGlow = 768f, MissileHalf = 1024f, SparkBurstHalf = 512f, SparkScaleHalf = 256f, SpikeHalf = 256f, SpikeBurstHalf = 1024f;
    private const float VomitLift = 256f, DispelLift = 768f, DispelBurstHalf = 512f, BlindHalf = 650f, GasHalf = 1024f, ShieldHalf = 192f, ShieldLift = 200f;
    private const float LightEndHalf = 1024f, PortalHalf = 1024f, BurstHalf = 1024f, EyeGlow = 768f, NukeBlastHalf = 768f, NukeGlowSize = 768f, SkullGlowSize = 768f;

    // orig: Blood_Draw_, Dispell_Draw_, Nuke_Draw_ (spelleff.c)
    // C: a plain set's half-size is its picture's width and height times these
    private const int BloodTimes = 8, DispelTimes = 2, NukeRingTimes = 8;

    // orig: Blood_Draw_, Dispell_Draw_, Nuke_Draw_ (spelleff.c); DrawTransAnim_'s scale and anchors for a compressed set
    // C: the blood 1,000 (kinds 34 and 35 anchored across at 0.75 of the width, the others at 0.5), the dispel 4 times its size, the nuke's blast 3,072 and
    // C: its ring 16 times the picture's width; every anchor down 0.5
    private const float BloodScale = 1000f, NukeBlastScale = 3072f, DispelScaleTimes = 4f, Middle = 0.5f, SideAnchor = 0.75f;
    private const int NukeRingScaleTimes = 16;

    // orig: MagicShield_Draw_, TMaster_Draw_ (spelleff.c); the lifts above the creature's height (200.0, 256.0)
    private const float MasterLift = 256f;

    // orig: TMaster_Draw_ (spelleff.c); the picture's half-size is twice its width and height
    private const int MasterTimes = 2, MasterDying = 3;

    // orig: Plasma_Draw_ (spelleff.c)
    // C: drawn only from 768 in front of the camera, pulled 256, its weight 0x30, its half-size the bitmap's side times its rise times 0.0078125
    private const float PlasmaNearest = 768f, PlasmaSizeShare = 0.0078125f;
    private const int PlasmaWeight = 0x30;

    // The effect-cache item of a blood kind's picture; 0 for any other kind.
    // orig: Blood_Draw_ (spelleff.c)
    // C: kinds 29, 30, 31, 34, 35 and 42 draw set 7, 8, 8, 9, 10 and 11
    private static int BloodSet(int kind) => kind switch { 29 => 7, 30 or 31 => 8, 34 => 9, 35 => 10, 42 => 11, _ => 0 };

    // orig: Sparkball_Draw_ (spelleff.c); the spark's turn is Random(1024) of a full turn
    private const int TurnSteps = 1024;
    private const float TwoPi = 6.2831855f;

    /// <summary>Whether this class draws the effect's whole draw half, so that the effect needs no marker (the halves that draw nothing included).</summary>
    // orig: Breath_Free_, FireWall_Free_, Blood_Free_, Gaze_Free_ (spelleff.c)
    // orig: Pixie_Draw_, ParticleCloud_Draw_, Freeze_Draw_, FireDrop_Draw_ (spelleff.c)
    // C: these are empty functions (the look is a storm record's or an emitter's, drawn elsewhere)
    public static bool Draws(Effect e) => e.Drawing is EffectDrawing.BreathFree or EffectDrawing.FireWallFree or EffectDrawing.BloodFree or EffectDrawing.GazeFree or EffectDrawing.PixieDraw
        or EffectDrawing.ParticleCloudDraw or EffectDrawing.FreezeDraw or EffectDrawing.FireDropDraw or EffectDrawing.LightningDraw or EffectDrawing.ZapDraw or EffectDrawing.LightBeamDraw
        or EffectDrawing.MMissileDraw or EffectDrawing.SparkballDraw or EffectDrawing.SpikeballDraw or EffectDrawing.LightDraw or EffectDrawing.VomitDraw or EffectDrawing.FlareDraw
        or EffectDrawing.DispellDraw or EffectDrawing.BloodDraw or EffectDrawing.PortalDraw or EffectDrawing.MagicShieldDraw or EffectDrawing.BlindDraw or EffectDrawing.GasBallDraw
        or EffectDrawing.PlasmaDraw or EffectDrawing.TMasterDraw;

    /// <summary>
    /// Adds the sprites of one live effect's draw half (and the flares beside a model the walk draws): none for a half this does not draw. A compressed set's picture
    /// (<see cref="TransAnimDraw"/>) is given to <paramref name="transAnims"/> as the original's call when one is passed, and otherwise placed as a sprite.
    /// </summary>
    // orig: DrawSpellEFX_ (efx.c)
    // C: the effects' draw halves, called through the record's +0x4C pointer
    public static void AddTo(List<SceneSprite> sprites, int slot, Effect e, IEffectSeams seams, CameraState camera, EffectDrawContext context,
        Action<TransAnimDraw>? transAnims = null)
    {
        var view = new View(sprites, seams, ModelAttachments.Turned(new Vec3(0f, 0f, 1f), camera.Orientation), camera, context, transAnims);
        switch (e.Drawing)
        {
            case EffectDrawing.LightningDraw: Lightning(view, slot, e); break;
            case EffectDrawing.ZapDraw: Zap(view, slot, e); break;
            case EffectDrawing.LightBeamDraw: LightBeam(view, slot, e); break;
            case EffectDrawing.MMissileDraw: Missile(view, e); break;
            case EffectDrawing.SparkballDraw: Sparkball(view, slot, e); break;
            case EffectDrawing.SpikeballDraw: Spikeball(view, e); break;
            case EffectDrawing.LightDraw: Light(view, e); break;
            case EffectDrawing.VomitDraw: Vomit(view, e); break;
            case EffectDrawing.FlareDraw: Flare(view, e); break;
            case EffectDrawing.DispellDraw: Dispel(view, e); break;
            case EffectDrawing.BloodDraw: Blood(view, e); break;
            case EffectDrawing.PortalDraw: Portal(view, e); break;
            case EffectDrawing.MagicShieldDraw: Shield(view, e); break;
            case EffectDrawing.BlindDraw: Blind(view, e); break;
            case EffectDrawing.GasBallDraw: GasBall(view, e); break;
            case EffectDrawing.FistDraw: Fist(view, e); break;
            case EffectDrawing.SkullDraw: Skull(view, e); break;
            case EffectDrawing.CSphereDraw: Sphere(view, e); break;
            case EffectDrawing.EyeballDraw: Eye(view, e); break;
            case EffectDrawing.NukeDraw: Nuke(view, e); break;
            case EffectDrawing.PlasmaDraw: Plasma(view, e); break;
            case EffectDrawing.TMasterDraw: Master(view, e); break;
        }
    }

    // What a draw half adds to: the list, the frame counts, the way the camera looks (the pull toward it), the camera, what the halves read beside the effect,
    // and where a compressed set's call goes when the caller asks for the calls
    // new: one carrier for the helpers every draw half uses
    private readonly record struct View(List<SceneSprite> Sprites, IEffectSeams Seams, Vec3 Forward, CameraState Camera, EffectDrawContext Context,
        Action<TransAnimDraw>? TransAnims)
    {
        // A compressed set's frame drawn by DrawTransAnim_: given to the caller as the call, or placed as a sprite (TransAnimDraw.Sprite).
        // orig: DrawTransAnim_ (spelleff.c) (place, the frame's picture, camera, scale, anchor across, anchor down)
        public void TransAnim(int item, int index, Vec3 at, float scale, float anchorX, float anchorY)
        {
            if (TryFrame(item, index, out var frame))
            {
                var draw = new TransAnimDraw(at, item, frame, scale, anchorX, anchorY);
                if (TransAnims is { } calls)
                {
                    calls(draw);
                }
                else if (draw.Sprite(Camera, Context.SetPicture(item)) is { } sprite)
                {
                    Sprites.Add(sprite);
                }
            }
        }

        // One sprite of a picture of its own (not an effect-cache set: the twisted master's, a plasma's), as drawSprite_ draws it: half sizes in, full sizes out.
        // orig: drawSprite_ (spelleff.c) (place, picture, half-width, half-height, camera, mode, alpha)
        public void Own(int item, SceneVec3 at, float halfWidth, float halfHeight, SceneSpriteBlend blend, float opacity) =>
            Sprites.Add(new SceneSprite(at, item, 0, halfWidth * 2f, halfHeight * 2f, blend, opacity));

        // A place moved toward the camera by an amount (a negative amount pushes it away): the C's camera-space z plus minus that amount.
        // orig: Camera_TransformVert_ (camera.c) then v[2] += -N in the draw halves; world = place - forward * N
        public SceneVec3 Pulled(Vec3 at, float by) => new(at.X - (Forward.X * by), at.Y - (Forward.Y * by), at.Z - (Forward.Z * by));

        // The frame of a set the C's index gives (index modulo the set's frames); false when the set has no frame.
        // orig: FXC_GetItemData_ (efxcache.c); sprites + 20 * (index % count)
        public bool TryFrame(int item, int index, out int frame)
        {
            var count = Seams.FrameCount(item);
            frame = count > 0 ? ((index % count) + count) % count : 0;
            return count > 0;
        }

        // One sprite of an effect-cache set, as drawSprite_ draws it: half sizes in, full sizes out.
        // orig: drawSprite_ (spelleff.c) (place, picture, half-width, half-height, camera, mode, alpha)
        public void Set(int item, int index, SceneVec3 at, float halfWidth, float halfHeight, int mode, float alpha = FullAlphaArgument, float turn = 0f)
        {
            if (TryFrame(item, index, out var frame))
            {
                var (blend, opacity) = BlendOf(mode, alpha);
                Sprites.Add(new SceneSprite(at, item, frame, halfWidth * 2f, halfHeight * 2f, blend, opacity, Turn: turn));
            }
        }

        // One glow picture, as Alpha_DrawSprite_ draws it: its own full sizes.
        // orig: Alpha_DrawSprite_ (alpha.c) (alpha picture, camera, place, width, height)
        public void Glow(SceneGlow glow, SceneVec3 at, float size) =>
            Sprites.Add(new SceneSprite(at, SceneSprite.Glow(glow), 0, size, size, SceneSpriteBlend.Blended, OpaqueAlpha));
    }

    // The blend and opacity of drawSprite_'s mode and alpha argument.
    // orig: drawSprite_ (spelleff.c); Lightning_DrawSegment_ (spelleff.c) (the TL25 chunk and the alpha chunk)
    // C: UNCERTAIN: which way round the TL75 to TL25 levels are (75, 50 or 25 percent see-through); here TL25 is opacity 0.75
    private static (SceneSpriteBlend, float) BlendOf(int mode, float alpha) => mode switch
    {
        ModeLevel25 => (SceneSpriteBlend.Translucent, 0.75f),
        ModeAlpha => (SceneSpriteBlend.IndexWeighted, alpha / FullAlphaArgument),
        _ => (SceneSpriteBlend.Opaque, OpaqueAlpha),
    };

    // The effect's tip: its place plus its direction times its travel (Vec3_MulScalarCopy_ then Vec3_AddVec3_).
    // orig: Sparkball_Draw_ (spelleff.c) and the other draw halves that draw at the tip
    private static Vec3 Tip(Effect e) => e.Tip;

    // The missile's glow while it flies, its explosion once it hit.
    // orig: MMissile_Draw_ (spelleff.c); phase 1 draws set 0x23 pulled 256 at 1,024 as a glow, any other phase mmglow at 768 (full size)
    private static void Missile(View v, Effect e)
    {
        if (e.Phase != 1)
        {
            v.Glow(SceneGlow.MagicMissile, v.Pulled(e.Position, 0f), MissileGlow);
        }
        else
        {
            v.Set(MissileSet, e.Frame, v.Pulled(e.Position, PullLarge), MissileHalf, MissileHalf, ModeAlpha);
        }
    }

    // The spark ball: its spark turned, with a glow, while it flies; its burst once it hit; both at the tip.
    // orig: Sparkball_Draw_ (spelleff.c)
    // C: set 0x1C turned (drawSpriteRotated_) at Scale * 256 and sparkFlare pushed 8 at Size * Scale; phase 1 set 0x1D at 512 pulled 256
    // C: the turn is Random(1024) of a full turn: a hash of the slot and the frame stands in
    // C: UNCERTAIN: drawSpriteRotated_ draws masked (asm_TriChunkMasked); the set's dark ground shows as a square here, so it is added as a glow
    private static void Sparkball(View v, int slot, Effect e)
    {
        var tip = Tip(e);
        if (e.Phase != 1)
        {
            var turn = SpriteHash.Of(slot, e.Frame, 1) % TurnSteps * TwoPi / TurnSteps;
            var half = e.Scale * SparkScaleHalf;
            v.Set(SparkSet, e.Frame, v.Pulled(tip, 0f), half, half, ModeAlpha, turn: turn);
            v.Glow(SceneGlow.Spark, v.Pulled(tip, -PullSmall), e.Size * e.Scale);
        }
        else
        {
            v.Set(SparkBurstSet, e.Frame, v.Pulled(tip, PullLarge), SparkBurstHalf, SparkBurstHalf, ModeAlpha);
        }
    }

    // The spike ball: its picture with the firebird's glow pushed 8 behind it while it flies, its burst once it hit; at the tip.
    // orig: Spikeball_Draw_ (spelleff.c); phase 0 set 0x1B opaque at 256 and fbirdFlare at Size; phase 1 set 0x22 at 1,024 pulled 256
    private static void Spikeball(View v, Effect e)
    {
        var tip = Tip(e);
        if (e.Phase == 0)
        {
            v.Set(SpikeSet, e.Frame, v.Pulled(tip, 0f), SpikeHalf, SpikeHalf, ModeOpaque);
            v.Glow(SceneGlow.Dragon, v.Pulled(tip, -PullSmall), e.Size);
        }
        else if (e.Phase == 1)
        {
            v.Set(FirebirdBurstSet, e.Frame, v.Pulled(tip, PullLarge), SpikeBurstHalf, SpikeBurstHalf, ModeAlpha);
        }
    }

    // The light: a flare of its size at the tip until its last phase, its end picture then.
    // orig: Light_Draw_ (spelleff.c)
    // C: phase not 2: the light (kind 17) set 0x15, any other kind set 0x17, at Size, glow; phase 2: kind 17 set 0x16 at 1,024, any other set 0x18 at 1,024 pulled 256
    // C: the kind 17's emitter is started by DrawnEffects.Light; the lead draws the emitters
    private static void Light(View v, Effect e)
    {
        var tip = Tip(e);
        if (e.Phase != 2)
        {
            v.Set(e.Kind == FlameLightKind ? LightFlareSet : LightFlameSet, e.Frame, v.Pulled(tip, 0f), e.Size, e.Size, ModeAlpha);
        }
        else if (e.Kind == FlameLightKind)
        {
            v.Set(LightEndSet, e.Frame, v.Pulled(tip, 0f), LightEndHalf, LightEndHalf, ModeAlpha);
        }
        else
        {
            v.Set(LightFlameEndSet, e.Frame, v.Pulled(tip, PullLarge), LightEndHalf, LightEndHalf, ModeAlpha);
        }
    }

    // The vomit: a picture 256 above its place, a glow (acid, kind 21) or opaque.
    // orig: Vomit_Draw_ (spelleff.c); kind 21 set 20 mode 4, any other set 40 mode 0; half-size 256, the place lifted 256
    private static void Vomit(View v, Effect e)
    {
        var at = e.Position with { Y = e.Position.Y + VomitLift };
        v.Set(e.Kind == AcidVomitKind ? AcidVomitSet : VomitSet, e.Frame, v.Pulled(at, 0f), VomitLift, VomitLift, e.Kind == AcidVomitKind ? ModeAlpha : ModeOpaque);
    }

    // The flare: a picture of its size at the tip (pulled 384 when its flag word is 0) and the fire glow at 4 times its size behind it by 16.
    // orig: Flare_Draw_ (spelleff.c); set 0x15 at Size, fireAlpha at Size * 4; its flag word (+0x98's low half) 0 pulls it 384
    private static void Flare(View v, Effect e)
    {
        var pull = (e.Flags & 0xFFFF) == 0 ? PullFlareBody : 0f;
        var tip = Tip(e);
        v.Set(LightFlareSet, e.Frame, v.Pulled(tip, pull), e.Size, e.Size, ModeAlpha);
        v.Glow(SceneGlow.Fire, v.Pulled(tip, pull - PullFlare), e.Size * 4f);
    }

    // The dispel: a picture 768 above its place pulled 512 while it plays (a plain set at twice its picture's size, a compressed one at 4 times its scale), its
    // burst (512) once it ends.
    // orig: Dispell_Draw_ (spelleff.c); phase not 1 set 0xE, mode 4; phase 1 set 0x1E at 512
    private static void Dispel(View v, Effect e)
    {
        var at = v.Pulled(e.Position with { Y = e.Position.Y + DispelLift }, PullDispel);
        if (e.Phase == 1)
        {
            v.Set(BurstSet, e.Frame, at, DispelBurstHalf, DispelBurstHalf, ModeAlpha);
        }
        else if (v.Context.SetPicture(DispelSet) is { Compressed: false } picture)
        {
            v.Set(DispelSet, e.Frame, at, DispelTimes * picture.Width, DispelTimes * picture.Height, ModeAlpha);
        }
        else
        {
            v.TransAnim(DispelSet, e.Frame, new Vec3(at.X, at.Y, at.Z), (float)((double)e.Scale * DispelScaleTimes), Middle, Middle);
        }
    }

    // The blood spells: the kind's picture at the effect's place: a plain set pulled 256, opaque, at 8 times its picture's size; a compressed set (the retail
    // files' are) at a scale of 1,000, kinds 34 and 35 anchored further across (drawn a quarter of the picture to the left).
    // orig: Blood_Draw_ (spelleff.c); kinds 29, 30, 31, 34, 35 and 42 draw set 7, 8, 8, 9, 10 and 11; any other kind draws nothing
    private static void Blood(View v, Effect e)
    {
        if (BloodSet(e.Kind) is not (var set and > 0))
        {
            return;
        }
        if (v.Context.SetPicture(set) is { Compressed: false } picture)
        {
            v.Set(set, e.Frame, v.Pulled(e.Position, PullLarge), BloodTimes * picture.Width, BloodTimes * picture.Height, ModeOpaque);
        }
        else
        {
            v.TransAnim(set, e.Frame, e.Position, BloodScale, e.Kind is 34 or 35 ? SideAnchor : Middle, Middle);
        }
    }

    // The portal: its picture at its place, a glow of the alpha its size gives.
    // orig: Portal_Draw_ (spelleff.c); set 4 at 1,024, mode 4, alpha (int)Size
    private static void Portal(View v, Effect e) =>
        v.Set(PortalSet, e.Frame, v.Pulled(e.Position, 0f), PortalHalf, PortalHalf, ModeAlpha, (int)e.Size);

    // The magic shield: its picture above its creature (its place lifted by its height and 200), a glow of the alpha its size gives; nothing when the creature is
    // gone or the view is its own.
    // orig: MagicShield_Draw_ (spelleff.c); set 0x29 at 192, mode 4, alpha (int)Size (__CHP)
    private static void Shield(View v, Effect e)
    {
        if (SeenCreature(v, e) is { } c)
        {
            var at = c.Position with { Y = (float)((double)c.Height + ShieldLift + c.Position.Y) };
            v.Set(ShieldSet, e.Frame, v.Pulled(at, 0f), ShieldHalf, ShieldHalf, ModeAlpha, (int)e.Size);
        }
    }

    // The creature a shield or the twisted master is drawn on: its target while in play, unless the view is that creature's own (seen from its eyes); null otherwise.
    // orig: MagicShield_Draw_, TMaster_Draw_ (spelleff.c)
    // C: the target (+0x74) in play (gMonster +8), then gPCCamFlag or gCamMan not the target
    private static Creature? SeenCreature(View v, Effect e) =>
        e.Target >= 0 && e.Target < CreatureTable.Slots && v.Context.Creatures[e.Target] is { InUse: not 0 } c
            && (v.Context.View.OwnCamera || v.Context.View.CameraMan != e.Target) ? c : null;

    // The twisted master: its own picture above its creature (its place lifted by its height and 256) at twice the picture's size, weighted by its size (60 to
    // 180 of 256).
    // orig: TMaster_Draw_ (spelleff.c); g_TMaster (efxgfx/tmaster.bmp), transVal the byte of (int)Size (__CHP), mode 5, alpha 255
    // C: a creature at death state 3 or more draws nothing (the rule half ends the effect: DrawnEffects)
    private static void Master(View v, Effect e)
    {
        if (SeenCreature(v, e) is { DeathState: < MasterDying } c)
        {
            var at = c.Position with { Y = (float)((double)c.Height + MasterLift + c.Position.Y) };
            var (width, height) = v.Context.MasterSize;
            v.Own(SceneSprite.TwistedMaster, v.Pulled(at, 0f), MasterTimes * width, MasterTimes * height, SceneSpriteBlend.Translucent, (byte)(int)e.Size / TransWeights);
        }
    }

    // The plasma: its bitmap from 768 in front of the camera, pulled 256, as wide as the bitmap's side times its rise over 128, weighted 0x30 of 256.
    // orig: Plasma_Draw_ (spelleff.c); a number below 0 draws nothing (its rule half ends it: DrawnEffects.Plasma); mode 5, alpha 255
    // C: the half-sizes are 0.0078125 * (w * scale) and h * scale * 0.0078125 in the x87's double (a power of two: no rounding between)
    private static void Plasma(View v, Effect e)
    {
        if (e.Extra < 0 || e.Extra >= v.Context.Plasmas.Count || Rain.ToView(v.Camera, e.Position).Z < PlasmaNearest)
        {
            return;
        }
        var bitmap = v.Context.Plasmas[e.Extra];
        var halfWidth = (float)((double)bitmap.Width * bitmap.Rise * PlasmaSizeShare);
        var halfHeight = (float)((double)bitmap.Height * bitmap.Rise * PlasmaSizeShare);
        v.Own(SceneSprite.Bitmap(e.Extra), v.Pulled(e.Position, PullLarge), halfWidth, halfHeight, SceneSpriteBlend.Translucent, PlasmaWeight / TransWeights);
    }

    // The blind spell: its picture at its place pulled 512.
    // orig: Blind_Draw_ (spelleff.c); set 0x37 at 650, mode 4
    private static void Blind(View v, Effect e) =>
        v.Set(BlindSet, e.Frame, v.Pulled(e.Position, PullDispel), BlindHalf, BlindHalf, ModeAlpha);

    // The gas ball of kind 90 once it hit: its picture at the tip pulled 256 while the frame is in the set.
    // orig: GasBall_Draw_ (spelleff.c); phase 1 and kind 90, set 0x19 at 1,024, mode 4, only when the frame is below the set's count
    private static void GasBall(View v, Effect e)
    {
        if (e.Phase == 1 && e.Kind == GasBallKind && e.Frame >= 0 && e.Frame < v.Seams.FrameCount(GasSet))
        {
            v.Set(GasSet, e.Frame, v.Pulled(Tip(e), PullLarge), GasHalf, GasHalf, ModeAlpha);
        }
    }

    // The fist: while it flies the fist glow at its body (the model is the walk's), once it hit its burst at the effect's place pulled 256.
    // orig: Fist_Draw_ (spelleff.c); phase not 1: fistAlpha at Size * Scale at the model's point; phase 1: set 0x1E at 1,024 pulled 256
    // C: UNCERTAIN: the model's point is a per-frame entry of the model's table (+0x10 of 28 bytes) that is not read: the body's place stands in
    private static void Fist(View v, Effect e)
    {
        if (e.Phase == 1)
        {
            v.Set(BurstSet, e.Frame, v.Pulled(e.Position, PullLarge), BurstHalf, BurstHalf, ModeAlpha);
        }
        else if (e.Body is { } body)
        {
            v.Glow(SceneGlow.Fist, v.Pulled(body.Position, 0f), e.Size * e.Scale);
        }
    }

    // The skull's glow at its body, pulled 256 once it hit.
    // orig: Skull_Draw_ (spelleff.c); skullAlpha at Scale * 768 at the model's point (UNCERTAIN as the fist's), pulled 256 in phase 1
    private static void Skull(View v, Effect e)
    {
        if (e.Body is { } body)
        {
            v.Glow(SceneGlow.Skull, v.Pulled(body.Position, e.Phase == 1 ? PullLarge : 0f), e.Scale * SkullGlowSize);
        }
    }

    // The disc's or sphere's glow at its body: the disc (phase 0) at Size, the opened sphere only while its model frame is below 10.
    // orig: CSphere_Draw_ (spelleff.c); discGlow at Size; DrawnEffects.Sphere sets the size from _sphereAlphaSize by the frame
    private static void Sphere(View v, Effect e)
    {
        if (e.Body is { } body && (e.Phase == 0 || body.Frame < SphereGlowFrames))
        {
            v.Glow(SceneGlow.Disc, v.Pulled(body.Position, 0f), e.Size);
        }
    }

    // orig: CSphere_Draw_ (spelleff.c); the sphere's glow is drawn for model frames 0 to 9
    private const int SphereGlowFrames = 10;

    // The eye's glow at its body.
    // orig: Eyeball_Draw_ (spelleff.c); eyeGlow at 768 at the object's place
    private static void Eye(View v, Effect e)
    {
        if (e.Body is { } body)
        {
            v.Glow(SceneGlow.Eye, v.Pulled(body.Position, 0f), EyeGlow);
        }
    }

    // The nuke: phase 0 its blast picture with the nuke glow pulled 8 over it, phase 1 its ring (while its frame is not -1); at its body. A plain blast is drawn
    // at 768, a compressed one (the retail file's) at a scale of 3,072; a plain ring at 8 times its picture's size, a compressed one at 16 times its width.
    // orig: Nuke_Draw_ (spelleff.c); set 5 opaque and nukeGlow at 768; phase 1 set 6 opaque
    private static void Nuke(View v, Effect e)
    {
        if (e.Body is not { } body)
        {
            return;
        }
        if (e.Phase == 0)
        {
            if (v.Context.SetPicture(NukeBlastSet).Compressed)
            {
                v.TransAnim(NukeBlastSet, e.Frame, body.Position, NukeBlastScale, Middle, Middle);
            }
            else
            {
                v.Set(NukeBlastSet, e.Frame, v.Pulled(body.Position, 0f), NukeBlastHalf, NukeBlastHalf, ModeOpaque);
            }
            v.Glow(SceneGlow.Nuke, v.Pulled(body.Position, PullSmall), NukeGlowSize);
        }
        else if (e.Phase == 1 && e.Frame != -1)
        {
            var ring = v.Context.SetPicture(NukeRingSet);
            if (ring.Compressed)
            {
                v.TransAnim(NukeRingSet, e.Frame, body.Position, NukeRingScaleTimes * ring.Width, Middle, Middle);
            }
            else
            {
                v.Set(NukeRingSet, e.Frame, v.Pulled(body.Position, 0f), NukeRingTimes * ring.Width, NukeRingTimes * ring.Height, ModeOpaque);
            }
        }
    }
}

/// <summary>What the effects' draw halves read beside the effect: the sets' pictures, the twisted master's picture's size, the creatures, the view drawn for and the plasma bitmaps.</summary>
/// <param name="SetPicture">An effect-cache set's picture size and kind (<see cref="WalkEffectSeams.SetPicture"/>).</param>
/// <param name="MasterSize">The twisted master's picture's width and height (<c>g_TMaster</c>).</param>
/// <param name="Creatures">The creatures (<c>gMonster</c>): the shield and the twisted master are drawn on theirs.</param>
/// <param name="View">The view the frame drew for: its creature and whether its own camera is used (<c>gCamMan</c>, <c>gPCCamFlag</c>).</param>
/// <param name="Plasmas">The plasma bitmaps (<c>g_plasma_bitmaps</c>).</param>
// orig: DrawSpellEFX_ (efx.c); what the draw halves read beside the record
// new: the draw halves' inputs beside the effect, gathered
public sealed record EffectDrawContext(Func<int, EffectSetPicture> SetPicture, (int Width, int Height) MasterSize, CreatureTable Creatures, EffectView View,
    IReadOnlyList<PlasmaBitmap> Plasmas)
{
    /// <summary>The walk's: its effects' seams, creatures, last drawn view and plasma bitmaps.</summary>
    public static EffectDrawContext Of(WalkEffects effects) =>
        new(effects.Seams.SetPicture, effects.Seams.MasterPicture, effects.Creatures, effects.Drawn.View, effects.Table.Plasmas);
}

/// <summary>
/// One <c>DrawTransAnim_</c> call of a draw half: a compressed set's frame drawn at <paramref name="At"/>, as many of the original's screen pixels wide as its
/// picture's width times <paramref name="Scale"/> over the depth (at most three times the picture), anchored on the screen at <paramref name="AnchorX"/> of its width
/// and <paramref name="AnchorY"/> of its height (0.5: centred); index 0 see-through, at full light.
/// </summary>
/// <param name="At">The place, in the world (the draw half's pull already in it).</param>
/// <param name="Item">The set.</param>
/// <param name="Frame">The frame (already taken modulo the set's count).</param>
/// <param name="Scale">The call's scale.</param>
/// <param name="AnchorX">The call's anchor across.</param>
/// <param name="AnchorY">The call's anchor down.</param>
// orig: DrawTransAnim_ (spelleff.c)
// new: the call carried so that a renderer can place it and a test can compare it
public readonly record struct TransAnimDraw(Vec3 At, int Item, int Frame, float Scale, float AnchorX, float AnchorY)
{
    // orig: DrawTransAnim_ (spelleff.c); the nearest depth it draws at (0x40C00000) and the most its scale enlarges a picture
    private const float Nearest = 6f, MostEnlarged = 3f;

    /// <summary>
    /// The sprite the call draws: the pixels' size at its depth turned back into the world by the original's main view (<see cref="Rain.ViewScale"/>), its
    /// centre moved up and across by its anchors; null when it is nearer than 6 or its picture is too small to show.
    /// </summary>
    // orig: DrawTransAnim_ (spelleff.c); Camera_ProjectVert3_ (camera.c); Trans_DrawScaledZ_ (trans.c)
    // C: s = scale / z, w = picture's width * s (three times the width above s 3), truncated; the left edge at x - w * ox, the top at y - h * oy; at light 31
    // C: the far limit (gViewDist * 1024) is the renderer's own draw range; the small view's halving (gWorldViewSize) does not apply to the walk's full view
    public SceneSprite? Sprite(CameraState camera, EffectSetPicture picture)
    {
        var depth = Rain.ToView(camera, At).Z;
        if (!(depth >= Nearest))
        {
            return null;
        }
        // C: 1 / z and s are stored as floats; the products are chopped (__CHP)
        var s = (float)((double)Scale * (float)(1.0 / depth));
        var (width, height) = s > MostEnlarged ? (picture.Width * 3, picture.Height * 3) : ((int)(picture.Width * (double)s), (int)((double)s * picture.Height));
        if (width == 0 || height == 0)
        {
            return null;
        }
        // the pixels at the depth in world units, and the centre's offset from the anchor (right and up on the screen)
        var perPixel = depth / Rain.ViewScale;
        var (across, up) = ((0.5f - AnchorX) * width * perPixel, (AnchorY - 0.5f) * height * perPixel);
        var right = ModelAttachments.Turned(new Vec3(1f, 0f, 0f), camera.Orientation);
        var lift = ModelAttachments.Turned(new Vec3(0f, 1f, 0f), camera.Orientation);
        var centre = new SceneVec3(At.X + (right.X * across) + (lift.X * up), At.Y + (right.Y * across) + (lift.Y * up), At.Z + (right.Z * across) + (lift.Z * up));
        return new SceneSprite(centre, Item, Frame, width * perPixel, height * perPixel, SceneSpriteBlend.Opaque, OpaqueAlpha);
    }

    private const float OpaqueAlpha = 1f;
}

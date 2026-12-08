using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The effects that reach their target at once: lightning and the zap (re-aimed from caster to victim each frame, cut by the level and the models, building up
/// their spell on the victim while they last), the light beam, the flare, the portal and the scream.
/// </summary>
// new: the animate halves of spelleff.c, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersN
public sealed class BeamEffects(EffectTable effects, CreatureTable creatures, EffectSteering steering, IEffectSeams seams)
{
    // the emitters (jp_CreateEmitter_ kinds) and their updates
    private const int Move = 1, Turn = 2, Spin = 3, Stop = 4;

    // orig: Lightning_Animate_, Zap_Animate_, Flare_Animate_, Scream_Animate_ (spelleff.c); their emitters'
    // arguments (jp_CreateEmitter_'s): the steam lasts until the beam stops it; the scream's starts along the effect's direction
    private static readonly Particles.EmitterStart SteamEmitter = new(0x19, 0x58, Flags: Particles.EmitterFlags.Endless), SparkEmitter = new(3),
        FlareEmitter = new(0x10, 0x58), ScreamEmitter = new(14, 0x49, 0x2D);

    // the animated texture sets (FXC items)
    private const int LightningSet = 0x24, ZapSet = 0x1F, BeamSet = 0x21, FlareSet = 0x0F, PortalSet = 4;

    // the beams build up their spell at reach 0 with strength 2; the chest is three quarters up; a model cut a zap's travel 512 short of where it met
    private const float BuildReach = 0f, BuildStrength = 2f;
    private const double ZapMargin = -512.0;

    // orig: LightBeam_Animate_, Flare_Animate_, Portal_Animate_ (spelleff.c)
    // orig: LightBeam_Animate_ (spelleff.c)
    // the light beam's reach (28,672) and margin the flare's growth the portal's glow
    private const float BeamReach = 28672f, BeamMargin = -512f, FlareGrowth = 48f, PortalShare = 0.5f, PortalGlow = 255f;

    /// <summary>
    /// Lightning: re-aimed, cut by the level (steam where it ends in water) and turned toward the model it meets; it lasts its word +0x44 in ms. While it lasts it
    /// flickers, sparks (kind 2) and builds up its spell on the creature it meets (the machine with the rules).
    /// </summary>
    // orig: Lightning_Animate_ (spelleff.c); as the original behaves
    // C: the spin update hands the emitter the tip point, which the spark's set-up overwrote with the reversed heading on the first frame
    public void Lightning(Effect e, bool authority)
    {
        var length = seams.FrameCount(LightningSet);
        steering.Reaim(e);
        var tip = Steam(e, steering.LineHit(e));
        var from = e.Position;
        tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), from);
        var met = seams.ModelHit(e.Body, from, ref tip, e.Owner, e.Target, (short)e.Flags, out _);
        if (met != -1)
        {
            var line = VectorMath.Delta(from, tip);
            e.Travel = (float)VectorMath.Magnitude(line);
            if (X87.Above(0.0, e.Travel))
            {
                e.Travel = 0f;
            }
            e.Direction = VectorMath.Normalized(line);
        }
        if (Expired(e, tip, stopsSpark: true))
        {
            return;
        }
        if (e.Phase == 0)
        {
            if (e.Kind == 2)
            {
                e.Aux0 = seams.Emit(SparkEmitter, tip);
                tip = VectorMath.Negated(e.Direction);
                seams.UpdateEmitter(e.Aux0, Turn, tip, tip);
            }
            e.Frame = 0;
            e.Phase = 1;
        }
        else if (e.Phase != 1)
        {
            return;
        }
        e.State = EffectState.Alive;
        seams.UpdateEmitter(e.Aux0, Spin, tip, VectorMath.Negated(e.Direction));
        BuildUp(e, met, authority);
        Flicker(e, length);
    }

    /// <summary>
    /// The zap: as lightning, but a model it meets cuts its travel 512 short of the place met, and it has no sparks.
    /// </summary>
    // orig: Zap_Animate_ (spelleff.c); as the original behaves
    public void Zap(Effect e, bool authority)
    {
        steering.Reaim(e);
        var tip = Steam(e, steering.LineHit(e));
        var from = e.Position;
        tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), from);
        var wanted = tip;
        var met = seams.ModelHit(e.Body, from, ref tip, e.Owner, e.Target, (short)e.Flags, out _);
        if (met != -1)
        {
            CutTravel(e, wanted, tip, ZapMargin);
        }
        if (Expired(e, tip, stopsSpark: false))
        {
            return;
        }
        if (e.Phase == 0)
        {
            e.Frame = 0;
            e.Phase = 1;
        }
        else if (e.Phase != 1)
        {
            return;
        }
        e.State = EffectState.Alive;
        BuildUp(e, met, authority);
        Flicker(e, seams.FrameCount(ZapSet));
    }

    // orig: Lightning_Animate_, Zap_Animate_ (spelleff.c); steam where the beam ends in water (EFX_Line_Collide_'s mark), else none
    private Vec3 Steam(Effect e, int line)
    {
        var tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), e.Position);
        if ((line & EffectSteering.LiquidHit) != 0)
        {
            if (e.Aux1 == 0)
            {
                e.Aux1 = seams.Emit(SteamEmitter, tip);
            }
            else
            {
                seams.UpdateEmitter(e.Aux1, Move, tip, default);
            }
        }
        else if (e.Aux1 != 0)
        {
            seams.UpdateEmitter(e.Aux1, Stop, default, default);
            e.Aux1 = 0;
        }
        return tip;
    }

    // orig: Zap_Animate_, LightBeam_Animate_ (spelleff.c); the travel cut by how far the model stopped the line, less a margin, not below 0
    private static void CutTravel(Effect e, Vec3 wanted, Vec3 reached, double margin)
    {
        var cut = VectorMath.Delta(reached, wanted);
        e.Travel = (float)(e.Travel - (VectorMath.Magnitude(cut) + margin));
        if (X87.Above(0.0, e.Travel))
        {
            e.Travel = 0f;
        }
    }

    // orig: Lightning_Animate_, Zap_Animate_ (spelleff.c); the beam's time (+0x44) runs out by the frame's ms: its emitters stop and it ends
    private bool Expired(Effect e, Vec3 tip, bool stopsSpark)
    {
        if (e.Word44 > effects.FrameMs)
        {
            e.Word44 -= effects.FrameMs;
            return false;
        }
        if (stopsSpark)
        {
            seams.UpdateEmitter(e.Aux0, Stop, tip, tip);
        }
        seams.UpdateEmitter(e.Aux1, Stop, tip, tip);
        if (stopsSpark)
        {
            e.Aux0 = 0;
        }
        e.Aux1 = 0;
        e.State = EffectState.Destroy;
        e.Spell = -1;
        e.Word44 = 0;
        return true;
    }

    // orig: Lightning_Animate_, Zap_Animate_ (spelleff.c); the spell builds up on the creature met, at its chest
    private void BuildUp(Effect e, int met, bool authority)
    {
        if (met < 0 || !authority)
        {
            return;
        }
        var c = creatures[met];
        var chest = c.Position with { Y = (float)(c.Height * Creature.ChestShare + c.Position.Y) };
        seams.AccumulateSpell(e.Spell, e.Owner, met, chest, BuildReach, BuildStrength);
    }

    // orig: Lightning_Animate_, Zap_Animate_ (spelleff.c); one frame of the beam's set each game frame, looping
    private static void Flicker(Effect e, int length)
    {
        e.Frame++;
        if (e.Frame >= length)
        {
            e.Frame = 0;
        }
    }

    /// <summary>The light beam: 28,672 units long, cut by the level and short of a model it meets; it flickers through its set.</summary>
    // orig: LightBeam_Animate_ (spelleff.c); as the original behaves
    // C: its spell lands through the frame (its state is held at 0 here, so it never does unless another half raises it)
    public void LightBeam(Effect e)
    {
        var length = seams.FrameCount(BeamSet);
        e.Travel = BeamReach;
        steering.LineHit(e);
        var from = e.Position;
        var tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), from);
        var wanted = tip;
        seams.ModelHit(e.Body, from, ref tip, e.Owner, e.Target, (short)e.Flags, out var hit);
        if (hit)
        {
            CutTravel(e, wanted, tip, BeamMargin);
        }
        if (e.Phase == 0)
        {
            e.Frame = 0;
            e.Phase = 1;
        }
        else if (e.Phase != 1)
        {
            return;
        }
        e.State = EffectState.Alive;
        Flicker(e, length);
    }

    /// <summary>The flare goes off at its tip at once (its spell lands there, the machine with the rules), then grows by 48 a tick as it plays its set at double speed.</summary>
    // orig: Flare_Animate_ (spelleff.c); as the original behaves
    public void Flare(Effect e, bool authority)
    {
        if (e.Phase == 0)
        {
            e.State = EffectState.Hit;
            e.Phase = 1;
            e.Frame = 0;
            e.Size = 32f;
            var tip = VectorMath.Sum(VectorMath.Scale(e.Direction, e.Travel), e.Position);
            e.Aux0 = seams.Emit(FlareEmitter, tip);
            if (e.Spell != -1)
            {
                if (authority)
                {
                    seams.LandSpell(e.Spell, e.Owner, e.Target, tip);
                }
                e.Spell = -1;
            }
        }
        else if (e.Phase == 1)
        {
            var length = seams.FrameCount(FlareSet);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Frame += 2;
                e.Size = (float)((double)e.Size + FlareGrowth);
                if (e.Frame >= length)
                {
                    e.State = EffectState.Destroy;
                    e.Frame = 0;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// The portal swirls (its set looped) and brightens over its first two seconds (to 255); after three seconds its spell lands at its place (the machine with
    /// the rules); after six it ends.
    /// </summary>
    // orig: Portal_Animate_ (spelleff.c); as the original behaves
    // C: its clock (+0x58) and its brightness are compared on their bits (signed compares)
    public void Portal(Effect e, bool authority)
    {
        var length = seams.FrameCount(PortalSet);
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Frame++;
            if (e.Frame >= length)
            {
                e.Frame = 0;
            }
        }
        var glow = (float)((double)e.Length * PortalShare);
        e.Size = X87.BitsAbove(glow, 1f) ? PortalGlow : (float)((double)glow * PortalGlow);
        e.Length = (float)((double)effects.FrameSeconds + e.Length);
        if (X87.BitsAbove(e.Length, 3f) && e.Spell != -1)
        {
            if (authority)
            {
                seams.LandSpell(e.Spell, e.Owner, e.Target, e.Position);
            }
            e.Spell = -1;
        }
        if (X87.BitsAbove(e.Length, 6f))
        {
            e.State = EffectState.Destroy;
        }
    }

    /// <summary>The scream: its emitter follows the re-aimed beam for eight seconds, then stops and the effect ends.</summary>
    // orig: Scream_Animate_ (spelleff.c); as the original behaves
    public void Scream(Effect e)
    {
        if (e.Phase == 0)
        {
            e.Aux0 = seams.Emit(ScreamEmitter, e.Position, e.Direction);
            e.Phase = 1;
        }
        e.Length = (float)((double)effects.FrameSeconds + e.Length);
        steering.Reaim(e);
        seams.UpdateEmitter(e.Aux0, Move, e.Position, default);
        seams.UpdateEmitter(e.Aux0, Turn, default, e.Direction);
        if (!X87.BitsBelow(e.Length, ScreamTime))
        {
            seams.UpdateEmitter(e.Aux0, Stop, e.Direction, e.Direction);
            e.Aux0 = 0;
            e.State = EffectState.Destroy;
        }
    }

    private const float ScreamTime = 8f;
}

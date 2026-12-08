using WW.Core.Creatures;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The effects whose life is their animation: explosions, blood, dispelling, blinding, the exploding barrel and crate, the magic shield's and the twisted master's
/// glow, the freeze and the butterflies. Each advances its frame by the frame's whole ticks of 100 ms against the length of its animated texture set, and ends
/// when the set has played (some once, some after a count), or by a timer.
/// </summary>
// new: the animate halves of spelleff.c, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersN
public sealed class FramedEffects(EffectTable effects, CreatureTable creatures, IEffectSeams seams)
{
    // the animated texture sets (FXC items) the effects play
    private const int FlameSet = 0x22, BlastSet = 0x33, RockSet = 0x34, IceSet = 0x35, BloodBathSet = 0x36, BloodBathOtherSet = 0x37, DispelGlowSet = 0x0E,
        DispelFadeSet = 0x1E, BlindSet = 0x37, ShieldSet = 0x29;

    // orig: MagicShield_Animate_, TMaster_Animate_ (spelleff.c)
    // the timers' constants: the magic shield's and the twisted master's whole time, and what a game frame takes off
    private const float ShieldTime = 60f, TwistedTime = 300f, TimeDecrement = 0.0625f;

    // the emitters these kinds start (jp_CreateEmitter_'s first argument)
    private const int BlastKindCrate = 80;

    // orig: Blind_Animate_, Freeze_Animate_ (spelleff.c); their jp_CreateEmitter_ arguments
    private static readonly Particles.EmitterStart BlindEmitter = new(10), FreezeEmitter = new(15, 1);

    /// <summary>The flame explosion plays its set once and ends.</summary>
    // orig: FL_Explosion_Animate_ (spelleff.c); as the original behaves
    public void FlameExplosion(Effect e) => PlayOnce(e, seams.FrameCount(FlameSet));

    /// <summary>The fireball's explosion: its set is played through every tick; it ends at the end of the set (counting on with the frame back at 0).</summary>
    // orig: FB_Explosion_Animate_ (spelleff.c); as the original behaves
    public void FireballExplosion(Effect e) => PlayThrough(e, seams.FrameCount(BlastSet));

    /// <summary>The star explosion, as the fireball's.</summary>
    // orig: Star_Explosion_Animate_ (spelleff.c); as the original behaves
    public void StarExplosion(Effect e) => PlayThrough(e, seams.FrameCount(BlastSet));

    /// <summary>The earth explosion: the flame's set, played through.</summary>
    // orig: ER_Explosion_Animate_ (spelleff.c); as the original behaves
    public void EarthExplosion(Effect e) => PlayThrough(e, seams.FrameCount(FlameSet));

    /// <summary>The rock storm's explosion, played through.</summary>
    // orig: RockStorm_ExpAnim_ (spelleff.c); as the original behaves
    public void RockStormExplosion(Effect e) => PlayThrough(e, seams.FrameCount(RockSet));

    /// <summary>The ice storm's explosion, played through.</summary>
    // orig: IceStorm_ExpAnim_ (spelleff.c); as the original behaves
    public void IceStormExplosion(Effect e) => PlayThrough(e, seams.FrameCount(IceSet));

    /// <summary>The blood bath's explosion (kind 76 its own set, the other kind the blind's), played through.</summary>
    // orig: BloodBath_ExpAnim_ (spelleff.c); as the original behaves
    public void BloodBathExplosion(Effect e) => PlayThrough(e, seams.FrameCount(e.Kind == 76 ? BloodBathSet : BloodBathOtherSet));

    /// <summary>A spurt of blood plays its kind's set once and ends; a kind without a set does nothing.</summary>
    // orig: Blood_Animate_ (spelleff.c); as the original behaves
    public void Blood(Effect e)
    {
        int? set = e.Kind switch { 29 => 7, 30 => 8, 31 => 8, 34 => 9, 35 => 10, 42 => 11, _ => null };
        if (set is { } item)
        {
            PlayOnce(e, seams.FrameCount(item));
        }
    }

    // orig: FL_Explosion_Animate_, Blood_Animate_ (spelleff.c); the set played once: at its end the frame goes back to 0 and the effect ends
    private void PlayOnce(Effect e, int length)
    {
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Frame++;
            if (e.Frame >= length)
            {
                e.State = EffectState.Destroy;
                e.Frame = 0;
                return;
            }
        }
    }

    // orig: FB_Explosion_Animate_ (spelleff.c) and kin; the set played through: at its end the effect ends, and the remaining ticks play on from 0
    private void PlayThrough(Effect e, int length)
    {
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Frame++;
            if (e.Frame >= length)
            {
                e.State = EffectState.Destroy;
                e.Frame = 0;
            }
        }
    }

    // orig: MagicShield_Animate_ (spelleff.c); the set looped: at its end the frame goes back to 0
    private void Loop(Effect e, int length)
    {
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Frame++;
            if (e.Frame >= length)
            {
                e.Frame = 0;
            }
        }
    }

    /// <summary>
    /// Dispelling glows (its set played over and over; past three times it lands its spell and fades), then fades (its fading set once, then it ends).
    /// </summary>
    // orig: Dispell_Animate_ (spelleff.c); as the original behaves
    public void Dispel(Effect e)
    {
        if (e.Phase == 0)
        {
            var length = seams.FrameCount(DispelGlowSet);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Frame++;
                if (e.Frame >= length)
                {
                    e.Frame = 0;
                    e.Extra++;
                }
            }
            if (e.Extra > 3)
            {
                e.State = EffectState.Hit;
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1)
        {
            PlayOnce(e, seams.FrameCount(DispelFadeSet));
        }
    }

    /// <summary>The blinding flash: first it lands its spell on the spot (the machine with the rules) and starts its sparkle; then it plays its set through and ends.</summary>
    // orig: Blind_Animate_ (spelleff.c); as the original behaves
    // C: the set is looked up before the phase is read; the sparkle's handle is not kept
    public void Blind(Effect e, bool authority)
    {
        var length = seams.FrameCount(BlindSet);
        if (e.Phase == 0)
        {
            LandHere(e, authority);
            _ = seams.Emit(BlindEmitter, e.Position);
            e.Phase = 1;
        }
        else if (e.Phase == 1)
        {
            PlayThrough(e, length);
        }
    }

    /// <summary>Freezing: on a target in play it moves onto the target, starts its frost and lands its spell (the machine with the rules); it then ends at once.</summary>
    // orig: Freeze_Animate_ (spelleff.c); as the original behaves
    public void Freeze(Effect e, bool authority)
    {
        if (e.Target < 0 || creatures[e.Target].InUse == 0)
        {
            return;
        }
        if (e.Phase == 0)
        {
            var p = creatures[e.Target].Position;
            e.Position = new Vec3(X87.LoadStore(p.X), X87.LoadStore(p.Y), X87.LoadStore(p.Z));
            e.Aux0 = seams.Emit(FreezeEmitter, e.Position);
            e.Phase = 1;
            LandHere(e, authority);
        }
        e.State = EffectState.Destroy;
    }

    // orig: Blind_Animate_, Freeze_Animate_ (spelleff.c); their own SpellCollide_ call at the effect's place, once
    private void LandHere(Effect e, bool authority)
    {
        if (authority && e.Spell != -1)
        {
            seams.LandSpell(e.Spell, e.Owner, e.Target, e.Position);
            e.Spell = -1;
        }
    }

    /// <summary>The butterflies end at once.</summary>
    // orig: Butflow_Animate_ (spelleff.c); as the original behaves
    public static void Butterflies(Effect e)
    {
        e.Frame = 0;
        e.State = EffectState.Destroy;
    }

    /// <summary>
    /// An exploding barrel or crate plays its model's frames (crate for kind 80) by the ticks; at the last frame it stops there and ends.
    /// </summary>
    // orig: ExplodingModel_Animate_ (spelleff.c); as the original behaves: the model's frame count is its word +0x84
    public void ExplodingModel(Effect e)
    {
        var last = seams.ModelFrames(e.Kind == BlastKindCrate ? EffectModelKind.Crate : EffectModelKind.Barrel).Last;
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Body!.Frame++;
            if (e.Body.Frame > last)
            {
                e.Body.Frame = last;
                e.State = EffectState.Destroy;
                return;
            }
        }
    }

    /// <summary>
    /// The magic shield glows (its set looped), brightening over its first three seconds (its size up to 240), and ends when its time (60, less 0.0625 a frame)
    /// runs out.
    /// </summary>
    // orig: MagicShield_Animate_ (spelleff.c); as the original behaves
    // C: the brightness is compared with 1 on its bits (a signed compare)
    public void MagicShield(Effect e)
    {
        Loop(e, seams.FrameCount(ShieldSet));
        var rise = (float)((ShieldTime - (double)e.Length) * Third);
        e.Size = X87.BitsAbove(rise, 1f) ? FullGlow : (float)((double)rise * FullGlow);
        CountDown(e);
    }

    /// <summary>
    /// The twisted master's glow: while its caster is in play and not dying it rises over its first three seconds (to 180), then pulses between 60 and 180 at 150
    /// a second; it ends when its time (300, less 0.0625 a frame) runs out or its caster is gone.
    /// </summary>
    // orig: TMaster_Animate_ (spelleff.c); as the original behaves
    // C: the pulse bounces off 180 and 60 in a loop on the bits of the sum; a NaN step would bounce for ever, as in the original
    public void TwistedMaster(Effect e)
    {
        if (e.Owner == -1 || creatures[e.Owner].InUse == 0 || creatures[e.Owner].DeathState >= 3)
        {
            e.State = EffectState.Destroy;
            return;
        }
        var rise = (float)((TwistedTime - (double)e.Length) * Third);
        if (!X87.BitsAbove(rise, 1f) && rise != 1f)
        {
            e.Size = (float)((double)rise * TwistedTop);
            e.Scale = -1f;
        }
        else
        {
            var step = (float)((double)effects.FrameSeconds * PulseSpeed * e.Scale);
            while (true)
            {
                var size = (float)((double)step + e.Size);
                if (X87.BitsAbove(size, TwistedTop))
                {
                    e.Size = TwistedTop;
                    step = (float)(TwistedTop - ((double)step + e.Size));
                    e.Scale = -1f;
                }
                else if (X87.BitsBelow(size, TwistedBottom))
                {
                    e.Size = TwistedBottom;
                    step = (float)(TwistedBottom - ((double)step + e.Size));
                    e.Scale = 1f;
                }
                else
                {
                    e.Size = size;
                    break;
                }
            }
        }
        CountDown(e);
    }

    // orig: MagicShield_Animate_, TMaster_Animate_ (spelleff.c)
    // orig: MagicShield_Animate_ (spelleff.c)
    // the glows' constants
    private const float Third = 0.33333334f, FullGlow = 240f, TwistedTop = 180f, PulseSpeed = 150f, TwistedBottom = 60f;

    // orig: MagicShield_Animate_, TMaster_Animate_ (spelleff.c); the timer: it ends when not above 0 (NaN keeps it)
    private static void CountDown(Effect e)
    {
        e.Length = (float)(e.Length - (double)TimeDecrement);
        if (!X87.Below(0.0, e.Length))
        {
            e.State = EffectState.Destroy;
        }
    }
}

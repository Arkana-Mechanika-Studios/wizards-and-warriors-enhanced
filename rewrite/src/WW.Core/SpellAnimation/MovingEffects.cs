using WW.Core.Creatures;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The effects that fly at their target: each frame their travel grows by the frame's share of their speed, they step, home on the target's chest and test the
/// step against the world; on a hit they land their spell and play their ending.
/// </summary>
// new: the animate halves of spelleff.c, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersN
public sealed class MovingEffects(EffectTable effects, CreatureTable creatures, EffectSteering steering, GameRandom random, IEffectSeams seams)
{
    private const double MsToSeconds = 0.001;

    // the emitters (jp_CreateEmitter_) and bursts (CreateEmitter_) the flights start
    private const int SparkBurst = 0x1E, EmitterStop = 4, EmitterMove = 1;

    // orig: MMissile_Animate_, Skull_Animate_ (spelleff.c); their jp_CreateEmitter_ arguments
    private static readonly Particles.EmitterStart MissileTrail = new(0x11, 0x59, 0x5A, 0x5B), MissileSpark = new(0x12, 0x59, 0x5A, 0x5B),
        SkullTrail = new(0x1C, 0x49, 0x4D), SkullBurst = new(0x1D, 0x4D);

    // the animated texture sets (FXC items)
    private const int MissileSet = 0x23, FadeSet = 0x1E, SparkSet = 0x1D, SpikeFlightSet = 0x1B, SpikeEndSet = 0x22, LightFlightSet = 0x15, LightEndSet = 0x16,
        NukeFlightSet = 5, NukeEndSet = 6;

    // orig: MMissile_Animate_ (spelleff.c) and the other flights; their shared start: travel += ms x 0.001 x speed, then MobileReCalcEndPoints_ and
    // Spell_Track_ with the default cone
    private void Fly(Effect e)
    {
        e.Travel = (float)(effects.FrameMs * MsToSeconds * e.Speed + e.Travel);
        EffectSteering.Step(e);
        steering.Track(e, EffectSteering.UseDefaultCone);
    }

    /// <summary>The magic missile flies with a trail; on a hit it sparks and plays its set once.</summary>
    // orig: MMissile_Animate_ (spelleff.c); as the original behaves
    public void MagicMissile(Effect e)
    {
        var length = seams.FrameCount(MissileSet);
        if (e.Phase == 0)
        {
            if (e.Aux0 == 0)
            {
                e.Aux0 = seams.Emit(MissileTrail, e.Position);
            }
            Fly(e);
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            if (steering.MoveHit(e) != 0)
            {
                e.State = EffectState.Hit;
                e.Phase = 1;
                _ = seams.Emit(MissileSpark, e.Position);
                seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
                e.Aux0 = 0;
            }
        }
        else if (e.Phase == 1)
        {
            PlayOnce(e, length);
        }
    }

    /// <summary>The burning ball flies; on a hit it collapses into its falling model (1,024 units lower) and ends when its frames have run down.</summary>
    // orig: Burn_Animate_ (spelleff.c); as the original behaves
    public void Burn(Effect e)
    {
        if (e.Phase == 0)
        {
            Fly(e);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                seams.AnimateTextures(e.Body!);
            }
            if (steering.MoveHit(e) != 0)
            {
                e.State = EffectState.Hit;
                e.Phase = 1;
                e.Frame = seams.StartCollapse(e.Body!) - 1;
                e.Body!.Position = e.Body.Position with { Y = (float)(e.Body.Position.Y + CollapseDrop) };
            }
        }
        else if (e.Phase == 1)
        {
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                seams.AnimateTextures(e.Body!);
                if (e.Frame <= 0)
                {
                    e.State = EffectState.Destroy;
                    e.Frame = 0;
                    return;
                }
                e.Frame--;
            }
        }
    }

    // orig: Burn_Animate_ (spelleff.c); the collapsing burn drops by this much
    private const double CollapseDrop = -1024.0;

    /// <summary>The fist flies, its model looping and its size shrinking by 64 a tick to 512 at least; on a hit it fades out.</summary>
    // orig: Fist_Animate_ (spelleff.c); as the original behaves
    // C: the size's floor is tested on its bits (a signed compare)
    public void Fist(Effect e)
    {
        if (e.Phase == 0)
        {
            Fly(e);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Body!.Frame++;
                LoopModel(e, EffectModelKind.Fist);
                e.Size = (float)((double)e.Size + FistShrink);
                if (X87.BitsBelow(e.Size, FistFloor))
                {
                    e.Size = FistFloor;
                }
            }
            if (steering.MoveHit(e) != 0)
            {
                e.State = EffectState.Hit;
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1)
        {
            PlayOnce(e, seams.FrameCount(FadeSet));
        }
    }

    // orig: Fist_Animate_ (spelleff.c); the fist's shrinking a tick and its smallest size
    private const float FistShrink = -64f;
    private const float FistFloor = 512f;

    // orig: Fist_Animate_, Skull_Animate_, CSphere_Animate_ (spelleff.c)
    // a model's frames looped: past the last, back to the first
    private void LoopModel(Effect e, EffectModelKind model, bool second = false)
    {
        var (first, last) = seams.ModelFrames(model, second);
        if (last < e.Body!.Frame)
        {
            e.Body.Frame = first;
        }
    }

    /// <summary>The skull flies with a trail, its model looping; on a hit it bursts, swells to three times its size and shrinks away.</summary>
    // orig: Skull_Animate_ (spelleff.c); as the original behaves
    // C: the shrinking scale is compared before its store is rounded (fst, then fcomp of the register)
    public void Skull(Effect e)
    {
        if (e.Phase == 0)
        {
            e.Travel = (float)(effects.FrameMs * MsToSeconds * e.Speed + e.Travel);
            if (e.Aux0 == 0)
            {
                e.Aux0 = seams.Emit(SkullTrail, e.Position);
            }
            EffectSteering.Step(e);
            steering.Track(e, EffectSteering.UseDefaultCone);
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            e.Body!.Frame++;
            LoopModel(e, EffectModelKind.Skull);
            if (steering.MoveHit(e) != 0)
            {
                seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
                _ = seams.Emit(SkullBurst, e.Position);
                e.Aux0 = 0;
                e.State = EffectState.Hit;
                e.Phase = 1;
                e.Extra = 0;
            }
            e.Scale = 1f;
        }
        else if (e.Phase == 1)
        {
            if (e.Extra == 0)
            {
                e.Scale = (float)(e.Scale + 0.3);
                if (X87.BitsAbove(e.Scale, 3f))
                {
                    e.Extra = 1;
                }
                return;
            }
            var scale = e.Scale + -0.3;
            e.Scale = (float)scale;
            if (!X87.AboveOrEqual(scale, 0.1))
            {
                e.State = EffectState.Destroy;
                e.Scale = 0.1f;
            }
        }
    }

    /// <summary>
    /// The sphere flies as a disc growing to full size (768); on a hit it opens into the sphere's model (its first frames), then plays its second frames twice as
    /// fast while it shrinks away.
    /// </summary>
    // orig: CSphere_Animate_ (spelleff.c); as the original behaves
    // C: the shrinking scale is compared before its store is rounded; the growing scale's cap is tested on its bits
    public void Sphere(Effect e)
    {
        switch (e.Phase)
        {
            case 0:
                Fly(e);
                for (var tick = 0; tick < effects.FrameCount; tick++)
                {
                    e.Body!.Frame++;
                    LoopModel(e, EffectModelKind.Disc);
                    seams.AnimateTextures(e.Body);
                    Grow(e);
                    e.Size = (float)((double)e.Scale * DiscSize);
                }
                if (steering.MoveHit(e) != 0)
                {
                    seams.SetModel(e.Body!, EffectModelKind.Sphere);
                    e.Body!.Frame = seams.ModelFrames(EffectModelKind.Sphere).First;
                    e.Phase = 1;
                    e.State = EffectState.Hit;
                }
                break;
            case 1:
                for (var tick = 0; tick < effects.FrameCount; tick++)
                {
                    seams.AnimateTextures(e.Body!);
                    e.Body!.Frame++;
                    Grow(e);
                    if (seams.ModelFrames(EffectModelKind.Sphere).Last < e.Body.Frame)
                    {
                        e.Phase = 2;
                        return;
                    }
                }
                break;
            case 2:
                for (var tick = 0; tick < effects.FrameCount; tick++)
                {
                    seams.AnimateTextures(e.Body!);
                    e.Body!.Frame += 2;
                    var scale = e.Scale + -0.05;
                    e.Scale = (float)scale;
                    if (!X87.Above(scale, 0.1))
                    {
                        e.State = EffectState.Destroy;
                        return;
                    }
                    LoopModel(e, EffectModelKind.Sphere, second: true);
                }
                break;
        }
    }

    // orig: CSphere_Animate_ (spelleff.c); the scale grows by 0.05 a tick up to 1
    private static void Grow(Effect e)
    {
        e.Scale = (float)(e.Scale + 0.05);
        if (X87.BitsAbove(e.Scale, 1f))
        {
            e.Scale = 1f;
        }
    }

    // orig: CSphere_Animate_ (spelleff.c); the disc's full size
    private const float DiscSize = 768f;

    /// <summary>The spark ball flickers (a random size of three and a random frame of four each frame) as it flies; on a hit it bursts and plays its set once.</summary>
    // orig: Sparkball_Animate_ (spelleff.c); as the original behaves: Random_(3) for the size (_sparkSizes), Random_(4) for the frame
    public void Sparkball(Effect e)
    {
        if (e.Phase == 0)
        {
            e.Size = random.Next(3) switch { 0 => 512f, 1 => 768f, _ => 1024f };
            e.Frame = random.Next(4);
            Fly(e);
            if (steering.MoveHit(e) != 0)
            {
                e.Phase = 1;
                e.Frame = 0;
                e.State = EffectState.Hit;
                e.Extra = 0;
                seams.Burst(SparkBurst, e.Position);
            }
            e.Scale = 1f;
        }
        else if (e.Phase == 1)
        {
            PlayOnce(e, seams.FrameCount(SparkSet));
        }
    }

    /// <summary>The spike ball flies, its set looping from frame 5; on a hit it plays its ending set once at size 128.</summary>
    // orig: Spikeball_Animate_ (spelleff.c); as the original behaves
    // C: the ending set is looked up before the phase is read
    public void Spikeball(Effect e)
    {
        var ending = seams.FrameCount(SpikeEndSet);
        if (e.Phase == 0)
        {
            Fly(e);
            var flight = seams.FrameCount(SpikeFlightSet);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Frame++;
                if (e.Frame >= flight)
                {
                    e.Frame = 5;
                }
            }
            if (steering.MoveHit(e) != 0)
            {
                e.State = EffectState.Hit;
                e.Frame = 0;
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1)
        {
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Size = 128f;
                e.Frame++;
                if (e.Frame >= ending)
                {
                    e.State = EffectState.Destroy;
                    e.Frame = 0;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// The eyeball flies, blinking now and then (one chance in 8 a tick to start: the lid closes over the blink's frames, then opens); on a hit it ends the next
    /// frame without landing a spell.
    /// </summary>
    // orig: Eyeball_Animate_ (spelleff.c); as the original behaves: its frame (+0x5C) is the blink's step, the blink frame a word of the graphic object
    public void Eyeball(Effect e)
    {
        if (e.Phase == 0)
        {
            Fly(e);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                var length = seams.BlinkLength();
                if (e.Frame == 0)
                {
                    if (random.Next(8) == 0)
                    {
                        e.Frame = 1;
                    }
                }
                else if (e.Frame == 1)
                {
                    e.Blink++;
                    if (e.Blink >= length)
                    {
                        e.Blink--;
                        e.Frame = 2;
                    }
                }
                else
                {
                    e.Blink--;
                    if (e.Blink <= 0)
                    {
                        e.Blink = 0;
                        e.Frame = 0;
                    }
                }
            }
            if (steering.MoveHit(e) != 0)
            {
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1)
        {
            e.State = EffectState.Destroy;
        }
    }

    /// <summary>The light grows to 512 before it sets off, flies with its set looping, and on a hit plays its ending set once.</summary>
    // orig: Light_Animate_ (spelleff.c); as the original behaves
    public void Light(Effect e)
    {
        switch (e.Phase)
        {
            case 0:
                for (var tick = 0; tick < effects.FrameCount; tick++)
                {
                    e.Size = (float)((double)e.Size + LightGrowth);
                    if (!X87.BitsBelow(e.Size, LightFull))
                    {
                        e.Phase = 1;
                        e.Size = LightFull;
                        return;
                    }
                }
                break;
            case 1:
                Fly(e);
                LoopSet(e, seams.FrameCount(LightFlightSet));
                if (steering.MoveHit(e) != 0)
                {
                    e.State = EffectState.Hit;
                    e.Frame = 0;
                    e.Phase = 2;
                }
                break;
            case 2:
                PlayOnce(e, seams.FrameCount(LightEndSet));
                break;
        }
    }

    // orig: Light_Animate_ (spelleff.c); the light's growth a tick and its full size
    private const float LightGrowth = 128f;
    private const float LightFull = 512f;

    /// <summary>The nuke flies with its set looping; on a hit it swells by 1 a tick and ends past 8 times or at the end of its ending set.</summary>
    // orig: Nuke_Animate_ (spelleff.c); as the original behaves
    public void Nuke(Effect e)
    {
        if (e.Phase == 0)
        {
            Fly(e);
            LoopSet(e, seams.FrameCount(NukeFlightSet));
            if (steering.MoveHit(e) != 0)
            {
                e.Scale = 1f;
                e.State = EffectState.Hit;
                e.Frame = 0;
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1)
        {
            var length = seams.FrameCount(NukeEndSet);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Frame++;
                if (e.Frame >= length)
                {
                    e.Frame = -1;
                }
                e.Scale = (float)(1.0 + e.Scale);
                if (X87.BitsAbove(e.Scale, 8f) || e.Frame == -1)
                {
                    e.State = EffectState.Destroy;
                    return;
                }
            }
        }
    }

    // orig: Light_Animate_, Nuke_Animate_ (spelleff.c); a set looped while flying
    private void LoopSet(Effect e, int length)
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

    /// <summary>A cloud of particles flies (kinds 85 to 88 start their emitter once) and on a hit lingers until its size runs out by the seconds, then stops its emitter.</summary>
    // orig: ParticleCloud_Animate_ (spelleff.c); as the original behaves: the emitter's style by kind (its jump table) is presentation's
    public void ParticleCloud(Effect e)
    {
        if (e.Phase == 0)
        {
            if (e.Extra == 0)
            {
                if (e.Kind is >= 85 and <= 88)
                {
                    e.Aux0 = seams.Emit(CloudEmitter, e.Position);
                }
                e.Extra = 1;
            }
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            Fly(e);
            if (steering.MoveHit(e) != 0)
            {
                e.Phase = 1;
            }
        }
        else if (e.Phase == 1 && Fade(e))
        {
            e.State = EffectState.Destroy;
            seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
            e.Aux0 = 0;
        }
    }

    // orig: ParticleCloud_Animate_ (spelleff.c); the size runs out by the frame's seconds: true when not above 0 (NaN lingers)
    private bool Fade(Effect e)
    {
        e.Size = (float)(e.Size - (double)effects.FrameSeconds);
        return !X87.Below(0.0, e.Size);
    }

    /// <summary>
    /// A gas ball flies with its emitter (kinds 89 to 92); on a hit it lands its spell and puffs (89 one puff, 91 and 92 another) at the target's place at its
    /// own height, or its own place; it then drifts on until its size runs out by the seconds. Kind 90 plays its set once, holding its last frame.
    /// </summary>
    // orig: GasBall_Animate_ (spelleff.c); as the original behaves. The cache lookups of the puffs' sets (FXC 0x58, 2, 1) are presentation's
    public void GasBall(Effect e)
    {
        if (e.Phase == 0)
        {
            if (e.Extra == 0)
            {
                if (e.Kind is >= 89 and <= 92)
                {
                    e.Aux0 = seams.Emit(GasEmitter with { Texture0 = 0x51 + e.Kind - 89 }, e.Position);
                }
                e.Extra = 1;
            }
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
            Fly(e);
            if (steering.MoveHit(e) == 0)
            {
                return;
            }
            e.Phase = 1;
            e.State = EffectState.Hit;
            var at = e.Position;
            if (e.Target >= 0 && creatures[e.Target].InUse != 0)
            {
                at = creatures[e.Target].Position with { Y = e.Position.Y };
            }
            Particles.EmitterStart? puff = e.Kind switch { 89 => GasPuff, 91 => GasCloud, 92 => GasCloud with { Texture0 = 1 }, _ => null };
            if (puff is { } kind)
            {
                _ = seams.Emit(kind, at);
            }
            return;
        }
        if (e.Phase != 1)
        {
            return;
        }
        // C: unlike the cloud, the gas ball drifts on at a size of exactly 0 (jbe): it stops only below 0
        e.Size = (float)(e.Size - (double)effects.FrameSeconds);
        if (X87.Above(0.0, e.Size))
        {
            seams.UpdateEmitter(e.Aux0, EmitterStop, default, default);
            e.Aux0 = 0;
            e.State = EffectState.Destroy;
            e.Frame = 0;
        }
        else
        {
            e.Travel = (float)(effects.FrameMs * MsToSeconds * e.Speed + e.Travel);
            EffectSteering.Step(e);
            seams.UpdateEmitter(e.Aux0, EmitterMove, e.Position, default);
        }
        if (e.Kind == 90)
        {
            var length = seams.FrameCount(GasSet);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Frame++;
                if (e.Frame >= length)
                {
                    e.Frame = length - 1;
                    return;
                }
            }
        }
    }

    private const int GasSet = 0x19;

    // orig: ParticleCloud_Animate_, GasBall_Animate_ (spelleff.c); their jp_CreateEmitter_ arguments (a gas ball's
    // first picture is 0x51 plus its kind's place from 89; the clouds' pictures by kind are presentation's: the first case's are passed)
    private static readonly Particles.EmitterStart CloudEmitter = new(12, 0x50, 0x4C), GasEmitter = new(13, 0x51), GasPuff = new(0x16, 0x58), GasCloud = new(0x17, 2);

    /// <summary>
    /// A cylinder of light grows (by 0.1 a tick to 0.6) and flies, its polygon model following and looping; after a hit it shrinks by 0.1 a tick and, below 0.6,
    /// bursts (its kind's burst) and ends.
    /// </summary>
    // orig: PCylinder_Animate_ (spelleff.c); as the original behaves
    // C: the shrinking scale is compared before its store is rounded; the model's frames wrap when they reach the last (not past it)
    public void Cylinder(Effect e)
    {
        var model = e.Model!;
        if (e.Phase == 0)
        {
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                double scale = e.Scale;
                if (!X87.AboveOrEqual(scale, CylinderFull))
                {
                    e.Scale = (float)(scale + 0.1);
                }
            }
            Fly(e);
            model.Position = e.Position;
            if (steering.MoveHit(e) != 0)
            {
                model.Position = e.Position;
                e.State = EffectState.Hit;
                e.Phase = 2;
            }
            var (first, last) = seams.ModelFrames(EffectModelKind.Cylinder);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                model.Frame++;
                if (last <= model.Frame)
                {
                    model.Frame = first;
                }
            }
        }
        else if (e.Phase == 2)
        {
            model.Position = new Vec3(X87.LoadStore(e.Position.X), e.Position.Y, e.Position.Z);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                var scale = e.Scale + -0.1;
                e.Scale = (float)scale;
                if (X87.AboveOrEqual(scale, CylinderFull))
                {
                    continue;
                }
                int? burst = e.Kind switch { 15 => 2, 52 => 0x15, 53 => 0x0F, 54 => 0x10, 55 => 0x14, 56 => 0x12, 57 => 0x13, 58 => 0x0E, 59 => 0x11, _ => null };
                if (burst is { } kind)
                {
                    seams.Burst(kind, e.Position);
                }
                e.State = EffectState.Destroy;
                return;
            }
        }
    }

    private const double CylinderFull = 0.6;

    /// <summary>The vomit flies with its set looping; on a hit kind 21 bursts into a spew (effect 35) at its place, and the effect ends the next frame.</summary>
    // orig: Vomit_Animate_ (spelleff.c); as the original behaves. Its set is looked up first (kind 21 its own, else 0x28); its identity matrix is presentation's
    public void Vomit(Effect e)
    {
        var length = seams.FrameCount(e.Kind == 21 ? 0x14 : 0x28);
        if (e.Phase == 0)
        {
            Fly(e);
            LoopSet(e, length);
            if (steering.MoveHit(e) == 0)
            {
                return;
            }
            e.Phase = 1;
            if (e.Kind == 21)
            {
                seams.StartEffect(Spew, e.Position, e.Position, -1, -1, -1, 0);
            }
        }
        else if (e.Phase == 1)
        {
            e.State = EffectState.Destroy;
        }
    }

    private const int Spew = 0x23;

    // orig: MMissile_Animate_ (spelleff.c) and kin; an ending set played once: at its end the frame goes back to 0 and the effect ends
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
}

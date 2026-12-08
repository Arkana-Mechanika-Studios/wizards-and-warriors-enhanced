namespace WW.Core.SpellAnimation;

/// <summary>Runs each effect's animate half by its kind's function (the call through the record's +0x48 pointer).</summary>
// orig: HandleSpellEFX_ (efx.c); its call through the Animate pointer, to the halves of spelleff.c that Effect_Create_ stores
public sealed class EffectAnimator(EffectTable effects, FramedEffects framed, MovingEffects moving, BeamEffects beams, ModelEffects models, FieldEffects fields,
    PlasmaEffects plasmas, BubbleEffects bubbles, IEffectSeams seams) : IEffectAnimator
{
    /// <inheritdoc/>
    public void Animate(Effect e)
    {
        var authority = effects.Authority;
        switch (e.Animation)
        {
            case EffectAnimation.FlameExplosion: framed.FlameExplosion(e); break;
            case EffectAnimation.FireballExplosion: framed.FireballExplosion(e); break;
            case EffectAnimation.StarExplosion: framed.StarExplosion(e); break;
            case EffectAnimation.EarthExplosion: framed.EarthExplosion(e); break;
            case EffectAnimation.RockStormExplosion: framed.RockStormExplosion(e); break;
            case EffectAnimation.IceStormExplosion: framed.IceStormExplosion(e); break;
            case EffectAnimation.BloodBathExplosion: framed.BloodBathExplosion(e); break;
            case EffectAnimation.Blood: framed.Blood(e); break;
            case EffectAnimation.Dispel: framed.Dispel(e); break;
            case EffectAnimation.Blind: framed.Blind(e, authority); break;
            case EffectAnimation.Freeze: framed.Freeze(e, authority); break;
            case EffectAnimation.Butterflies: FramedEffects.Butterflies(e); break;
            case EffectAnimation.ExplodingModel: framed.ExplodingModel(e); break;
            case EffectAnimation.MagicShield: framed.MagicShield(e); break;
            case EffectAnimation.TwistedMaster: framed.TwistedMaster(e); break;
            case EffectAnimation.MagicMissile: moving.MagicMissile(e); break;
            case EffectAnimation.Burn: moving.Burn(e); break;
            case EffectAnimation.Fist: moving.Fist(e); break;
            case EffectAnimation.Skull: moving.Skull(e); break;
            case EffectAnimation.Sphere: moving.Sphere(e); break;
            case EffectAnimation.Sparkball: moving.Sparkball(e); break;
            case EffectAnimation.Spikeball: moving.Spikeball(e); break;
            case EffectAnimation.Eyeball: moving.Eyeball(e); break;
            case EffectAnimation.Light: moving.Light(e); break;
            case EffectAnimation.Nuke: moving.Nuke(e); break;
            case EffectAnimation.Vomit: moving.Vomit(e); break;
            case EffectAnimation.ParticleCloud: moving.ParticleCloud(e); break;
            case EffectAnimation.GasBall: moving.GasBall(e); break;
            case EffectAnimation.Cylinder: moving.Cylinder(e); break;
            case EffectAnimation.Lightning: beams.Lightning(e, authority); break;
            case EffectAnimation.Zap: beams.Zap(e, authority); break;
            case EffectAnimation.LightBeam: beams.LightBeam(e); break;
            case EffectAnimation.Flare: beams.Flare(e, authority); break;
            case EffectAnimation.Portal: beams.Portal(e, authority); break;
            case EffectAnimation.Scream: beams.Scream(e); break;
            case EffectAnimation.BlessCross: models.BlessCross(e); break;
            case EffectAnimation.Circle: models.Circle(e); break;
            case EffectAnimation.Uncircle: models.Uncircle(e); break;
            case EffectAnimation.Collapse: models.Collapse(e); break;
            case EffectAnimation.FireWall: fields.FireWall(e, authority); break;
            case EffectAnimation.FireDrop: fields.FireDrop(e, authority); break;
            case EffectAnimation.Swarm: fields.Swarm(e, authority); break;
            case EffectAnimation.Pixie: fields.Pixie(e, authority); break;
            case EffectAnimation.Vortex: fields.Vortex(e, authority); break;
            case EffectAnimation.Plasma: plasmas.Animate(e); break;
            case EffectAnimation.Bubbles: bubbles.Animate(e); break;
            case EffectAnimation.Elsewhere:
                seams.AnimateElsewhere(e);
                break;
            case EffectAnimation.None or EffectAnimation.Firebird or EffectAnimation.Idle:
                break;
        }
    }
}

using WW.Core.Collision;
using WW.Core.Particles;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The fire ball's draw, rule half: each time it is drawn it starts a fire emitter behind it (which draws the game's random numbers). Its caller, the particle
/// trails' draw (<c>DrawParticleEffects_</c>), is not ported: nothing calls this yet. The model and the glow sprite are presentation's.
/// </summary>
// orig: Fireball_Draw_ (spelleff.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersE
public sealed class FireballTrail(IEffectSeams seams)
{
    // orig: Fireball_Draw_ (spelleff.c); jp_CreateEmitter_'s arguments: type 0x13, set 0x58, no flags, scale 1
    private const int FireType = 0x13, FireSet = 0x58;

    // orig: Fireball_Draw_ (spelleff.c); the constants: 512.0 and -200.0 added to y, the direction scaled by 768.0
    private const double Raise = 512.0;
    private const float Drop = -200f, Back = 768f;

    /// <summary>Starts the fire emitter at the fire ball's place raised 512 and drawn back 768 along its direction, then lowered 200; the emitter's handle.</summary>
    /// <param name="place">The fire ball's object's place (+8).</param>
    /// <param name="direction">The object's direction (+0x44).</param>
    // orig: Fireball_Draw_ (spelleff.c); as the original behaves. The emitter has no direction of its own (s_nullvec)
    // orig: VectorScale_ (mathlib.c); C# (VectorMath.Scale)
    // C: the height is added in extended precision and stored; each difference is rounded to a float
    public int Start(Vec3 place, Vec3 direction)
    {
        var raised = place with { Y = (float)(place.Y + Raise) };
        var at = VectorMath.Delta(VectorMath.Scale(direction, Back), raised);
        at = at with { Y = (float)((double)at.Y + Drop) };
        return seams.Emit(new EmitterStart(FireType, FireSet), at);
    }
}

using WW.Core.Collision;

namespace WW.Core.Particles;

/// <summary>A prop's particle effect: its own emitter and its own particles.</summary>
/// <param name="Emitter">Its emitter, never in the emitters' table.</param>
/// <param name="Pool">Its particles, as many as its type holds.</param>
// orig: PropEFX_CreateEmitter_ (propefx.c); a slot of _s_EffectList (28 bytes: +0x0C emitter, +0x10 particles, +0x14 free one)
public sealed record PropEffect(Emitter Emitter, ParticlePool Pool);

/// <summary>
/// The props' particle effects (256 slots): a prop that burns or bubbles starts one with the level and keeps it; while it is on it spawns every frame, drawing
/// the game's random numbers as the emitters do. Its emitter lasts: its life is 1 while on and 0 while off, and is never spent.
/// </summary>
// orig: PropEFX_CreateEmitter_, PropEFX_AnimateEmitters_ (propefx.c); as the original behaves
// PropEFX_DrawEmitter_ and the model's draw flags are presentation's
public sealed class PropEmitters
{
    /// <summary>The effect slots.</summary>
    public const int Slots = 256;

    /// <summary>The effects; none is a free slot.</summary>
    public PropEffect?[] Effects { get; } = new PropEffect?[Slots];

    /// <summary>
    /// A prop's effect of an emitter type starts at a place (along the caller's direction if its type is steered), with up to three pictures (-1: the type's),
    /// on or off: its slot, or -1. Nothing is scaled and no random number is drawn.
    /// </summary>
    // orig: PropEFX_CreateEmitter_ (propefx.c); as the original behaves
    public int Create(int type, Vec3 at, Vec3 direction, int texture0, int texture1, int texture2, bool on)
    {
        if (type is < 0 or >= EmitterType.Count)
        {
            return -1;
        }
        var slot = Array.IndexOf(Effects, null);
        if (slot == -1)
        {
            return -1;
        }
        var t = EmitterType.All[type];
        var e = new Emitter
        {
            Type = t.Number, Flags = t.Flags, MaxParticles = t.MaxParticles, Spread = t.Spread, Scatter = t.Scatter, Gravity = t.Gravity, Interval = t.Interval,
            Speed = t.Speed, SpeedSpread = t.SpeedSpread, Size = t.Size, SizeSpread = t.SizeSpread, Child = t.Child, Position = at,
        };
        e.Direction = VectorMath.Normalized((e.Flags & EmitterFlags.Steered) != 0 ? direction : t.Direction);
        t.StageTimes.CopyTo(e.StageTimes, 0);
        e.TextureCount = EmitterSystem.TakeTextures(e, t, [texture0, texture1, texture2]);
        e.Flags |= EmitterFlags.Used | EmitterFlags.Lasting;
        e.Life = on ? 1f : 0f;
        Effects[slot] = new PropEffect(e, new ParticlePool(e.MaxParticles));
        return slot;
    }

    /// <summary>A prop's effect is turned on or off.</summary>
    // orig: PropEFX_ActivateEmitter_ (propefx.c); as the original behaves
    public void Activate(int slot, bool on)
    {
        if (slot is >= 0 and < Slots && Effects[slot] is { } effect)
        {
            effect.Emitter.Life = on ? 1f : 0f;
        }
    }

    /// <summary>A prop's effect ends (its prop is gone).</summary>
    // orig: PropEFX_DestroyEmitter_, PropEFX_DeleteEffect_ (propefx.c); as the original behaves
    public void Destroy(int slot)
    {
        if (slot is >= 0 and < Slots)
        {
            Effects[slot] = null;
        }
    }

    /// <summary>Every prop's effect ends (the level is left).</summary>
    // orig: PropEFX_DestroyAllEmitters_ (propefx.c); as the original behaves
    public void DestroyAll() => Array.Clear(Effects);

    /// <summary>Each effect's emitter runs its frame over its own particles.</summary>
    // orig: PropEFX_AnimateEmitters_ (propefx.c); as the original behaves: g_jParticlePool is the effect's own while its emitter runs
    public void Animate(EmitterSystem emitters, float seconds)
    {
        foreach (var effect in Effects)
        {
            if (effect is not null)
            {
                emitters.Handle(effect.Emitter, emitters.Frames, effect.Pool, seconds);
            }
        }
    }
}

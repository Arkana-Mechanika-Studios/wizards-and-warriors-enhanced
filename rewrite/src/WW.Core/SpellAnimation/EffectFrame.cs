namespace WW.Core.SpellAnimation;

/// <summary>
/// The spell effects' part of the game frame: each live effect animates, lands its spell once when it hits, ends when it is done, and lights its place.
/// Also the slot table's small operations.
/// </summary>
// orig: HandleSpellEFX_ (efx.c), FindEffectSlot_, EFX_End_, ClearEFX_ (efx.c)
// orig: Effect_Destroy_ (spelleff.c)
// as the original behaves; tests: WW.FunctionTests EffectAdapters
public sealed class EffectFrame(EffectTable effects, IEffectAnimator animator, IEffectSeams seams)
{
    private const int TickMs = 100;

    // the effect that keeps its spell after landing it: a piece of a fire wall lands it every frame
    private const int FireWallPieceKind = 41;

    /// <summary>The frame's step: ticks counted, then every slot in order. Only the machine with the rules lands spells.</summary>
    // orig: HandleSpellEFX_ (efx.c); as the original behaves
    // C: the clock is stored before each slot and read back after it, as the original does; no animate half changes it
    public void Run(bool authority)
    {
        effects.Authority = authority;
        var clock = unchecked(effects.FrameMs + effects.AnimateClock);
        var ticks = 0;
        while (clock > TickMs)
        {
            clock -= TickMs;
            ticks++;
        }
        effects.FrameCount = ticks;
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            effects.AnimateClock = clock;
            if (effects[slot] is { } effect)
            {
                Step(slot, effect, authority);
            }
            clock = effects.AnimateClock;
        }
    }

    // orig: HandleSpellEFX_ (efx.c); the body of its loop
    private void Step(int slot, Effect effect, bool authority)
    {
        animator.Animate(effect);
        if (effect.State > EffectState.Alive)
        {
            if (effect.Spell != -1)
            {
                var tip = effect.Tip;
                if (authority)
                {
                    seams.LandSpell(effect.Spell, effect.Owner, effect.Target, tip);
                }
                if (effect.Kind != FireWallPieceKind)
                {
                    effect.Spell = -1;
                }
            }
            if (effect.State > EffectState.Hit)
            {
                Destroy(effect);
                effects[slot] = null;
                return;
            }
        }
        if (IsUnlit(effect.Kind))
        {
            return;
        }
        seams.Light(effect, effect.Position);
        if (IsBeam(effect.Kind))
        {
            // C: the beams light their tip too, in the area found for their place
            seams.Light(effect, effect.Tip);
        }
    }

    // orig: HandleSpellEFX_ (efx.c); the kinds it gives no light: the blood spurts, the bubbles and the plasma
    private static bool IsUnlit(int kind) => kind is 29 or 30 or 31 or 34 or 35 or 43 or 42 or 47;

    // orig: HandleSpellEFX_ (efx.c); the kinds lit at their tip as well
    private static bool IsBeam(int kind) => kind is 2 or 9 or 22 or 24 or 25;

    /// <summary>The first free slot, or -1.</summary>
    // orig: FindEffectSlot_ (efx.c); as the original behaves
    public int FreeSlot()
    {
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (effects[slot] is null)
            {
                return slot;
            }
        }
        return -1;
    }

    /// <summary>A slot's effect ends at once.</summary>
    // orig: EFX_End_ (efx.c); as the original behaves
    public void End(int slot)
    {
        if (effects[slot] is { } effect)
        {
            Destroy(effect);
            effects[slot] = null;
        }
    }

    /// <summary>Every effect ends (a level is loaded or left).</summary>
    // orig: ClearEFX_ (efx.c); as the original behaves
    public void Clear()
    {
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            End(slot);
        }
    }

    // orig: Effect_Destroy_ (spelleff.c); as the original behaves: the graphic object, then the polygon model, then the record
    private void Destroy(Effect effect)
    {
        if (effect.Body is { } body)
        {
            seams.FreeBody(body);
        }
        if (effect.Model is { } model)
        {
            seams.FreeModel(model);
        }
    }
}

/// <summary>Runs an effect's animate half (the function its +0x48 points at).</summary>
// orig: HandleSpellEFX_ (efx.c); its call through the record's Animate pointer
public interface IEffectAnimator
{
    /// <summary>One game frame of the effect's own logic.</summary>
    void Animate(Effect effect);
}

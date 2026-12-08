using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>
/// The choosers of the sequence a creature plays for a deed: a swing, a throw, a long bow's shot, a wound, a death, the fall after it, a block, a theft and the use
/// of an item. Each has the same shape: a creature held still plays none (a death 25, a fall 26); a mount carrying a flier plays its own mounted sequences, the
/// first its model has loaded; a rider seated on a mount (CreatureFlags.Rider, +0xC bit 8, which MountRider sets) plays its own; else the sequence asked, without looking whether the model has it (only the throw looks).
/// </summary>
// orig: Anim_SwordSwing_ … Anim_Steal_ (asets.c); as the original behaves; tests: fq_cs_specs_anims1 (Anims1Adapters)
public static class ActionChoices
{
    // the sequences a mount carrying a flier falls back to, and the seated rider's ones
    private const int MountedReady = 135, HeldStillDeath = 25, HeldStillFall = 26;
    private const int RiderReady = 181;

    // the mounted sequences each chooser tries in order, the seated rider's throws and a throw's fallbacks (constant data, not state)
    private static ReadOnlySpan<int> MountedSwing => [145, 146, MountedReady];
    private static ReadOnlySpan<int> MountedBow => [146, MountedReady];
    private static ReadOnlySpan<int> MountedWound => [140, MountedReady];
    private static ReadOnlySpan<int> MountedBlock => [136, MountedReady];
    private static ReadOnlySpan<int> MountedUse => [180, MountedReady];
    private static ReadOnlySpan<int> MountedThrow => [180, 146, MountedReady];
    private static ReadOnlySpan<int> MountedDeath => [142, MountedReady];
    private static ReadOnlySpan<int> RiderThrows => [183, 182];
    private static ReadOnlySpan<int> ThrowFallbacks => [51, 50];

    /// <summary>A swing's sequence: mounted 145, 146 or 135; seated rider 182.</summary>
    // orig: Anim_SwordSwing_ (asets.c); as the original behaves
    public static int Swing(Creature c, ModelAnimations? model, int asked) => Choose(c, model, asked, 182, MountedSwing);

    /// <summary>A long bow's sequence: mounted 146 or 135; seated rider 184.</summary>
    // orig: Anim_LBow_ (asets.c); as the original behaves
    public static int Bow(Creature c, ModelAnimations? model, int asked) => Choose(c, model, asked, 184, MountedBow);

    /// <summary>A wound's sequence: mounted 140 or 135; seated rider 186.</summary>
    // orig: Anim_Wound_ (asets.c); as the original behaves
    public static int Wound(Creature c, ModelAnimations? model, int asked) => Choose(c, model, asked, 186, MountedWound);

    /// <summary>A block's sequence: mounted 136 or 135; seated rider 188.</summary>
    // orig: Anim_Block_ (asets.c); as the original behaves
    public static int Block(Creature c, ModelAnimations? model, int asked) => Choose(c, model, asked, 188, MountedBlock);

    /// <summary>An item's use: mounted 180 or 135; seated rider 191.</summary>
    // orig: Anim_Useitem_ (asets.c); as the original behaves
    public static int UseItem(Creature c, ModelAnimations? model, int asked) => Choose(c, model, asked, 191, MountedUse);

    /// <summary>A theft's sequence: held still 0, seated rider 182, else the asked one (no mounted rule).</summary>
    // orig: Anim_Steal_ (asets.c); as the original behaves
    public static int Steal(Creature c, int asked) =>
        (c.AiFlags & CreatureFlags.Untargetable) != 0 ? 0 : (c.AiFlags & CreatureFlags.Rider) != 0 ? 182 : asked;

    /// <summary>
    /// A throw's sequence: held still 0; mounted 180, 146 or 135; seated rider 183 or 182 when loaded, else 181; else the asked one when loaded, else 51, else 50, else 0.
    /// </summary>
    // orig: Anim_Throw_ (asets.c); as the original behaves
    public static int Throw(Creature c, ModelAnimations? model, int asked)
    {
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        if (CarriesFlier(c) && FirstLoaded(model, MountedThrow) is { } mounted)
        {
            return mounted;
        }
        if ((c.AiFlags & CreatureFlags.Rider) != 0)
        {
            return FirstLoaded(model, RiderThrows) ?? RiderReady;
        }
        return (Has(model, asked) ? asked : FirstLoaded(model, ThrowFallbacks)) ?? 0;
    }

    /// <summary>A death's sequence: held still 25; a mount flying, sinking or sunk 142 or 135; seated rider 187; else the asked one.</summary>
    // orig: Anim_Death_ (asets.c); as the original behaves (the mount's rule also takes +0x271 bits 4 and 8)
    public static int Death(Creature c, ModelAnimations? model, int asked)
    {
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return HeldStillDeath;
        }
        if (MountOffItsFeet(c) && FirstLoaded(model, MountedDeath) is { } mounted)
        {
            return mounted;
        }
        return (c.AiFlags & CreatureFlags.Rider) != 0 ? 187 : asked;
    }

    /// <summary>The fall after a death: held still 26; a mount flying, sinking or sunk 143 when loaded; else the asked one (no seated-rider rule).</summary>
    // orig: Anim_DeadDown_ (asets.c); as the original behaves
    public static int DeadDown(Creature c, ModelAnimations? model, int asked) =>
        (c.AiFlags & CreatureFlags.Untargetable) != 0 ? HeldStillFall : MountOffItsFeet(c) && Has(model, 143) ? 143 : asked;

    // the common shape: held still 0; a mount carrying a flier the first mounted sequence loaded; a seated rider its own; else the asked one
    private static int Choose(Creature c, ModelAnimations? model, int asked, int rider, ReadOnlySpan<int> mounted)
    {
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        if (CarriesFlier(c) && FirstLoaded(model, mounted) is { } own)
        {
            return own;
        }
        return (c.AiFlags & CreatureFlags.Rider) != 0 ? rider : asked;
    }

    // a mount (+0xF bit 4) that flies (+0x270 bit 0x20)
    private static bool CarriesFlier(Creature c) => (c.AiFlags & CreatureFlags.Mount) != 0 && (c.Flags & MoveFlags.Hover) != 0;

    // a mount that flies, sinks or has sunk to the floor (+0x271 bits 4 and 8)
    private static bool MountOffItsFeet(Creature c) =>
        (c.AiFlags & CreatureFlags.Mount) != 0 && ((c.Flags & MoveFlags.Hover) != 0 || (c.Flags2 & (MoveFlags2.Sinking | MoveFlags2.Landed)) != 0);

    // the first of the sequences the model has loaded, else none
    private static int? FirstLoaded(ModelAnimations? model, ReadOnlySpan<int> sequences)
    {
        foreach (var s in sequences)
        {
            if (Has(model, s))
            {
                return s;
            }
        }
        return null;
    }

    // orig: ASetLoaded_ (asets.c); C# (ModelAnimations.IsLoaded); inlined by each chooser on the creature's object's model (+4, then +0x68)
    private static bool Has(ModelAnimations? model, int seq) => model?.IsLoaded(seq) ?? false;
}

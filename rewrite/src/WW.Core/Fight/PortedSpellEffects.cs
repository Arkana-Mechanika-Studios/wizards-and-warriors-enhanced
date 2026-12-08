using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// What a spell reaching its target calls, answered by the C# helpers (the spells' effects and lines) and by the seams it wraps for the calls no helper answers. The place
/// <c>SpellCollide_</c> hands on is a creature's collision base: the C# names the creature, and the place is read from its body here.
/// </summary>
// new: the composition of the spells' helpers (fight.md); each call stands where SpellCollide_ (combat.c) makes it
public sealed class PortedSpellEffects(ISpellWorldSeams inner, ObjectWorld world, SpellEffects effects, Enchantments enchantments, SpellLines lines) : ISpellEffectSeams
{
    /// <summary>The place the next spell lands at when it is given as a point, not a creature (<see cref="AtPlace"/>).</summary>
    public Vec3 Landing { get; set; }

    /// <summary>The <c>at</c> that names <see cref="Landing"/>: a bomb's spell lands at the bomb's place, which no creature stands at.</summary>
    // orig: SpellCollide_ (combat.c); its place argument is a pointer to a vector: ExecMissileBomb_ passes the bomb's position
    public const int AtPlace = -2;

    private Vec3 Place(int at) => at == AtPlace ? Landing : world.CreatureObjects[at].CollisionBase;

    /// <inheritdoc/>
    public void SpellDamage(int target, int amount, int caster, int at, int reach, int fullReach, int sound, int resistance) =>
        effects.Strike(target, amount, caster, Place(at), reach, fullReach, sound, resistance);

    /// <inheritdoc/>
    public void RadialDamage(int caster, int target, int at, float radius, float fullRadius, Dice dice, int undeadOnly, int resistance, int effect) =>
        effects.Burst(caster, target, Place(at), radius, fullRadius, dice, undeadOnly, resistance, effect);

    /// <inheritdoc/>
    public void RadialAffliction(int caster, int target, int at, float radius, float fullRadius, int affliction, Dice seconds, int resistance, int flags) =>
        effects.AreaAffliction(caster, target, Place(at), radius, fullRadius, affliction, seconds, resistance, flags);

    /// <inheritdoc/>
    public void SpellAffliction(int target, int affliction, int ms, int caster, int at, int reach, int fullReach, int resistance) =>
        effects.Affliction(target, affliction, ms, caster, Place(at), reach, fullReach, resistance);

    /// <inheritdoc/>
    public void RadialParty(int caster, int at, float radius, int kind) => effects.PartyEffect(caster, Place(at), radius, kind);

    /// <inheritdoc/>
    public void RadialDeath(int caster, int target, int at, float radius) => effects.AreaDeath(caster, target, Place(at), radius);

    /// <inheritdoc/>
    public void AddEnchant(int mon, int enchant, int power, int ms) => enchantments.Add(mon, enchant, power, ms);

    /// <inheritdoc/>
    public void RemoveAllEnchantments(int mon) => enchantments.RemoveAll(mon);

    /// <inheritdoc/>
    public void Cure(int mon, int affliction) => effects.Cure(mon, affliction);

    /// <inheritdoc/>
    public SpellReport? Summon(int caster, int kind, int count, int how) => lines.Summon(caster, kind, count, how);

    /// <inheritdoc/>
    public SpellReport? Charm(int target, int caster, int ms) => lines.Charm(target, caster, ms);

    /// <inheritdoc/>
    public SpellReport? Resurrect(int target, int caster, int how) => lines.Resurrect(target, how);

    /// <inheritdoc/>
    public SpellReport? Petrify(int target, int caster) => lines.Petrify(target, caster);

    /// <inheritdoc/>
    public void Unbind(int target) => lines.Unbind(target);

    /// <inheritdoc/>
    public SpellReport? TwistedMaster(int target, int caster) => lines.TwistedMaster(target, caster);

    /// <inheritdoc/>
    public SpellReport? Unstone(int target, int caster) => lines.Unstone(target, caster);

    /// <inheritdoc/>
    public void Banish(int target) => lines.Banish(target);

    /// <inheritdoc/>
    public void TeleportToPortal(int target) => lines.TeleportToPortal(target);

    /// <inheritdoc/>
    public void Poison(int target, int caster, int strength, int resistance) => effects.Poison(target, caster, strength, resistance);

    /// <inheritdoc/>
    public void PryTheBox(int caster, int target, int skill, int how) => inner.PryTheBox(caster, target, skill, how);

    /// <inheritdoc/>
    public void ManaFood(int mon, int percent) => effects.ManaFood(mon, percent);

    /// <inheritdoc/>
    public void Afflict(int mon, int by, int affliction, int ms) => effects.Afflict(mon, by, affliction, ms);

    /// <inheritdoc/>
    public void Polymorph(int member, int on) => lines.Polymorph(member, on);

    /// <inheritdoc/>
    public void JoinWithSpirit(int mon) => lines.JoinWithSpirit(mon);

    /// <inheritdoc/>
    public void ReadMind(int caster, int target) => inner.ReadMind(caster, target);

    /// <inheritdoc/>
    public bool CreatureExists(int kind) => inner.CreatureExists(kind);

    /// <inheritdoc/>
    public void RevealCreatures(int at, float range) => effects.Reveal(Place(at), range);

    /// <inheritdoc/>
    public void StartEffect(int caster, int target, int effect) => inner.StartEffect(caster, target, effect);

    /// <inheritdoc/>
    public void PolymorphTold(int mon, int kind, int effect) => inner.PolymorphTold(mon, kind, effect);

    /// <inheritdoc/>
    public void SpiritJoinTold(int mon) => inner.SpiritJoinTold(mon);

    /// <inheritdoc/>
    public void LightTold(int member) => inner.LightTold(member);

    /// <inheritdoc/>
    public void SpiritEyeTold(int member) => inner.SpiritEyeTold(member);

    /// <inheritdoc/>
    public void GoldTold(int member, int amount) => inner.GoldTold(member, amount);

    /// <inheritdoc/>
    public void StateTold(int mon) => inner.StateTold(mon);

    /// <inheritdoc/>
    public ICombatLog Log => inner.Log;
}

namespace WW.Core.Fight;

/// <summary>How a spell's line came about: one of the combat strings the spell writes itself, a heal's or a slay's line, or the line a called effect wrote.</summary>
// new: what SpellCollide_ (combat.c) leaves in its line buffer before it sends it; the text is presentation's
public enum SpellLineKind
{
    /// <summary>A combat string (<c>combatstr</c>) the spell wrote itself: <see cref="SpellReport.Line"/> is its number.</summary>
    Text,
    /// <summary>HealMonster_'s line: <see cref="SpellReport.Line"/> is the <see cref="HealLine"/>.</summary>
    Heal,
    /// <summary>One of SlayMonster_'s two lines: <see cref="SpellReport.Line"/> is the <see cref="SlayLine"/>.</summary>
    Slay,
    /// <summary>The line DamageMonster_ wrote in the spell's buffer: the death's, or the survival's (<c>Damage.SurvivalLine</c>); its text is the victim's.</summary>
    Effect,
    /// <summary>A summoning names a monster record number and the count which arrived.</summary>
    Summoned,
}

/// <summary>One line of a spell for the fight's log.</summary>
/// <param name="Kind">Where the line comes from.</param>
/// <param name="Line">The combat string's number, the heal's or the slay's line; 0 for an effect's own line.</param>
/// <param name="Mon">Whom it names (MyName_), the summoned record number for Summoned, or -1.</param>
/// <param name="Amount">The number the line shows (the mana food's percent, a heal's hit points, a damage line's damage), or 0.</param>
// new: the arguments of the original's sprintf_ calls that are rules (which string, who, how much)
public readonly record struct SpellReport(SpellLineKind Kind, int Line, int Mon, int Amount);

/// <summary>The part of <see cref="ISpellEffectSeams"/> the composition answers outside the ported C# (the box, the minds, the creature table, the effect, the network and the log); <see cref="PortedSpellEffects"/> passes these calls on.</summary>
// new: the spells' seams the C# does not answer (fight.md)
public interface ISpellWorldSeams
{
    /// <summary>A box or trap is pried open (how 0) or disarmed (how 1) with the skill.</summary>
    // orig: PryTheBox_ (traps.c) seam: the traps
    void PryTheBox(int caster, int target, int skill, int how);

    /// <summary>The caster reads the NPC's mind.</summary>
    // orig: NpcMindRead_ (npc.c) seam: the NPCs
    void ReadMind(int caster, int target);

    /// <summary>A creature of the kind is in the world.</summary>
    // orig: WorldMonsterExists_ (monster.c) seam: the creature table's search
    bool CreatureExists(int kind);

    /// <summary>A spell's visual effect starts.</summary>
    // orig: StartSpellEFX_ (combat.c) seam: presentation
    void StartEffect(int caster, int target, int effect);

    /// <summary>A creature's change of shape is told to the network.</summary>
    // orig: NetMsg_POLYMONS_ (network.c) seam
    void PolymorphTold(int mon, int kind, int effect);

    /// <summary>A spirit joining is told to the network.</summary>
    // orig: NetMsg_POLYCET_ (network.c) seam
    void SpiritJoinTold(int mon);

    /// <summary>A member's light is told to the network.</summary>
    // orig: NetMsg_TORCHLIGHT_ (network.c) seam
    void LightTold(int member);

    /// <summary>A member's spirit eye is told to the network.</summary>
    // orig: NetMsg_SPIRITEYE_ (network.c) seam
    void SpiritEyeTold(int member);

    /// <summary>A member's gold is told to the network.</summary>
    // orig: NetMsg_PCGOLD_ (network.c) seam
    void GoldTold(int member, int amount);

    /// <summary>A creature's state is told to the network.</summary>
    // orig: NetMsg_PMAN_ (network.c) seam
    void StateTold(int mon);

    /// <summary>The fight's log (<c>NetMsg_COMBMSG_</c>): where the lines go.</summary>
    // new: the one service in place of the per-caller NetMsg_COMBMSG_ seams
    ICombatLog Log { get; }
}

/// <summary>
/// What a spell reaching its target calls and does not own: the spells' area and single-target helpers (PortedSpellEffects ports them), enchantments, cures, summoning,
/// raising, the traps, the NPCs' minds, the network and messages. Each call stands where SpellCollide_ makes it, with the arguments it passes.
/// </summary>
// new: the boundary of SpellCollide_ (combat.c)
public interface ISpellEffectSeams : ISpellWorldSeams
{
    /// <summary>Damage to one target, lessened beyond the full reach and resisted; <paramref name="sound"/> 0 plays none.</summary>
    // orig: SpellDamage_ (combat.c) seam: a spell helper not yet ported
    // (eax target, edx amount, ebx caster, ecx place; reach, full reach, sound, resistance on the stack)
    void SpellDamage(int target, int amount, int caster, int at, int reach, int fullReach, int sound, int resistance);

    /// <summary>Damage to every creature near the place: the dice for each, resisted; <paramref name="undeadOnly"/> 1 spares all but the undead.</summary>
    // orig: RadialDamage_ (combat.c) seam: a spell helper not yet ported (eax caster, edx target, ebx place; two floats and six words on the stack)
    void RadialDamage(int caster, int target, int at, float radius, float fullRadius, Dice dice, int undeadOnly, int resistance, int effect);

    /// <summary>An affliction to every creature near the place, its seconds drawn from the dice, resisted.</summary>
    // orig: RadialAffli_ (combat.c) seam: a spell helper not yet ported (eax caster, edx target, ebx place; two floats and six words on the stack)
    void RadialAffliction(int caster, int target, int at, float radius, float fullRadius, int affliction, Dice seconds, int resistance, int flags);

    /// <summary>An affliction to one target for so many milliseconds, resisted.</summary>
    // orig: SpellAffli_ (combat.c) seam: a spell helper not yet ported
    // (eax target, edx affliction, ebx ms, ecx caster; place, reach, full reach, resistance on the stack)
    void SpellAffliction(int target, int affliction, int ms, int caster, int at, int reach, int fullReach, int resistance);

    /// <summary>An effect on every party member near the place.</summary>
    // orig: RadialParty_ (combat.c) seam: a spell helper not yet ported (eax caster, edx place; radius and kind on the stack)
    void RadialParty(int caster, int at, float radius, int kind);

    /// <summary>Death to every creature near the place that fails its test.</summary>
    // orig: RadialDeath_ (combat.c) seam: a spell helper not yet ported (eax caster, edx target, ebx place; radius on the stack)
    void RadialDeath(int caster, int target, int at, float radius);

    /// <summary>An enchantment for so many milliseconds.</summary>
    // orig: AddEnchant_ (enchants.c) seam: the enchantments
    void AddEnchant(int mon, int enchant, int power, int ms);

    /// <summary>Every enchantment ends.</summary>
    // orig: RemoveAllEnchantments_ (enchants.c) seam: the enchantments
    void RemoveAllEnchantments(int mon);

    /// <summary>An affliction is cured.</summary>
    // orig: CureMonster_ (combat.c) seam: a spell helper not yet ported
    void Cure(int mon, int affliction);

    /// <summary>The line a summoning wrote in the spell buffer, or null when it wrote none.</summary>
    // orig: SummonSpell_ (combat.c) seam: a spell helper not yet ported (eax caster, edx kind, ebx count, ecx the line buffer; how on the stack)
    SpellReport? Summon(int caster, int kind, int count, int how);

    /// <summary>The target may be charmed for so many milliseconds; the line it wrote, or null.</summary>
    // orig: CharmMonster_ (combat.c) seam: a spell helper not yet ported (ebx the line buffer)
    SpellReport? Charm(int target, int caster, int ms);

    /// <summary>The target may be raised; the line it wrote, or null.</summary>
    // orig: ResurrectMonster_ (combat.c) seam: a spell helper not yet ported (ebx the line buffer)
    SpellReport? Resurrect(int target, int caster, int how);

    /// <summary>The target is freed from binding; it may change the spell's line.</summary>
    // orig: UnBindMonster_ (combat.c) seam: a spell helper not yet ported (edx the line buffer)
    void Unbind(int target);

    /// <summary>The target may be turned to stone; the line it wrote, or null.</summary>
    // orig: StoneMonster_ (combat.c) seam: a spell helper (ebx the line buffer)
    SpellReport? Petrify(int target, int caster);

    /// <summary>The caster takes the target over; the line it wrote, or null.</summary>
    // orig: TwistedMaster_ (combat.c) seam: a spell helper not yet ported (ebx the line buffer)
    SpellReport? TwistedMaster(int target, int caster);

    /// <summary>A stone target turns back to flesh; the line it wrote, or null.</summary>
    // orig: UnStoneMonster_ (combat.c) seam: a spell helper not yet ported (ebx the line buffer)
    SpellReport? Unstone(int target, int caster);

    /// <summary>The target is banished.</summary>
    // orig: BanishMonster_ (combat.c) seam: a spell helper not yet ported
    void Banish(int target);

    /// <summary>The target goes through the level's portal.</summary>
    // orig: TeleportToPortal_ (combat.c) seam: a spell helper not yet ported
    void TeleportToPortal(int target);

    /// <summary>The target is poisoned with the strength, resisted with the kind.</summary>
    // orig: SpellPoison_ (combat.c) seam: a spell helper not yet ported
    void Poison(int target, int caster, int strength, int resistance);

    /// <summary>The target's mana is restored by the percent (0: the third line's kind).</summary>
    // orig: ManaFood_ (combat.c) seam: a spell helper not yet ported
    void ManaFood(int mon, int percent);

    /// <summary>An affliction for so many milliseconds, unresisted.</summary>
    // orig: MonsterAffli_ (combat.c) seam: a spell helper not yet ported
    void Afflict(int mon, int by, int affliction, int ms);

    /// <summary>A member takes (1) or leaves (0) its other shape.</summary>
    // orig: PolyMorph_ (combat.c) seam: a spell helper not yet ported
    void Polymorph(int member, int on);

    /// <summary>A spirit joins the target.</summary>
    // orig: JoinWithCet_ (combat.c) seam: a spell helper not yet ported
    void JoinWithSpirit(int mon);

    /// <summary>Hidden creatures within the range of the place are shown.</summary>
    // orig: RevealMonsters_ (combat.c) seam: a spell helper not yet ported
    void RevealCreatures(int at, float range);
}

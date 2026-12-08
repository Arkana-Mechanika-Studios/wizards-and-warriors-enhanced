using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.Walking;
using WW.Core.World;
using AfflictionSlot = WW.Core.Creatures.Affliction;   // the method SpellEffects.Affliction hides the enum of that name inside this class

namespace WW.Core.Fight;

/// <summary>
/// The spells' helpers that land on creatures: damage to one target or to all near a place (lessened past the full reach, resisted, a blast pushing the
/// victim away), afflictions to one or to all near a place, death near a place, poison, cures, the party's area effects, mana food and the showing of hidden
/// creatures. Each writes its lines to the fight's log as the original does; their text is presentation's.
/// </summary>
// orig: SpellDamage_ (combat.c), RadialDamage_ (combat.c), BlastMonster_ (wcoll.c), MonsterAffli_ (combat.c)
// orig: SpellAffli_ (combat.c)
// orig: RadialAffli_ (combat.c), RadialDeath_ (combat.c), SpellPoison_ (combat.c), CureMonster_ (combat.c)
// orig: RadialParty_ (combat.c)
// orig: ManaFood_ (combat.c), RevealMonsters_ (combat.c); as the original behaves; tests: WW.FunctionTests SpellHelperAdapters
public sealed class SpellEffects(CreatureTable table, ObjectWorld world, Party party, TargetSearch targets, SpellWorld spellWorld, SpellRules spellRules, SpecialAttacks specials,
    BlowLanding landing, Damage damage, CharacterSheet sheet, CreatureDecisions decisions, Enchantments enchantments, KillBook book, FightSounds sounds, GameRandom random,
    IFightSeams seams, IFightSteps steps, IFightDeedSeams deeds, ISpellWorldSeams effects, ISpellHelperSeams helpers)
{
    private const int NoEffect = -1, Schools = 6;
    private const float ProbeHeight = 16f, BlastScale = 4096f, BlastRise = -768f;
    private const double BlastFloor = 0.1, MassDrag = 0.02, RiseDrag = 0.9;
    private const int AreaSound = 14, SafeModeSparesParty = 2, HardArmor = 8;
    private const int FadeIn = -1, FadePeriod = 500;
    private const byte LightDimmedBit = 0x08;
    private const short EnchantHiding = 3, EnchantShadow = 4;
    // the combat strings (combatstr) the helpers write
    private const int LineResisted = 8, LineDamaged = 9, LineUnhurt = 10, LineAfflictionResisted = 11, LinePoisoned = 71, LineAreaResisted = 12, LineManaDrained = 165;
    private const int LineAsleep = 20, LineParalyzed = 21, LineFrightened = 22, LineSilenced = 23, LineBlinded = 24, LineInsane = 25, LineNauseous = 196, LineDiseased = 197, LineCursed = 152;
    private const int LinePartyEnchant4 = 26, LinePartyEnchant16 = 135;
    // orig: _RandomAffli (combat.c); the afflictions a "random" one is drawn from (read only)
    private static ReadOnlySpan<int> RandomAfflictions => [(int)AfflictionSlot.Asleep, (int)AfflictionSlot.Paralyzed, (int)AfflictionSlot.Frightened, (int)AfflictionSlot.Silenced, (int)AfflictionSlot.Blinded, (int)AfflictionSlot.Insane, (int)AfflictionSlot.Nauseous];

    // ---- damage --------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Damage to one target from the caster at the place: a sound first; nothing beyond the reach; the caster's and target's traits change the amount; past the full
    /// reach it lessens to nothing at the reach; resisted; a hit pushes the target away from the place. The lines go to the log and an NPC turns on a member.
    /// </summary>
    // orig: SpellDamage_ (combat.c); as the original behaves. eax target, edx amount, ebx caster, ecx the place; reach, full reach, sound, resistance on the stack
    // C: the distance is MeanRadialDist_'s cut to whole units; "beyond" is jb (a NaN is beyond); the blast's scale is 4096 unless the damage was lessened
    public void Strike(int target, int amount, int caster, Vec3 place, int reach, int fullReach, int sound, int resistance)
    {
        if (sound != 0)
        {
            helpers.SoundAt(sound, place);
        }
        if (target == CreatureTable.NoTarget || table[target].InUse == 0)
        {
            return;
        }
        var c = table[target];
        var distance = (float)X87.Truncate(TargetSearch.MeanRadialDistance(c.Position, c.Height, place, ProbeHeight));
        if (X87.Below(reach, distance))
        {
            return;
        }
        amount = CasterBoost(caster, amount);
        if (target < CreatureTable.PartySlots)
        {
            amount = TargetWards(target, amount);
        }
        var scale = BlastScale;
        var span = (float)(reach - fullReach);
        if (X87.Below(0.0, span) && X87.Above(distance, (float)fullReach))
        {
            amount = Lessened(amount, span, distance, fullReach);
            if (reach > 0)
            {
                scale = (float)(((double)reach - distance) * scale / reach);
            }
        }
        if (amount <= 0 || c.HitPoints <= 0)
        {
            return;
        }
        var lines = Hit(target, caster, place, amount, resistance, scale);
        Provoke(target, caster);
        Send(lines);
    }

    /// <summary>
    /// Damage to every creature near the place (a member's spell spares the party in safe mode; the undead only, when asked): the dice for each, focused unless no
    /// effect is named, the traits, lessened past the full radius by the creature's distance, resisted, a push away. Then the target, an NPC, turns on a member.
    /// </summary>
    // orig: RadialDamage_ (combat.c); as the original behaves. eax caster, edx target, ebx the place; radius, full radius, the dice (3 words), undead only,
    // resistance, effect on the stack
    // C: the distance is the one MonstersInRadius_ stored; the lines of each victim are sent and shown before the next
    public void Burst(int caster, int target, Vec3 place, float radius, float fullRadius, Dice dice, int undeadOnly, int resistance, int effect)
    {
        var span = (float)((double)radius - fullRadius);
        helpers.SoundAt(AreaSound, place);
        for (var m = targets.InRadius(place, radius); m != CreatureTable.NoTarget; m = table[m].NextInRadius)
        {
            var c = table[m];
            if (SparedBySafeMode(caster, m) || c.InUse == 0)
            {
                continue;
            }
            if (undeadOnly == 1 && (m < CreatureTable.PartySlots || c.Type is not { Class: 2 or 3 }))
            {
                continue;
            }
            var amount = damage.Roll(dice);
            if (effect != NoEffect)
            {
                amount = spellRules.Focus(caster, amount);
            }
            amount = CasterBoost(caster, amount);
            if (m < CreatureTable.PartySlots)
            {
                amount = TargetWards(m, amount);
            }
            var scale = BlastScale;
            if (X87.Below(0.0, span) && X87.Above(c.RadiusDistance, fullRadius))
            {
                amount = Lessened(amount, span, c.RadiusDistance, fullRadius);
                if (X87.Below(0.0, radius))
                {
                    scale = (float)(((double)radius - c.RadiusDistance) * scale / radius);
                }
            }
            if (amount <= 0 || c.HitPoints <= 0)
            {
                continue;
            }
            Send(Hit(m, caster, place, amount, resistance, scale));
        }
        Provoke(target, caster);
    }

    // orig: SpellDamage_ (combat.c), RadialDamage_ (combat.c); their common middle, as the original behaves: resisted, then a hit sound by the armour
    // (four or five), DamageMonster_ with the resistance as its kind, a push from the place; one line in the first buffer, and whether DamageMonster_ wrote its own
    // in the second
    private (SpellReport Line, bool HurtLine) Hit(int victim, int caster, Vec3 place, int amount, int resistance, float scale)
    {
        var c = table[victim];
        amount = specials.Resist(victim, resistance, amount, caster);
        var line = LineResisted;
        var hurtLine = false;
        if (amount > 0)
        {
            var sound = sounds.MagicHit[random.Next(c.ArmorClass >= HardArmor ? 5 : 4)];
            var hurt = steps.Hurt(victim, amount, caster, sound, resistance);
            hurtLine = steps.HurtWroteLine();
            if (hurt)
            {
                Blast(victim, VectorMath.Delta(place, world.CreatureObjects[victim].CollisionBase), scale);
                line = LineDamaged;
            }
            else
            {
                line = LineUnhurt;
            }
        }
        return (new SpellReport(SpellLineKind.Text, line, victim, line == LineDamaged ? amount : 0), hurtLine);
    }

    // orig: SpellDamage_ (combat.c), RadialDamage_ (combat.c)
    // their end: the first buffer, DamageMonster_'s when it wrote one, then the log is shown
    private void Send((SpellReport Line, bool HurtLine) lines)
    {
        effects.Log.Report(lines.Line);
        if (lines.HurtLine)
        {
            effects.Log.Report(new SpellReport(SpellLineKind.Effect, 0, lines.Line.Mon, 0));
        }
        effects.Log.ShowMessages();
    }

    /// <summary>
    /// A creature not already flung is pushed along the direction, raised by 768 and made unit, at a speed the scale less a share for its mass (a member's body,
    /// a creature's type), and less again by how much the push rises; a push of 0.1 or less does nothing.
    /// </summary>
    // orig: BlastMonster_ (wcoll.c); as the original behaves. eax creature, edx the direction; the scale on the stack
    // C: the speed is scale - (scale * 0.1) * (mass * 0.02) in the register (doubles 0.1, 0.02, 0.9); stored as a float; the rise test is jae (a NaN rise slows it)
    public void Blast(int mon, Vec3 direction, float scale)
    {
        var c = table[mon];
        int mass = mon < CreatureTable.PartySlots ? c.MemberMass : c.Type!.Mass;
        double s = scale;
        var push = s - s * BlastFloor * (mass * MassDrag);
        if (!X87.Above(push, BlastFloor) || (c.Flags & Physics.MoveFlags.Impulse) != 0)
        {
            return;
        }
        var speed = (float)push;
        c.ImpulseDirection = VectorMath.Normalized(new Vec3(direction.X, (float)((double)direction.Y - BlastRise), direction.Z));
        if (X87.Below(0.0, c.ImpulseDirection.Y))
        {
            speed = (float)(push - c.ImpulseDirection.Y * (push * RiseDrag));
        }
        c.ImpulseSpeed = speed;
        c.Flags |= Physics.MoveFlags.Impulse;
    }

    // ---- afflictions ---------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// An affliction for so many milliseconds on a creature alive, not stone and that can be hurt: the time is added to the affliction (10 and 12 are raised to it),
    /// asleep and paralyzed also disable it, an insane member forgets its target, -3 drains mana. Its line, a member's share of the kill, a creature turns on its
    /// attacker, and the state is told.
    /// </summary>
    // orig: MonsterAffli_ (combat.c); as the original behaves. eax creature, edx by, ebx affliction (-3 to 12), ecx milliseconds
    // C: 10 and 12 compare unsigned; a creature already after a target keeps it, but the target is marked held either way
    public void Afflict(int mon, int by, int affliction, int ms)
    {
        if (mon == CreatureTable.NoTarget)
        {
            return;
        }
        var c = table[mon];
        if (c.HitPoints <= 0 || c.DeathState == DeathStates.Stone || landing.Invulnerable(mon, 0))
        {
            return;
        }
        var line = 0;
        switch (affliction)
        {
            case -3:
                spellRules.DrainMana(mon, ms);
                line = LineManaDrained;
                break;
            case (int)AfflictionSlot.Asleep:
                decisions.SetAffliction(mon, (int)AfflictionSlot.Asleep, c.Afflictions[AfflictionSlot.Asleep] + ms);
                line = LineAsleep;
                spellRules.Disable(mon, ms);
                break;
            case (int)AfflictionSlot.Paralyzed:
                decisions.SetAffliction(mon, (int)AfflictionSlot.Paralyzed, c.Afflictions[AfflictionSlot.Paralyzed] + ms);
                line = LineParalyzed;
                spellRules.Disable(mon, ms);
                break;
            case (int)AfflictionSlot.Frightened:
            case (int)AfflictionSlot.Silenced:
            case (int)AfflictionSlot.Blinded:
            case (int)AfflictionSlot.Nauseous:
                decisions.SetAffliction(mon, affliction, c.Afflictions[affliction] + ms);
                line = affliction switch { (int)AfflictionSlot.Frightened => LineFrightened, (int)AfflictionSlot.Silenced => LineSilenced, (int)AfflictionSlot.Blinded => LineBlinded, _ => LineNauseous };
                break;
            case (int)AfflictionSlot.Insane:
                decisions.SetAffliction(mon, (int)AfflictionSlot.Insane, c.Afflictions[AfflictionSlot.Insane] + ms);
                line = LineInsane;
                if (mon < CreatureTable.PartySlots && !book.MultiPlayer)
                {
                    decisions.SetTarget(mon, CreatureTable.NoTarget, 0);
                }
                break;
            case (int)AfflictionSlot.Diseased:
            case (int)AfflictionSlot.Cursed:
                if ((uint)ms > (uint)c.Afflictions[affliction])
                {
                    c.Afflictions[affliction] = ms;
                    if (mon < CreatureTable.PartySlots)
                    {
                        c.MemberAfflictions[affliction] = ms;
                    }
                }
                line = affliction == (int)AfflictionSlot.Diseased ? LineDiseased : LineCursed;
                break;
        }
        if (line != 0)
        {
            effects.Log.Report(new SpellReport(SpellLineKind.Text, line, mon, 0));
        }
        Noticed(mon, by);
        seams.StateTold(mon);
    }

    /// <summary>
    /// An affliction on one target from the caster at the place (-1: one drawn of seven): nothing beyond the reach; the caster's power trait lengthens it, the target's
    /// resistance trait shortens it; past the full reach it lessens; resisted (a line), or it takes hold. An NPC turns on a member.
    /// </summary>
    // orig: SpellAffli_ (combat.c)
    // as the original behaves. eax target, edx affliction, ebx milliseconds, ecx caster; the place, reach, full reach, resistance on the stack
    public void Affliction(int target, int affliction, int ms, int caster, Vec3 place, int reach, int fullReach, int resistance)
    {
        if (target == CreatureTable.NoTarget || table[target].InUse == 0)
        {
            return;
        }
        if (affliction == -1)
        {
            affliction = RandomAfflictions[random.Next(RandomAfflictions.Length)];
        }
        var c = table[target];
        var distance = (float)X87.Truncate(TargetSearch.MeanRadialDistance(c.Position, c.Height, place, ProbeHeight));
        if (X87.Below(reach, distance))
        {
            return;
        }
        ms = ResistanceWard(target, CasterBoost(caster, ms));
        var span = (float)(reach - fullReach);
        if (X87.Below(0.0, span) && X87.Above(distance, (float)fullReach))
        {
            ms = Lessened(ms, span, distance, fullReach);
        }
        if (ms <= 0 || c.HitPoints <= 0)
        {
            return;
        }
        var held = specials.Resist(target, resistance, ms, caster);
        if (held <= 0)
        {
            effects.Log.Report(new SpellReport(SpellLineKind.Text, LineAfflictionResisted, target, 0));
        }
        else
        {
            Afflict(target, caster, affliction, held);
        }
        Provoke(target, caster);
    }

    /// <summary>
    /// An affliction on every creature near the place but the caster, sparing its own side (always when asked by flag 1; a member's spell spares the party in safe
    /// mode): seconds from the dice (focused unless flag 2), the traits, lessened past the full radius, resisted. -1 draws one of seven, -2 is a fright and a paralysis.
    /// </summary>
    // orig: RadialAffli_ (combat.c)
    // as the original behaves. eax caster, edx target, ebx the place; radius, full radius, affliction, the dice, resistance, flags on the stack
    public void AreaAffliction(int caster, int target, Vec3 place, float radius, float fullRadius, int affliction, Dice seconds, int resistance, int flags)
    {
        var span = (float)((double)radius - fullRadius);
        for (var m = targets.InRadius(place, radius); m != CreatureTable.NoTarget; m = table[m].NextInRadius)
        {
            if (m == caster)
            {
                continue;
            }
            var side = Side(caster, m);
            if (side != 0 && ((side == 1 && spellWorld.SafeMode > SafeModeSparesParty) || (flags & 1) != 0))
            {
                continue;
            }
            var ms = damage.Roll(seconds) * 1000;
            if ((flags & 2) == 0)
            {
                ms = spellRules.Focus(caster, ms);
            }
            ms = ResistanceWard(m, CasterBoost(caster, ms));
            var c = table[m];
            if (X87.Below(0.0, span) && X87.Above(c.RadiusDistance, fullRadius))
            {
                ms = Lessened(ms, span, c.RadiusDistance, fullRadius);
            }
            if (ms <= 0 || c.HitPoints <= 0)
            {
                continue;
            }
            ms = specials.Resist(m, resistance, ms, caster);
            if (ms <= 0)
            {
                effects.Log.Report(new SpellReport(SpellLineKind.Text, LineAreaResisted, m, 0));
                continue;
            }
            var which = affliction;
            if (which == -1)
            {
                which = RandomAfflictions[random.Next(RandomAfflictions.Length)];
            }
            else if (which == -2)
            {
                Afflict(m, caster, (int)AfflictionSlot.Frightened, ms);
                which = (int)AfflictionSlot.Paralyzed;
            }
            Afflict(m, caster, which, ms);
        }
        Provoke(target, caster);
    }

    // orig: RadialAffli_ (combat.c);: 1 the creature is on a member caster's side (or a member on a creature caster's that is
    // charmed), 2 a creature on a creature's side; a charmed or confused caster has no side but against its own kind
    private int Side(int caster, int m)
    {
        if (caster is >= 0 and < CreatureTable.PartySlots)
        {
            var c = table[caster];
            if (m < CreatureTable.PartySlots)
            {
                return c.Afflictions[AfflictionSlot.Charmed] != 0 || c.Afflictions[AfflictionSlot.Insane] != 0 ? 0 : 1;
            }
            return c.Afflictions[AfflictionSlot.Charmed] == 0 ? 0 : 2;
        }
        if (caster < CreatureTable.PartySlots)
        {
            return 0;
        }
        var cc = table[caster];
        if (m >= CreatureTable.PartySlots)
        {
            return cc.Afflictions[AfflictionSlot.Charmed] != 0 || cc.Afflictions[AfflictionSlot.Insane] != 0 ? 0 : 2;
        }
        return cc.Afflictions[AfflictionSlot.Charmed] == 0 ? 0 : 1;
    }

    /// <summary>Death to every creature near the place that is not a ghost, spirit or undead nor dying: a focused slay each, its lines shown. An NPC target turns on a member.</summary>
    // orig: RadialDeath_ (combat.c); as the original behaves. eax caster, edx target, ebx the place; radius on the stack
    // C: the slay's second buffer is the caller's uninitialised stack; a focused slay never writes it, so it is taken as empty
    public void AreaDeath(int caster, int target, Vec3 place, float radius)
    {
        helpers.SoundAt(AreaSound, place);
        for (var m = targets.InRadius(place, radius); m != CreatureTable.NoTarget; m = table[m].NextInRadius)
        {
            var c = table[m];
            if (SparedBySafeMode(caster, m) || c.Type is { Class: 2 or 3 or 6 } || c.DeathState != 0)
            {
                continue;
            }
            var (first, _) = spellRules.Slay(m, caster, true);
            if (first != SlayLine.None)
            {
                effects.Log.Report(new SpellReport(SpellLineKind.Slay, (int)first, m, 0));
            }
            effects.Log.ShowMessages();
        }
        Provoke(target, caster);
    }

    /// <summary>
    /// The target is poisoned with the strength in the unit: one in play, alive, that can be hurt and is not stone; else, or when the poison does not take, a
    /// resisted line. Taken, its line, a member's share of the kill, the creature turns on its poisoner, the state is told and an NPC turns on a member.
    /// </summary>
    // orig: SpellPoison_ (combat.c); as the original behaves. eax target, edx caster; ebx and ecx pass through to PoisonMonster_
    public void Poison(int target, int caster, int strength, int unit)
    {
        if (target == CreatureTable.NoTarget || table[target].InUse == 0 || table[target].HitPoints <= 0)
        {
            return;
        }
        var c = table[target];
        if (landing.Invulnerable(target, 0) || c.DeathState == DeathStates.Stone || !specials.Poison(target, caster, strength, unit))
        {
            effects.Log.Report(new SpellReport(SpellLineKind.Text, LineAfflictionResisted, target, 0));
            return;
        }
        effects.Log.Report(new SpellReport(SpellLineKind.Text, LinePoisoned, target, 0));
        Noticed(target, caster);
        seams.StateTold(target);
        Provoke(target, caster);
    }

    // ---- cures, the party, mana, the hidden -------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// An affliction ends on a creature in play and alive, when it has it (1 afraid, 2 confused, 3 poisoned with its clock, 4 and 5 the sickness, 6 the second,
    /// 7 dazed, 8 charm, 9 the twelfth); the member's sheet too. Cured, the state is told and the line sent.
    /// </summary>
    // orig: CureMonster_ (combat.c); as the original behaves. eax creature, edx what is cured (1 to 9)
    // C: cure 5 tests affliction 10 but clears 9 and 10; cure 4 clears 9
    public void Cure(int mon, int cure)
    {
        if (mon == CreatureTable.NoTarget || table[mon].InUse == 0 || table[mon].DeathState != 0)
        {
            return;
        }
        var c = table[mon];
        var (tested, line) = cure switch
        {
            1 => ((int)AfflictionSlot.Blinded, 122),
            2 => ((int)AfflictionSlot.Insane, 124),
            3 => ((int)AfflictionSlot.PoisonStrength, 17),
            4 => ((int)AfflictionSlot.Nauseous, 128),
            5 => ((int)AfflictionSlot.Diseased, 129),
            6 => ((int)AfflictionSlot.Silenced, 132),
            7 => ((int)AfflictionSlot.Frightened, 133),
            8 => ((int)AfflictionSlot.Charmed, 149),
            9 => ((int)AfflictionSlot.Cursed, 151),
            _ => (-1, 0),
        };
        if (tested < 0 || c.Afflictions[tested] == 0)
        {
            return;
        }
        ReadOnlySpan<int> cleared = cure switch
        {
            3 => [(int)AfflictionSlot.PoisonStrength, (int)AfflictionSlot.PoisonPeriod, (int)AfflictionSlot.PoisonClock],
            5 => [(int)AfflictionSlot.Nauseous, (int)AfflictionSlot.Diseased],
            _ => [tested],
        };
        foreach (var a in cleared)
        {
            c.Afflictions[a] = 0;
            if (mon < CreatureTable.PartySlots)
            {
                c.MemberAfflictions[a] = 0;
            }
        }
        seams.StateTold(mon);
        effects.Log.Report(new SpellReport(SpellLineKind.Text, line, mon, 0));
    }

    /// <summary>
    /// An effect on every creature of the caster's side near the place, alive: 0 might for five minutes and dazed cured, 1 a heal of 2d8+2 focused (a fourth more and
    /// a draw for a healer), 2 armour for five minutes, 3 air, 4 enchantment 16 for three minutes, 5 the shadows for two; each focused by the caster.
    /// </summary>
    // orig: RadialParty_ (combat.c); as the original behaves. eax caster, edx the place; radius and kind on the stack
    public void PartyEffect(int caster, Vec3 place, float radius, int kind)
    {
        for (var m = targets.InRadius(place, radius); m != CreatureTable.NoTarget; m = table[m].NextInRadius)
        {
            var memberCaster = caster is >= 0 and < CreatureTable.PartySlots;
            if (memberCaster != m < CreatureTable.PartySlots || table[m].InUse == 0 || table[m].DeathState != 0)
            {
                continue;
            }
            switch (kind)
            {
                case 0:
                    enchantments.Add(m, 1, 1, spellRules.Focus(caster, 300000));
                    Cure(m, 7);
                    break;
                case 1:
                    var heal = spellRules.Focus(caster, damage.Roll(new Dice(2, 8, 2)));
                    if (sheet.TraitUsable(caster, (int)Trait.Healer))
                    {
                        heal += heal / 4 + random.Next(heal / 4);
                    }
                    if (spellRules.Heal(m, heal, false) is var healed and not HealLine.None)
                    {
                        effects.Log.Report(new SpellReport(SpellLineKind.Heal, (int)healed, m, healed == HealLine.CannotHeal ? 0 : spellRules.Healed));
                    }
                    break;
                case 2:
                    enchantments.Add(m, 8, 1, spellRules.Focus(caster, 300000));
                    break;
                case 3:
                    helpers.RefreshAir(m);
                    if (m < CreatureTable.PartySlots)
                    {
                        book.PanelStale[m] = true;
                        seams.StateTold(m);
                    }
                    break;
                case 4:
                    enchantments.Add(m, 16, 0, spellRules.Focus(caster, 180000));
                    effects.Log.Report(new SpellReport(SpellLineKind.Text, LinePartyEnchant16, m, 0));
                    break;
                case 5:
                    enchantments.Add(m, 4, 0, spellRules.Focus(caster, 120000));
                    effects.Log.Report(new SpellReport(SpellLineKind.Text, LinePartyEnchant4, m, 0));
                    break;
            }
        }
    }

    /// <summary>Each school's mana rises by the amount to its most (0: is filled); a member's school with no most is passed over, a creature with no type has none.</summary>
    // orig: ManaFood_ (combat.c); as the original behaves. eax creature, edx amount
    // C: the sum is compared signed as an int and stored as a word
    public void ManaFood(int mon, int amount)
    {
        for (var school = 0; school < Schools; school++)
        {
            short most;
            if (mon < CreatureTable.PartySlots)
            {
                most = party[mon]!.MaxMana[school];
                if (most == 0)
                {
                    continue;
                }
            }
            else if (table[mon].Type is { } type)
            {
                most = type.MaxMana[school];
            }
            else
            {
                continue;
            }
            if (amount != 0)
            {
                var sum = spellRules.Mana(mon, school) + amount;
                spellRules.SetMana(mon, school, (short)(sum > most ? most : sum));
            }
            else
            {
                spellRules.SetMana(mon, school, most);
            }
        }
    }

    /// <summary>Every creature in play near the place loses its hiding and shadow enchantments and its hidden marks (fading in, its light no longer dimmed); a changed one is told.</summary>
    // orig: RevealMonsters_ (combat.c); as the original behaves. eax the place; the range on the stack
    // C: an enchantment removed is not passed over: the list moves up under the same index
    public void Reveal(Vec3 place, float range)
    {
        for (var m = targets.InRadius(place, range); m != CreatureTable.NoTarget; m = table[m].NextInRadius)
        {
            var c = table[m];
            if (c.InUse == 0)
            {
                continue;
            }
            var changed = false;
            for (var i = 0; i < c.EnchantCount;)
            {
                if (c.EnchantKinds[i] is EnchantHiding or EnchantShadow)
                {
                    enchantments.Remove(m, i);
                    changed = true;
                    continue;
                }
                i++;
            }
            if ((c.AiFlags & (CreatureFlags.Hidden | CreatureFlags.Unseen)) != 0)
            {
                c.AiFlags &= ~(CreatureFlags.Hidden | CreatureFlags.Unseen);
                changed = true;
                if ((c.AiFlags & CreatureFlags.GhostLike) == 0)
                {
                    deeds.Fade(m, FadeIn, (sbyte)c.FadeLevel, 0, FadePeriod);
                }
                world.CreatureObjects[m].LightFlags &= unchecked((byte)~LightDimmedBit);
            }
            if (changed)
            {
                seams.StateTold(m);
            }
        }
    }

    // ---- shared steps ---------------------------------------------------------------------------------------------------------------------------------------

    // the caster's spell power trait: a fifth more and a draw of 2
    private int CasterBoost(int caster, int value) => sheet.HasTrait(caster, (int)Trait.Spellfire) ? value + (value / 5 + random.Next(2)) : value;

    // a member target's traits: 45 a fifth more, 46 a fifth less, 47 a fourth less, each with a draw of 2
    private int TargetWards(int target, int value)
    {
        if (sheet.HasTrait(target, (int)Trait.OathOfSwords))
        {
            value += value / 5 + random.Next(2);
        }
        if (sheet.HasTrait(target, (int)Trait.OathOfScrolls))
        {
            value -= value / 5 + random.Next(2);
        }
        return ResistanceWard(target, value);
    }

    // the target's spell resistance trait: a fourth less and a draw of 2
    private int ResistanceWard(int target, int value) => sheet.HasTrait(target, (int)Trait.ArcaneVoid) ? value - (value / 4 + random.Next(2)) : value;

    // past the full reach the value falls to nothing at the reach: value * (span - (distance - full)) / span in the register, chopped, never above the value
    private static int Lessened(int value, float span, float distance, float full)
    {
        var lessened = X87.Chop(value * ((double)span - ((double)distance - full)) / span);
        return value < lessened ? value : lessened;
    }

    // a member's area spell spares the party when the game is in safe mode above 2
    private bool SparedBySafeMode(int caster, int m) => caster is >= 0 and < CreatureTable.PartySlots && m < CreatureTable.PartySlots && spellWorld.SafeMode > SafeModeSparesParty;

    // orig: SpellDamage_ (combat.c); the other helpers' end too, as the original behaves: an NPC hit by a member's spell talks to it no more and turns on it
    private void Provoke(int target, int caster)
    {
        if (caster is < 0 or >= CreatureTable.PartySlots || target < CreatureTable.PartySlots)
        {
            return;
        }
        var t = table[target];
        if (t.Species == 0 || t.DeathState != 0)
        {
            return;
        }
        t.Npc = t.Npc!.Value with { TalkingTo = (sbyte)caster };
        decisions.SetTarget(target, caster, 1);
        seams.NpcReacts(target, caster, 0, 0);
    }

    // orig: MonsterAffli_ (combat.c), SpellPoison_ (combat.c); as the original behaves: a member shares the kill, a creature holds its target and,
    // with none, turns on the one who did it
    private void Noticed(int mon, int by)
    {
        if (by is >= 0 and < CreatureTable.PartySlots)
        {
            table[mon].Damagers |= (byte)(1 << by);
        }
        if (by >= 0 && mon >= CreatureTable.PartySlots)
        {
            var c = table[mon];
            var had = c.Target;
            c.TargetFlag = 1;
            if (had == CreatureTable.NoTarget)
            {
                decisions.SetTarget(mon, by, 1);
            }
        }
    }
}

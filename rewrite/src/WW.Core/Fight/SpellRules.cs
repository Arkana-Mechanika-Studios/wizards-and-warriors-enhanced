using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>What the fight reads of a spell's row (<c>gSpellData</c>, 48 bytes a row): the level and the flags.</summary>
/// <param name="Id">The external id (+0x20) that items and monsters name.</param>
/// <param name="Level">The spell level (+0x23): a scroll needs this much skill.</param>
/// <param name="Flags">The flags (+0x2B): bit 2 fizzles under water, bit 4 turns on its caster there.</param>
// orig: _gSpellData (spells.c); WW.Content's SpellRecord reads the whole row from the EXE
public readonly record struct SpellFacts(short Id, byte Level, byte Flags)
{
    /// <summary>The caster’s requested animation set (+0x2D).</summary>
    public byte CastAnimation { get; init; }
    /// <summary>The school whose mana pays for it (+0x22).</summary>
    public sbyte School { get; init; }
    /// <summary>The time it takes after casting, in ms (+0x26).</summary>
    public short CastTimeMs { get; init; }
    /// <summary>The mana it costs (+0x28).</summary>
    public short ManaCost { get; init; }
    /// <summary>How an AI picks its target (+0x2C): 0 and 1 a foe, 2 to 5 a friend (heal, cure, buff, raise), above that none.</summary>
    public byte Targeting { get; init; }
    /// <summary>What a member's ready spell aims at (+0x2A): 0 self or party, 1 a target, 2 only Spirit Eye; the ready target the spell ball sets.</summary>
    public byte NeedsTarget { get; init; }
    /// <summary>Bit of <see cref="Flags"/>: the spell needs a clear line to its target.</summary>
    public const byte NeedsLine = 1;
    /// <summary>Bit of <see cref="Flags"/>: the spell fizzles when its caster is under water.</summary>
    public const byte FizzlesUnderWater = 2;
    /// <summary>Bit of <see cref="Flags"/>: the spell hits its caster when it is under water.</summary>
    public const byte TurnsOnCasterUnderWater = 4;
}

/// <summary>How a heal went, as far as a line goes: none (the call wrote nothing), it could not heal, it healed.</summary>
// new: what HealMonster_ (combat.c) writes in its caller's buffer; the text is presentation's
public enum HealLine
{
    /// <summary>Nothing was written.</summary>
    None,
    /// <summary>The creature cannot be healed (written only when asked to show it).</summary>
    CannotHeal,
    /// <summary>It healed.</summary>
    Healed,
    /// <summary>A vampire healed.</summary>
    VampireHealed,
}

/// <summary>Which lines a slay wrote: the first buffer and the second.</summary>
// new: what SlayMonster_ (combat.c) writes in its two buffers; the text is presentation's
public enum SlayLine
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>The creature resisted, or lived.</summary>
    Resisted,
    /// <summary>The slaying blow.</summary>
    Struck,
    /// <summary>It died.</summary>
    Died,
}

/// <summary>
/// The small rules of spells the fight and the deeds use: an item's spell, the cap on summoning, being disabled, healing (and the power kill's heal), the mana drain,
/// turning to stone, being slain outright, and the caster's focus.
/// </summary>
// orig: ItemSpell_ (combat.c), TestForSummoning_ (combat.c), MonsterDisable_ (combat.c), HealMonster_ (combat.c)
// as the original behaves
// orig: EPowerKillTest_ (combat.c), ManaDrain_ (combat.c), StoneMonster_ (combat.c), SlayMonster_ (combat.c)
// as the original behaves
// orig: FocusValue_ (combat.c), CountConjureMonsters_ (genenc.c)
// as the original behaves; tests: WW.FunctionTests SpellAdapters
public sealed class SpellRules(CreatureTable table, Party party, IReadOnlyList<SpellFacts> spells, FightRules rules, SpecialAttacks specials, BlowLanding landing,
    CharacterSheet sheet, FightFlags flags, KillBook book, FightSounds sounds, GameRandom random, IFightSeams seams, IFightDeedSeams deeds, IFightSteps steps) : Items.IItemSpellIndex
{
    private const int NoSpell = -1;
    private const int MonsterSpells = 1000;
    private const int FullHeal = 10000;
    private const int ConjureCap = 6;
    private const int FocusMost = 20;
    private const int ResistStone = 5, ResistSlay = 4, StoneDraw = 125, SlayDraw = 150;
    private const int StoneMs = 3600000, SlayDamage = 100, SlayHitPoints = 2, NoKind = -1;
    private const float DisableScale = 1e-4f;
    private const int Schools = 6;
    private static ReadOnlySpan<short> Summonings => [1019, 1020, 1026, 1027, 1030, 1031, 1033, 1046, 1037, 1038, 1039];

    /// <summary>The spell row of an item's external spell id; an id of 1000 or more is a creature's spell and is itself; -1 none (an unknown id is an error line).</summary>
    // orig: ItemSpell_ (combat.c); checked against the original
    public int ItemSpell(int id)
    {
        var row = ItemSpellRow(spells, id);
        if (row == NoSpell && id > 0)
        {
            deeds.SpellNotFound(id);
        }
        return row;
    }

    /// <summary><see cref="ItemSpell"/> over a spell table, without the error line (the town's use rules).</summary>
    // orig: ItemSpell_ (combat.c); its search
    public static int ItemSpellRow(IReadOnlyList<SpellFacts> spells, int id)
    {
        if (id <= 0)
        {
            return NoSpell;
        }
        if (id >= MonsterSpells)
        {
            return id;
        }
        for (var i = 0; i < spells.Count; i++)
        {
            if (spells[i].Id == id)
            {
                return i;
            }
        }
        return NoSpell;
    }

    /// <summary>How a spell row is aimed (its byte +0x2C: 0 and 1 harm, 1 also helps, 2 to 5 help a friend, above that other); a creature's spell (1000 on) helps.</summary>
    // orig: GoodBadMagic_ (combat.c)
    // C: a row outside the table reads the bytes around it in the original; the C# answers -1 (no class) there
    public int GoodBadMagic(int spell) => spell >= MonsterSpells ? 1 : spell >= 0 && spell < spells.Count ? spells[spell].Targeting : NoSpell;

    /// <summary>Whether a spell row is the kind that works on the dead (its byte +0x2C is 5).</summary>
    // orig: ProcessAction_ (d6spoke.c); its test
    // C: a row outside the table (a creature's spell) reads past it in the original; the C# answers no
    public bool WorksOnTheDead(int spell) => spell >= 0 && spell < spells.Count && spells[spell].Targeting == RaiseTargeting;

    private const int RaiseTargeting = 5;

    /// <summary>A summoning spell is refused (-1) when the caster already has its cap of summoned creatures in play: a fifth of its level plus 2, at most 6.</summary>
    // orig: TestForSummoning_ (combat.c); checked against the original; the caster's type is read without a test, as the original does
    public int TestForSummoning(int mon, int spell)
    {
        if (!Summonings.Contains((short)spell))
        {
            return spell;
        }
        var cap = table[mon].Type!.Level / 5 + 2;
        cap = cap > ConjureCap ? ConjureCap : cap;
        return CountConjured(mon) >= cap ? NoSpell : spell;
    }

    // orig: CountConjureMonsters_ (genenc.c); as the original behaves: the summoned slots in play whose allegiance is the caster's slot plus one
    private int CountConjured(int mon)
    {
        var n = 0;
        foreach (var slot in flags.Conjured)
        {
            if (slot != CreatureTable.NoTarget && table[slot].InUse != 0 && table[slot].Afflictions[Affliction.Charmed] == mon + 1)
            {
                n++;
            }
        }
        return n;
    }

    /// <summary>The creature cannot act for a while: it takes the waiting action in its ready stance, and its clock is raised to the time (never lowered).</summary>
    // orig: MonsterDisable_ (combat.c); checked against the original
    // C: (int)(UserPhaseMult * 1e-4f * ticks): the float product then the int, in the register; the clock compares unsigned
    public void Disable(int mon, int ms)
    {
        var c = table[mon];
        c.Action = (ushort)CreatureAction.Waiting;
        c.ActionArg = CreatureAction.Waiting;
        c.Gait = 0;
        c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        seams.Animations.PlayAnimation(mon, c.ActionAnimation, -1, -1, -1);
        var t = (uint)X87.Chop((double)rules.PhaseMultiplier * DisableScale * ms);
        if (c.PhaseClock < t)
        {
            c.PhaseClock = t;
        }
    }

    /// <summary>
    /// The creature heals: not one out of play, dying or a vampire (unless a vampire's own heal); 10,000 is a full heal; a weakened one gets a draw of half plus a
    /// quarter, the healthy trait doubles it; never past the most hit points. A member's sheet and panel follow, the network is told, arrows in it drop.
    /// </summary>
    // orig: HealMonster_ (combat.c); as the original behaves (the C beside it reads the dying test as the creature's kind)
    public HealLine Heal(int mon, int amount, bool show)
    {
        if (mon == CreatureTable.NoTarget || table[mon].InUse == 0 || table[mon].DeathState != 0 || (sheet.HasTrait(mon, (int)Trait.Vampirism) && !flags.VampireHeal))
        {
            return show ? HealLine.CannotHeal : HealLine.None;
        }
        var c = table[mon];
        if (amount == FullHeal)
        {
            amount = c.MaxHitPoints - c.HitPoints;
        }
        if (c.Afflictions[Affliction.Diseased] != 0)
        {
            amount = random.Next(amount / 2) + amount / 4;
        }
        else if (sheet.TraitUsable(mon, (int)Trait.Regeneration))
        {
            amount += amount;
        }
        if (c.HitPoints + amount > c.MaxHitPoints)
        {
            amount = c.MaxHitPoints - c.HitPoints;
        }
        c.HitPoints += (short)amount;
        Healed = amount;
        var line = sheet.HasTrait(mon, (int)Trait.Vampirism) ? HealLine.VampireHealed : HealLine.Healed;
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberHitPoints = c.HitPoints;
            book.PanelStale[mon] = true;
        }
        seams.StateTold(mon);
        deeds.ArrowsDropped(mon);
        return line;
    }

    /// <summary>The hit points the last heal that wrote a healed line gave (the number its line shows: HealMonster_'s ebx, after the cap).</summary>
    public int Healed { get; private set; }

    /// <summary>A member with the power-kill trait heals by its kill: a draw of an eighth of the victim's most hit points plus an eighth, or below 4 a draw of all of them plus 1.</summary>
    // orig: EPowerKillTest_ (combat.c); as the original behaves; the heal is a vampire's own (the flag set around it)
    public void PowerKill(int killer, int victim)
    {
        if (killer is < 0 or >= CreatureTable.PartySlots || table[killer].InUse == 0 || table[killer].DeathState != 0)
        {
            return;
        }
        var heal = 0;
        if (sheet.TraitUsable(killer, (int)Trait.SoulDrain))
        {
            var top = table[victim].MaxHitPoints;
            var eighth = top / 8;
            heal = random.Next(eighth) + eighth;
            if (heal < 4)
            {
                heal = random.Next(top) + 1;
            }
        }
        if (heal == 0)
        {
            return;
        }
        flags.VampireHeal = true;
        Heal(killer, heal, false);
        flags.VampireHeal = false;
    }

    /// <summary>Each school's mana loses the percentage plus a draw of 2 (never below 0).</summary>
    // orig: ManaDrain_ (combat.c); as the original behaves; the draw is made only for a school with mana
    public void DrainMana(int mon, int percent)
    {
        for (var school = 0; school < Schools; school++)
        {
            var mana = Mana(mon, school);
            if (mana <= 0)
            {
                continue;
            }
            var loss = mana * percent / 100 + random.Next(2);
            loss = loss < 0 ? 0 : loss;
            var left = mana - loss;
            SetMana(mon, school, (short)(left < 0 ? 0 : left));
        }
    }

    /// <summary>A school's mana: a member's sheet, a creature's record.</summary>
    // orig: ManaDrain_ (combat.c); a member's mana (pc +472, six words); a creature's six words at +0x24C, of which the first four are the bytes of
    // afflictions 14 and 15 (the original's record shares them) and the last two lie after the afflictions (Creature.ManaTail)
    public short Mana(int mon, int school)
    {
        if (mon < CreatureTable.PartySlots)
        {
            return party[mon]!.Mana[school];
        }
        var c = table[mon];
        return school < 4 ? (short)(c.Afflictions[(int)Affliction.ManaLow + school / 2] >> (16 * (school & 1))) : c.ManaTail[school - 4];
    }

    /// <summary>Sets a school's mana.</summary>
    public void SetMana(int mon, int school, short value)
    {
        if (mon < CreatureTable.PartySlots)
        {
            party[mon]!.Mana[school] = value;
            return;
        }
        var c = table[mon];
        if (school >= 4)
        {
            c.ManaTail[school - 4] = value;
            return;
        }
        var shift = 16 * (school & 1);
        ref var word = ref c.Afflictions[(int)Affliction.ManaLow + school / 2];
        word = (int)(((uint)word & ~(0xFFFFu << shift)) | ((uint)(ushort)value << shift));
    }

    /// <summary>
    /// The creature may turn to stone: one in play, not dying, that can be hurt; the power is 100 (or 75 plus the focused caster's focus on 25) against its
    /// resistance of kind 5 and a draw of 125. True when it wrote a line (it resisted, or it is stone: dying 1, the sheet's mark, disabled an hour, told).
    /// </summary>
    // orig: StoneMonster_ (combat.c); as the original behaves
    public bool Petrify(int mon, int by, bool focused)
    {
        if (mon == CreatureTable.NoTarget || table[mon].InUse == 0 || table[mon].DeathState != 0 || landing.Invulnerable(mon, 0))
        {
            return false;
        }
        var power = focused ? Focus(by, 25) + 75 : 100;
        var resist = specials.Resist(mon, ResistStone, power, by);
        if (random.Next(StoneDraw) >= resist)
        {
            return true;
        }
        var c = table[mon];
        c.DeathState = DeathStates.Stone;
        if (mon < CreatureTable.PartySlots)
        {
            book.PanelStale[mon] = true;
            party[mon]!.Petrified = 1;
        }
        Disable(mon, StoneMs);
        seams.StateTold(mon);
        return true;
    }

    /// <summary>
    /// The creature may be slain outright: one in play, not yet dead, that can be hurt; the power is 125 (or 100 plus the focused caster's focus on 25) less its
    /// hit points, against its resistance of kind 4 and a draw of 150. Slain, it keeps at most 2 hit points and takes 100 damage with a hit sound. The lines it wrote.
    /// </summary>
    // orig: SlayMonster_ (combat.c); as the original behaves
    public (SlayLine First, SlayLine Second) Slay(int mon, int by, bool focused)
    {
        if (mon == CreatureTable.NoTarget || table[mon].InUse == 0 || table[mon].DeathState >= DeathStates.Dead || landing.Invulnerable(mon, 0))
        {
            return (SlayLine.None, SlayLine.None);
        }
        var power = focused ? Focus(by, 25) + 100 : 125;
        power -= table[mon].HitPoints;
        if (power < 1)
        {
            power = 0;
        }
        var resist = specials.Resist(mon, ResistSlay, power, by);
        if (random.Next(SlayDraw) >= resist)
        {
            return focused ? (SlayLine.Resisted, SlayLine.None) : (SlayLine.None, SlayLine.None);
        }
        var c = table[mon];
        if (c.HitPoints > SlayHitPoints)
        {
            c.HitPoints = SlayHitPoints;
        }
        var sound = sounds.Hit[random.Next(10)];
        steps.Hurt(mon, SlayDamage, by, sound, NoKind);
        var dead = c.DeathState >= DeathStates.Dead;
        if (focused)
        {
            return (dead ? SlayLine.Died : SlayLine.Resisted, SlayLine.None);
        }
        return (SlayLine.Struck, dead ? SlayLine.Died : SlayLine.Resisted);
    }

    /// <summary>
    /// A caster's focus raises a spell's value: a member's spell skill (two more with the focus trait), a creature's fifth of its level, a negative caster's own
    /// number made positive; less one, 1 to 20, as tenths added to the value. A caster out of play or dying adds nothing.
    /// </summary>
    // orig: FocusValue_ (combat.c); as the original behaves; C: the tenths are a signed division of value times the focus
    public int Focus(int mon, int value)
    {
        int focus;
        if (mon < 0)
        {
            focus = -mon;
        }
        else if (table[mon].InUse == 0 || table[mon].DeathState != 0)
        {
            return value;
        }
        else if (mon < CreatureTable.PartySlots)
        {
            focus = party[mon]!.SkillLevel(Skill.Sorcery);
            if (sheet.HasTrait(mon, (int)Trait.ChiMaster))
            {
                focus += 2;
            }
        }
        else
        {
            focus = table[mon].Type is { } type ? type.Level / 5 : 0;
        }
        focus--;
        if (focus < 1)
        {
            return value;
        }
        focus = focus > FocusMost ? FocusMost : focus;
        return value * focus / 10 + value;
    }
}

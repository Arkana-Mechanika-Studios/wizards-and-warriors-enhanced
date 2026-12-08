using WW.Core.Characters;
using WW.Core.Creatures;

namespace WW.Core.Fight;

/// <summary>One of a weapon's four special effects (item kind +0xC0, eight bytes each).</summary>
/// <param name="Kind">What it does: 1 stun, 2 to 4 chill, 5 daze, 6 fear, 7 poison, 8 stone, 9 slay, 10 mana drain, 15 a floor on affliction 10; 0 none.</param>
/// <param name="Chance">Its chance in percent.</param>
/// <param name="Amount">Its size: seconds drawn, poison's power, the percent drained.</param>
/// <param name="Bonus">Seconds added, or poison's seconds.</param>
// orig: SpecialAttacks_ (combat.c); the item kind's four entries it reads
public readonly record struct WeaponSpecial(byte Kind, byte Chance, short Amount, int Bonus);

/// <summary>
/// The special attacks of a weapon that has hit, and the resistance every affliction is rolled against: each effect rolls its chance and the victim's resistance
/// shortens or stops it; the attacker's traits add a daze, a chill and a chance to slay.
/// </summary>
// orig: SpecialAttacks_ (combat.c), ResistValue_ (combat.c), PCSpecialResist_ (combat.c), PoisonMonster_ (combat.c)
// as the original behaves; tests: WW.FunctionTests FightAdapters
public sealed class SpecialAttacks(CreatureTable table, Party party, IReadOnlyList<ItemKind> items, BlowLanding landing, CreatureDecisions decisions, FightFlags flags,
    GameRandom random, IFightSeams seams)
{
    private const int Specials = 4;
    private const int Stun = 1, ChillA = 2, ChillB = 3, ChillC = 4, Daze = 5, Fear = 6, Poisons = 7, Stone = 8, Slay = 9, ManaDrain = 10, Floor = 15;
    private const int ChillLineA = 208, ChillLineB = 209, ChillLineC = 73;
    private const int ResistHold = 2, ResistChill = 3, ResistFear = 13, ResistPoison = 9;

    /// <summary>
    /// A hit's special attacks on the victim. A victim that cannot be hurt or is not alive takes none. <paramref name="fromMissile"/> leaves out the attacker's own traits.
    /// </summary>
    // orig: SpecialAttacks_ (combat.c); as the original behaves
    // C: a line is shown only when the effect wrote one: the earlier line goes to the log and the new one takes its place; the daze and the chill always write theirs.
    // The buffer is emptied before each effect that rolls, not before the slay: a slay that writes nothing still shows the last line again.
    // Draws: each effect's chance then its own; then the stunner's, the daze, the frost's two, the chill, the slay
    public void Strike(int target, int attacker, int weapon, bool fromMissile)
    {
        if (landing.Invulnerable(target, 0) || table[target].DeathState >= 1)
        {
            return;
        }
        flags.NoMerlin = true;
        var dazeChance = 0;
        var dazeMs = 0;
        var chillChance = 0;
        var chillMs = 0;
        var chillLine = 0;
        var slayChance = 0;
        var held = false;   // the line buffer holds a line: an effect that writes none leaves the last one there
        var touched = false;
        BufferUnset = false;
        foreach (var e in items[weapon].Specials)
        {
            if (e.Kind == 0 || random.Next(100) >= e.Chance)
            {
                continue;
            }
            var said = false;
            var stoned = false;
            switch (e.Kind)
            {
                case Stun:
                {
                    var ms = 1000 * (random.Next(e.Amount) + e.Bonus);
                    var resisted = Resist(target, ResistHold, ms, attacker);
                    if (resisted > 0)
                    {
                        decisions.SetAffliction(target, (int)Affliction.Asleep, resisted + table[target].Afflictions[Affliction.Asleep]);
                        said = true;
                        seams.Disable(target, resisted);
                    }
                    break;
                }
                case ChillA or ChillB or ChillC:
                    chillLine = e.Kind == ChillA ? ChillLineA : e.Kind == ChillB ? ChillLineB : ChillLineC;
                    chillChance = 100;
                    chillMs = 1000 * (random.Next(e.Amount) + e.Bonus);
                    break;
                case Daze:
                    dazeChance = 100;
                    dazeMs = 1000 * (random.Next(e.Amount) + e.Bonus);
                    break;
                case Fear:
                {
                    var ms = 1000 * (random.Next(e.Amount) + e.Bonus);
                    var resisted = Resist(target, ResistFear, ms, attacker);
                    if (resisted > 0)
                    {
                        decisions.SetAffliction(target, (int)Affliction.Blinded, table[target].Afflictions[Affliction.Blinded] + resisted);
                        said = true;
                    }
                    break;
                }
                case Poisons:
                    said = Poison(target, attacker, e.Amount, e.Bonus);
                    break;
                case Stone:
                    said = seams.Petrify(target, attacker, 0);
                    // StoneMonster_ wrote combatstr[139] when it turned the creature to stone, [11] when it resisted
                    stoned = said && table[target].DeathState == DeathStates.Stone;
                    break;
                case Slay:
                    slayChance = 100;
                    break;
                case ManaDrain:
                    seams.DrainMana(target, e.Amount);
                    said = true;
                    break;
                case Floor:
                    if ((uint)e.Amount > (uint)table[target].Afflictions[Affliction.Diseased])
                    {
                        decisions.SetAffliction(target, (int)Affliction.Diseased, e.Amount);
                    }
                    said = true;
                    break;
            }
            held = said;
            touched = true;
            if (said)
            {
                Tell(target, e.Kind, stoned ? 1 : 0);
            }
        }
        if (!fromMissile && seams.Traits.TraitUsable(attacker, (int)Trait.WarCry))
        {
            var ms = 1000 * (random.Next(5) + 5);
            dazeChance += 15;
            if (ms > dazeMs)
            {
                dazeMs = ms;
            }
        }
        if (random.Next(100) < dazeChance)
        {
            var resisted = Resist(target, ResistHold, dazeMs, attacker);
            if (resisted > 0)
            {
                decisions.SetAffliction(target, (int)Affliction.Frightened, table[target].Afflictions[Affliction.Frightened] + resisted);
                held = true;
                Tell(target, Daze);
            }
        }
        if (!fromMissile && seams.Traits.TraitUsable(attacker, (int)Trait.StunningBlow))
        {
            if (chillLine == 0 || random.Next(100) < 15)
            {
                chillLine = ChillLineA;
            }
            chillChance += 15;
            var ms = 1000 * (random.Next(10) + 5);
            if (ms > chillMs)
            {
                chillMs = ms;
                chillLine = ChillLineA;
            }
        }
        if (random.Next(100) < chillChance)
        {
            var resisted = Resist(target, ResistChill, chillMs, attacker);
            if (resisted > 0)
            {
                decisions.SetAffliction(target, (int)Affliction.Paralyzed, table[target].Afflictions[Affliction.Paralyzed] + resisted);
                seams.Disable(target, resisted);
                held = true;
                Tell(target, chillLine);
            }
        }
        if (!fromMissile)
        {
            if (attacker < CreatureTable.PartySlots)
            {
                var sum = slayChance + party[attacker]!.SkillLevel(Skill.Deathstrike);
                slayChance = sum != 0 ? sum + 4 : sum;
            }
            if (seams.Traits.TraitUsable(attacker, (int)Trait.LethalFist))
            {
                slayChance += 10;
            }
        }
        if (random.Next(100) < slayChance)
        {
            Slays(target, attacker, held, touched);
        }
        flags.NoMerlin = false;
    }

    // the last strike's slay: SlayMonster_'s two buffers, each sent when it holds a line (the report's Special is the SlayLine)
    // orig: SpecialAttacks_ (combat.c), SlayMonster_ (combat.c)
    private void Slays(int target, int attacker, bool held, bool touched)
    {
        var (first, second) = seams.Slay(target, attacker, 0);
        var wrote = first != SlayLine.None;
        BufferUnset = !wrote && !held && !touched;
        if (!wrote && !held)
        {
            return;
        }
        foreach (var line in new[] { first, second }.Where(l => l != SlayLine.None))
        {
            seams.Log.Report(new FightReport(FightLine.Effect, target, attacker, 0, 0, Slay, (int)line));
        }
        seams.StateTold(target);
    }

    /// <summary>
    /// The last strike's slay was reported on a line buffer no effect had touched: the original reads an uninitialised stack byte there, so this C# reports it
    /// as the game would with a 0 there (no report) only when the slay wrote its own line.
    /// </summary>
    public bool BufferUnset { get; private set; }

    // a line of an effect: the state is told, the line before it goes to the log
    private void Tell(int target, int what, int special = 0)
    {
        seams.StateTold(target);
        seams.Log.Report(new FightReport(FightLine.Effect, target, -1, 0, 0, what, special));
    }

    /// <summary>
    /// What gets through of an affliction's amount against the creature's resistance of a kind: a full resistance roll stops it all, otherwise it is shortened by up to
    /// the resistance in percent. A creature that cannot be hurt by the kind resists all; no creature or no kind resists nothing.
    /// </summary>
    // orig: ResistValue_ (combat.c); as the original behaves
    // C: the creature that cannot be hurt is asked with the resistance's kind as the blow's kind; an attacker below 0 counts its own number, made positive, as both its level
    // and its composure; a member's resistance has its sheet's bonus and a draw of a tenth of its willpower; the Merlin bonus is left out while a weapon's specials roll
    public int Resist(int target, int kind, int amount, int attacker)
    {
        if (target < 0)
        {
            return amount;
        }
        if (landing.Invulnerable(target, kind))
        {
            return 0;
        }
        if (kind < 0)
        {
            return amount;
        }
        var t = table[target];
        int resist = t.Resistances[kind];
        if (target < CreatureTable.PartySlots)
        {
            var pc = party[target]!;
            resist += MemberResist(pc, kind);
            resist += random.Next(pc.Willpower / 10);
        }
        int attackerLevel = 0, attackerComposure = 0;
        if (attacker < 0)
        {
            attackerLevel = attackerComposure = attacker == int.MinValue ? attacker : -attacker;
        }
        else if (attacker < CreatureTable.PartySlots)
        {
            attackerLevel = party[attacker]!.SkillLevel(Skill.Sorcery);
            attackerComposure = table[attacker].Composure;
        }
        else if (table[attacker].Type is { } at)
        {
            attackerLevel = at.Level / 5;
            attackerComposure = table[attacker].Composure;
        }
        int targetLevel = 0, targetComposure = 0;
        if (target < CreatureTable.PartySlots)
        {
            targetLevel = party[target]!.SkillLevel(Skill.Sorcery);
            targetComposure = t.Composure;
        }
        else if (t.Type is { } tt)
        {
            targetLevel = tt.Level / 5;
            targetComposure = t.Composure;
        }
        if (!flags.NoMerlin && (t.Status & CreatureStatus.ResistBoost) != 0)
        {
            resist += 50;
        }
        if (resist < 95)
        {
            resist += (targetComposure - attackerComposure) * resist / 10;
            if (resist < 0)
            {
                resist = 0;
            }
        }
        if (random.Next(100) < resist)
        {
            return 0;
        }
        resist += (targetLevel - attackerLevel) * resist / 10;
        if (resist < 0)
        {
            resist = 0;
        }
        resist /= 2;
        resist += random.Next(resist);
        amount -= amount * resist / 100;
        return amount < 0 ? 0 : amount;
    }

    /// <summary>A party member's resistance from its traits and its constitution, by kind: trait 52 gives 10 to all.</summary>
    // orig: PCSpecialResist_ (combat.c); as the original behaves; C: kind 2 counts the sixth ability twice; kinds outside 1 to 14 get the base alone
    public static int MemberResist(PartyMember pc, int kind)
    {
        var r = pc.HasTrait(Trait.LuckyCharm) ? 10 : 0;
        int toughness = pc.Abilities[6];
        switch (kind)
        {
            case 1:
                return pc.HasTrait(Trait.Firebrand) ? r + 25 : r;
            case 2:
                r += toughness;
                goto case 3;
            case 3:
                r += toughness;
                return pc.HasTrait(Trait.InvincibleWill) ? r + 50 : r;
            case 4:
                if (pc.HasTrait(Trait.DivineAura))
                {
                    r += 50;
                }
                return r + toughness;
            case 9:
                return pc.HasTrait(Trait.Snakeskin) ? r + 50 : r;
            case 12:
                if (pc.HasTrait(Trait.Mindspeak))
                {
                    r += 25;
                }
                return r + toughness;
            case 14:
                return r + toughness;
            default:
                return r;
        }
    }

    /// <summary>
    /// The creature is poisoned with a power for some seconds a unit: a strong resistance trades power for time; an existing poison keeps the stronger power and a third
    /// of the weaker, and its time left is held to the new duration. True when it took (the original's line).
    /// </summary>
    // orig: PoisonMonster_ (combat.c)
    // as the original behaves; C: the time left is the unsigned milliseconds over 1,000; a poison with under a second left takes the whole duration
    public bool Poison(int target, int attacker, int power, int unit)
    {
        var share = Resist(target, ResistPoison, 100, attacker);
        if (share == 0)
        {
            return false;
        }
        while (power > 1 && share <= 50)
        {
            power /= 2;
            share += share;
        }
        var duration = unit;
        while (share < 100)
        {
            share += share;
            duration += unit;
        }
        var c = table[target];
        var old = c.Afflictions[Affliction.PoisonStrength];
        var left = (int)((uint)c.Afflictions[Affliction.PoisonPeriod] / 1000u);
        if (left < 1)
        {
            left = duration;
        }
        var strength = old < power ? power + old / 3 : old + power / 3;
        if (strength < 1)
        {
            strength = 1;
        }
        if (left > duration)
        {
            left = duration;
        }
        decisions.SetAffliction(target, (int)Affliction.PoisonStrength, strength);
        decisions.SetAffliction(target, (int)Affliction.PoisonPeriod, 1000 * left);
        decisions.SetAffliction(target, (int)Affliction.PoisonClock, 0);
        return true;
    }
}

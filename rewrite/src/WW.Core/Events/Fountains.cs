using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>A magic fountain: the prop it is, the effects it may have, how strong they are, how long it rests after a drink, and each member's rest left.</summary>
// orig: _gFountain (fountain.c); 40 bytes a fountain
// the prop's number, the effects' bits (+4), a word (+8, not read), the power (+0xA), the rest (+0xC), six timers (+0x10)
public sealed class Fountain
{
    /// <summary>How many effects a fountain's bits can name.</summary>
    public const int Effects = 11;

    /// <summary>The prop it is, by its object id (<c>GetObjNum_</c>'s).</summary>
    public int Object;

    /// <summary>One bit per effect it may have (bit n: effect n of <see cref="FountainEffect"/>).</summary>
    public int EffectBits;

    /// <summary>The effect's strength: that many six-sided dice plus itself.</summary>
    public short Power;

    /// <summary>The turns it rests for a member after that member's drink.</summary>
    public int Rest;

    /// <summary>Per member: the turns until it works again.</summary>
    public int[] Timer { get; } = new int[CreatureTable.PartySlots];
}

/// <summary>What a fountain can do, by its bit.</summary>
// orig: FountainEffect_ (fountain.c); its jump table (effects 5 and 8 do nothing)
public enum FountainEffect
{
    /// <summary>Tiredness goes down.</summary>
    Rest = 0,
    /// <summary>Hit points come back.</summary>
    Heal = 1,
    /// <summary>The afflictions 4 to 10 end.</summary>
    Cure = 2,
    /// <summary>Both: hit points come back and the afflictions end.</summary>
    HealAndCure = 3,
    /// <summary>Poison.</summary>
    Poison = 4,
    /// <summary>Affliction 3 for the amount in seconds, and held as long.</summary>
    Daze = 6,
    /// <summary>Out for an hour: death state 1.</summary>
    Sleep = 7,
    /// <summary>Every school's mana goes up.</summary>
    ManaUp = 9,
    /// <summary>Every school's mana goes down.</summary>
    ManaDown = 10,
}

/// <summary>What a fountain's effect asks of the fight and the sheet.</summary>
// orig: FountainEffect_ (fountain.c); its callees
public interface IFountainSeams
{
    /// <summary>Dice with a bonus.</summary>
    // orig: DamageDice_ (combat.c) seam
    int Dice(int count, int sides, int bonus);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    ITraitQueries Traits { get; }

    /// <summary>An affliction is set.</summary>
    // orig: SetAffli_ (combat.c) seam
    void SetAffliction(int mon, int kind, int value);

    /// <summary>The creature is poisoned by nobody (-1) with a power for 30: whether the poison took.</summary>
    // orig: PoisonMonster_ (combat.c) seam; the byte it writes through its last argument
    bool Poison(int mon, int by, int power, int time);

    /// <summary>An affliction grows by an amount.</summary>
    // orig: SetAffliAcc_ (combat.c) seam
    void AddAffliction(int mon, int kind, int amount);

    /// <summary>The creature is held for a time.</summary>
    // orig: MonsterDisable_ (combat.c) seam
    void Disable(int mon, int milliseconds);

    /// <summary>The member's record is told to the network.</summary>
    // orig: NetMsg_PMAN_ (network.c) seam
    void TellMember(int member);

    /// <summary>The arrows stuck in the creature fall.</summary>
    // orig: DropArrowAttachments_ (treasure.c) seam
    void DropArrows(int mon);

    /// <summary>A line of the game's strings with the member's name in it is shown to the member's player (for 1,000, in colour 15).</summary>
    // orig: CombatMessage_ (combat.c) seam; with sprintf_ of spokestr[line] and MyName_ (combat.c)
    void Message(int member, int line);
}

/// <summary>
/// A member drinks from a magic fountain: unless the fountain still rests for it, one of the fountain's effects, drawn, takes place with an amount rolled from the
/// fountain's power, and a line says which; a resting fountain, one with no effect, or an effect that does nothing gives the "nothing happens" line.
/// </summary>
// orig: FountainEffect_ (fountain.c); as the original behaves and its jump table; tests: WW.FunctionTests Replay11bAdapters
public sealed class FountainRules(CreatureTable table, IReadOnlyList<PartyMember?> members, IReadOnlyList<Fountain> fountains, bool[] panelDirty, GameRandom random, IFountainSeams seams)
{
    private const int DiceSides = 6;
    private const int NoHealingTrait = 0x2B, DoubleHealingTrait = 0x32;
    private const int FirstCured = 4, LastCured = 10;
    private const int PoisonTime = 30, Nobody = -1;
    private const int DazeAffliction = 3, MsPerSecond = 1000;
    private const int SleepMs = 3600000;
    private const int NothingLine = 129, FirstEffectLine = 130;

    /// <summary>Member <paramref name="mon"/> drinks from fountain <paramref name="fountain"/>.</summary>
    public void Drink(int mon, int fountain)
    {
        var c = table[mon];
        if (c.InUse == 0 || c.DeathState != 0)
        {
            return;
        }
        var f = fountains[fountain];
        if (f.Timer[mon] > 0 || !Effect(mon, c, f))
        {
            seams.Message(mon, NothingLine);
        }
    }

    // the fountain's effect on the member: false when nothing happened
    // orig: FountainEffect_ (fountain.c)
    private bool Effect(int mon, Creature c, Fountain f)
    {
        f.Timer[mon] = f.Rest;
        Span<int> may = stackalloc int[Fountain.Effects];
        var count = 0;
        for (var bit = 0; bit < Fountain.Effects; bit++)
        {
            if ((f.EffectBits & 1 << bit) != 0)
            {
                may[count++] = bit;
            }
        }
        if (count <= 0)
        {
            return false;
        }
        var amount = seams.Dice(f.Power, DiceSides, f.Power);
        var effect = (FountainEffect)may[random.Next(count)];
        var member = members[mon]!;
        var healed = false;
        switch (effect)
        {
            case FountainEffect.Rest:
                c.Fatigue = (short)(c.Fatigue - amount);
                member.Fatigue = c.Fatigue = c.Fatigue < 0 ? (short)0 : c.Fatigue;
                healed = true;
                break;
            case FountainEffect.Heal or FountainEffect.Cure or FountainEffect.HealAndCure:
                if (seams.Traits.HasTrait(mon, NoHealingTrait))
                {
                    return false;
                }
                HealOrCure(mon, c, effect, seams.Traits.TraitUsable(mon, DoubleHealingTrait) ? amount + amount : amount);
                healed = true;
                break;
            case FountainEffect.Poison:
                if (!seams.Poison(mon, Nobody, f.Power, PoisonTime))
                {
                    return false;
                }
                break;
            case FountainEffect.Daze:
                seams.AddAffliction(mon, DazeAffliction, amount * MsPerSecond);
                seams.Disable(mon, amount * MsPerSecond);
                break;
            case FountainEffect.Sleep:
                c.DeathState = 1;
                member.Petrified = 1;
                seams.Disable(mon, SleepMs);
                break;
            case FountainEffect.ManaUp or FountainEffect.ManaDown:
                ChangeMana(member, effect == FountainEffect.ManaUp ? amount : -amount);
                break;
            default:
                return false;
        }
        panelDirty[mon] = true;
        seams.TellMember(mon);
        if (healed)
        {
            seams.DropArrows(mon);
        }
        seams.Message(mon, FirstEffectLine + (int)effect);
        return true;
    }

    // every school that has any mana gains or loses the amount, kept between 0 and its most (the sum is a word's)
    private static void ChangeMana(PartyMember member, int by)
    {
        for (var school = 0; school < member.Mana.Length; school++)
        {
            if (member.MaxMana[school] <= 0)
            {
                continue;
            }
            var mana = (short)(member.Mana[school] + by);
            member.Mana[school] = by > 0 ? (mana > member.MaxMana[school] ? member.MaxMana[school] : mana) : mana < 0 ? (short)0 : mana;
        }
    }

    // hit points up to their most, unless the effect only cures; the afflictions 4 to 10 ended, unless it only heals
    private void HealOrCure(int mon, Creature c, FountainEffect effect, int amount)
    {
        if (effect != FountainEffect.Cure)
        {
            c.HitPoints = (short)(c.HitPoints + amount);
            if (c.HitPoints > c.MaxHitPoints)
            {
                c.HitPoints = c.MaxHitPoints;
            }
            c.MemberHitPoints = c.HitPoints;
        }
        if (effect != FountainEffect.Heal)
        {
            for (var kind = FirstCured; kind <= LastCured; kind++)
            {
                seams.SetAffliction(mon, kind, 0);
            }
        }
    }
}

/// <summary>
/// A member drinks at a fountain prop it reached: only from standing or walking; the fountain is found by its object's tag, and a prop that is a fountain has its
/// effect (<see cref="FountainRules"/>). Each game minute every fountain's rest for each member runs down by one.
/// </summary>
// orig: FountainDrink_, FountainUpdate_ (fountain.c); as the original behaves
public sealed class FountainDrinking(CreatureTable table, IReadOnlyList<Fountain> fountains, FountainRules rules, Func<int, uint> tagOf, Func<uint, bool> isFountainProp)
{
    private const uint PropBit = 0x08000000;

    /// <summary>Member <paramref name="mon"/> drinks at the object <paramref name="tag"/>: 0 when a fountain is that object, -1 when none is or the member is busy.</summary>
    // orig: FountainDrink_ (fountain.c); C: the fountain's object found but not a fountain prop answers 0 too
    public int Drink(int mon, uint tag)
    {
        if (table[mon].Action is not (0 or 1))
        {
            return -1;
        }
        for (var i = 0; i < fountains.Count; i++)
        {
            var objectTag = tagOf(fountains[i].Object);
            if (objectTag != tag)
            {
                continue;
            }
            if ((objectTag & PropBit) != 0 && isFountainProp(objectTag))
            {
                rules.Drink(mon, i);
            }
            return 0;
        }
        return -1;
    }

    /// <summary>A game minute: each fountain's rest for each member runs down by one, where the rules run (single play, or the network's controller).</summary>
    // orig: FountainUpdate_ (fountain.c); RestUp_ calls it
    public void Minute(bool rulesHere)
    {
        if (!rulesHere)
        {
            return;
        }
        foreach (var f in fountains)
        {
            for (var m = 0; m < f.Timer.Length; m++)
            {
                if (f.Timer[m] > 0)
                {
                    f.Timer[m]--;
                }
            }
        }
    }
}

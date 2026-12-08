using WW.Core.Creatures;
using WW.Core.Items;

namespace WW.Core.Characters;

/// <summary>
/// The air a creature has under water: the breath of its own lungs and, for a party member, the air held by two worn items (kinds 0xD5 and 0xDD, which hold
/// 120 and 600 when filled). The larger item counts only while the smaller is worn too. A member with trait 37 uses half the air.
/// </summary>
// orig: GetMaxAirSupply_, GetCurrAirSupply_, ChangeAirSupply_, UseAirSupply_
// orig: RefreshAirSupply_ (pccreate.c)
// as the original behaves; tests: WW.FunctionTests AirAdapters
public sealed class AirSupply(CreatureTable table, Party party, CharacterSheet sheet)
{
    /// <summary>The worn item that holds air (meaning of the kind's name UNCERTAIN).</summary>
    public const int SmallTank = 0xD5;
    /// <summary>The worn item that holds more air; it counts only beside <see cref="SmallTank"/>.</summary>
    public const int LargeTank = 0xDD;

    private const int SmallTankAir = 120, LargeTankAir = 600;
    private const int MostSwimPoints = 3000, SwimPointsPerBreath = 50;
    private const int BreathBeyondScore = 10;
    private const int FirstBreathClock = 4000;

    /// <summary>The most air a creature can have, its lungs' from <paramref name="score"/>: the score plus 10, a member's plus a fiftieth of its swimming points (at most 3,000), and its tanks.</summary>
    // orig: GetMaxAirSupply_ (pccreate.c); as the original behaves
    // C: it also sets the lungs' most (+0x282) and clears the time towards the next cost; the large tank is looked for only when the small one is worn,
    // C: and the small one's 120 counts even when the large one is not; the swimming points are the word at pc +0x166 (skill 19)
    public int Max(int mon, int score)
    {
        var c = table[mon];
        c.BreathMax = (short)(score + BreathBeyondScore);
        c.AirDamage = 0;
        if (mon >= Party.Size)
        {
            return c.BreathMax;
        }
        var member = party[mon]!;
        int points = member.SkillPoints[(int)Skill.Athletics];
        if (points > MostSwimPoints)
        {
            points = MostSwimPoints;
        }
        c.BreathMax = (short)(c.BreathMax + points / SwimPointsPerBreath);
        int most = c.BreathMax;
        if (Inventory.FindWorn(member, SmallTank) == Inventory.None)
        {
            return most;
        }
        most += SmallTankAir;
        return Inventory.FindWorn(member, LargeTank) == Inventory.None ? most : most + LargeTankAir;
    }

    /// <summary>The air a creature has: its lungs' and, for a member, what its tanks hold.</summary>
    // orig: GetCurrAirSupply_ (pccreate.c); as the original behaves
    // C: the large tank is looked for only when the small one is worn
    public int Current(int mon)
    {
        int air = table[mon].Breath;
        if (mon >= Party.Size)
        {
            return air;
        }
        var member = party[mon]!;
        var small = Inventory.FindWorn(member, SmallTank);
        if (small == Inventory.None)
        {
            return air;
        }
        air += member.Items[small].Charges;
        var large = Inventory.FindWorn(member, LargeTank);
        return large == Inventory.None ? air : air + member.Items[large].Charges;
    }

    /// <summary>The creature's most air and air are reckoned again (its gear or its score changed).</summary>
    // orig: ChangeAirSupply_ (pccreate.c); as the original behaves
    // C: edx passes through to GetMaxAirSupply_ untouched: the score is the caller's edx
    public void Change(int mon, int score)
    {
        var c = table[mon];
        c.AirMax = Max(mon, score);
        c.Air = Current(mon);
    }

    /// <summary>The creature uses air: a member's small tank first, then its large one, then its lungs.</summary>
    // orig: UseAirSupply_ (pccreate.c); as the original behaves
    // C: the half is taken toward zero; a tank that holds more than the cost pays it all and the lungs and the time towards the next cost are left alone;
    // C: the lungs' breath is a word, cut by the rest or emptied when the rest is as much or more
    public void Use(int mon, int amount)
    {
        if (sheet.TraitUsable(mon, (int)Trait.IronLung))
        {
            amount -= amount / 2;
        }
        var c = table[mon];
        c.Air -= amount;
        if (mon < Party.Size && TanksPayAll(party[mon]!, ref amount))
        {
            return;
        }
        c.Breath = amount < c.Breath ? (short)(c.Breath - amount) : (short)0;
        c.AirDamage = 0;
    }

    // the tanks pay what they can: true when one of them paid it all
    // orig: UseAirSupply_ (pccreate.c); as the original behaves
    private static bool TanksPayAll(PartyMember member, ref int amount)
    {
        var small = Inventory.FindWorn(member, SmallTank);
        if (small == Inventory.None)
        {
            return false;
        }
        if (Pay(member.Items[small], ref amount))
        {
            return true;
        }
        var large = Inventory.FindWorn(member, LargeTank);
        return large != Inventory.None && Pay(member.Items[large], ref amount);
    }

    // a tank holding more than the cost pays it all (true); otherwise it is emptied and the cost falls by what it held
    private static bool Pay(Fight.InventoryItem tank, ref int amount)
    {
        if (amount < tank.Charges)
        {
            tank.Charges -= amount;
            return true;
        }
        amount -= tank.Charges;
        tank.Charges = 0;
        return false;
    }

    /// <summary>The creature's air is full again: its lungs to their most, its air to its most, a member's worn tanks filled; the first breath under water comes after 4 seconds.</summary>
    // orig: RefreshAirSupply_ (pccreate.c); as the original behaves
    // C: each tank is looked for on its own here (unlike the other four); the most air is not reckoned again
    public void Refresh(int mon)
    {
        if (mon < Party.Size)
        {
            var member = party[mon]!;
            Fill(member, SmallTank, SmallTankAir);
            Fill(member, LargeTank, LargeTankAir);
        }
        var c = table[mon];
        c.AirDamage = 0;
        c.AirClock = FirstBreathClock;
        c.Breath = c.BreathMax;
        c.Air = c.AirMax;
    }

    private static void Fill(PartyMember member, int kind, int air)
    {
        var slot = Inventory.FindWorn(member, kind);
        if (slot != Inventory.None)
        {
            member.Items[slot].Charges = air;
        }
    }
}

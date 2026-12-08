using WW.Core.Creatures;

namespace WW.Core.Characters;

/// <summary>What the party's rest calls and does not own: the fountains, the torches, the worn items' curses, a vampire's bleeding to death and its lines, the network.</summary>
// new: the boundary of RestUp_ (d6spoke.c)
public interface IPartyRestSeams
{
    /// <summary>The fountains' minute.</summary>
    // orig: FountainUpdate_ (fountain.c) seam
    void Fountains();

    /// <summary>A member's torches burn down a minute.</summary>
    // orig: DrainTorches_ (d6spoke.c) seam
    void DrainTorches(int member);

    /// <summary>A member's worn items' minute: the curse bits that hold back its healing (2) and its mana (4).</summary>
    // orig: CheckPCItemCurses_ (d6spoke.c) seam (eax the member, edx the rest minute); C#: ItemUse.WornTick
    int WornItems(int member, int minute);

    /// <summary>A vampire out of blood takes 1,000 damage, from no one.</summary>
    // orig: DamageMonster_ (combat.c) seam (edx 1000, ebx -1, the stack words -1 and -1); C#: Damage.Hurt
    void BleedOut(int member);

    /// <summary>A vampire's line: it has bled to death, or its blood runs low.</summary>
    // orig: CombatMessage_ (combat.c) seam; the texts it shows are the pointers (dead) and (weak), formatted with MyName_
    void VampireLine(int member, bool dead);

    /// <summary>The member's sheet is told to the other players (and, for this machine's player, its screen redrawn).</summary>
    // orig: NetMsg_PMAN_ (network.c) seam; _gLexiClear (d6spoke.c) set for the local player's member
    void Told(int member, bool localPlayers);
}

/// <summary>The party's rest clock: real milliseconds toward the next game minute, the minutes rested and each member's mana fraction.</summary>
// orig: _gRestTime, _gRestMinute (d6spoke.c), _manaAccum (d6glob.c)
public sealed class RestState
{
    /// <summary>Real milliseconds collected toward the next game minute (<c>gRestTime</c>).</summary>
    public int Time;

    /// <summary>Game minutes rested so far (<c>gRestMinute</c>).</summary>
    public int Minute;

    /// <summary>Each member's mana not yet whole (<c>manaAccum</c>, floats).</summary>
    public float[] ManaFraction { get; } = new float[Party.Size];
}

/// <summary>
/// The party's game minute: every 60,000 / clock-speed real milliseconds outside a fight, every second minute one random bit of each NPC's 32 memory bits is
/// forgotten, the fountains and each living member's torches run a minute, and each member able to rest gets its fatigue back by one, then heals (a vampire bleeds)
/// and regains mana at rates set by its fortitude and its spirituality.
/// </summary>
// orig: RestUp_ (d6spoke.c); as the original behaves (the walk's frame left it out, and its forgetting draws 160 numbers every second minute);
// tests: WW.FunctionTests RestAdapters
public sealed class PartyRest(CreatureTable table, Party party, CharacterSheet sheet, uint[] mindBits, GameRandom random, RestState state, bool[] panelDirty, IPartyRestSeams seams)
{
    private const int MinuteMs = 60000, MindBitsForgotten = 31, FortitudeAbility = 5, SpiritualityAbility = 2;
    private const int MostInterval = 60, MostVampireInterval = 10, WeakBlood = 20;
    private const int NoHealingCurse = 2, NoManaCurse = 4;
    private const double ManaPerMinute = 10.0;

    /// <summary>One frame of the rest: <paramref name="frameMs"/> real milliseconds; nothing off the network's controller or in a fight.</summary>
    /// <param name="frameMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
    /// <param name="clockSpeed">The world clock's speed (<c>gWorldClockSpeed</c>): game seconds per real second.</param>
    /// <param name="rulesHere">Single play, or this machine controls the network game.</param>
    /// <param name="ramping">The fight ramps (<c>gMonstersRamping</c>).</param>
    /// <param name="partyOrder">The party's slots in order (<c>gPartyI</c>, <c>gPartyN</c>).</param>
    /// <param name="localPlayer">This machine's player (<c>gLocalPlayer</c>).</param>
    // orig: RestUp_ (d6spoke.c); as the original behaves
    // C: at most one minute a call, the rest carries over; the minute's length is an int division (60000 / speed)
    public void Run(int frameMs, int clockSpeed, bool rulesHere, bool ramping, IReadOnlyList<int> partyOrder, int localPlayer)
    {
        if (!rulesHere || ramping)
        {
            return;
        }
        state.Time += frameMs;
        var minuteMs = MinuteMs / clockSpeed;
        if (minuteMs > state.Time)
        {
            return;
        }
        if (state.Minute % 2 == 0)
        {
            Forget();
        }
        seams.Fountains();
        state.Time -= minuteMs;
        state.Minute++;
        foreach (var member in partyOrder)
        {
            if (table[member].InUse != 0)
            {
                Rest(member, localPlayer);
            }
        }
    }

    // every second minute each NPC forgets one of its first 31 memory bits, drawn at random (bit 31 is never drawn)
    // orig: RestUp_ (d6spoke.c);: Random_(31) before each word is read
    private void Forget()
    {
        for (var i = 0; i < mindBits.Length; i++)
        {
            var bit = random.Next(MindBitsForgotten);
            mindBits[i] &= ~(1u << bit);
        }
    }

    // one member's minute: torches, then, for a member whose life state is 0, its worn items, its fatigue, its blood or healing, its mana; the network is told of a change
    // orig: RestUp_ (d6spoke.c)
    private void Rest(int member, int localPlayer)
    {
        seams.DrainTorches(member);
        var pc = party[member]!;
        if (pc.Petrified != 0)
        {
            return;
        }
        var changed = seams.WornItems(member, state.Minute);
        var c = table[member];
        if (pc.FatigueLimit < c.Fatigue)
        {
            c.Fatigue = pc.FatigueLimit;
        }
        c.Fatigue = c.Fatigue <= 0 ? (short)0 : (short)(c.Fatigue - 1);
        pc.Fatigue = c.Fatigue;
        if (sheet.TraitUsable(member, (int)Trait.Vampirism))
        {
            if (Bleed(member, pc, c))
            {
                changed = 1;
                panelDirty[member] = true;
            }
        }
        else if (Heal(member, pc, c, changed))
        {
            changed = 1;
            panelDirty[member] = true;
        }
        if (RegainMana(member, pc, changed))
        {
            changed = 1;
            panelDirty[member] = true;
        }
        if (changed != 0)
        {
            seams.Told(member, localPlayer == pc.Player);
        }
    }

    // a vampire loses a hit point every fortitude / 2 minutes (1 to 10); at 1 it takes 1,000 damage instead and its line says whether it died, below 20 it is warned
    // orig: RestUp_ (d6spoke.c)
    private bool Bleed(int member, PartyMember pc, Physics.Creature c)
    {
        var interval = Clamp(pc.Abilities[FortitudeAbility] / 2, MostVampireInterval);
        if (state.Minute % interval != 0)
        {
            return false;
        }
        if (c.HitPoints <= 1)
        {
            c.HitPoints = 1;
            seams.BleedOut(member);
            if (c.DeathState != 0)
            {
                seams.VampireLine(member, dead: true);
            }
        }
        else
        {
            var hp = (short)(c.HitPoints - 1);
            c.HitPoints = hp;
            c.MemberHitPoints = hp;
            if (hp < WeakBlood)
            {
                seams.VampireLine(member, dead: false);
            }
        }
        return true;
    }

    // a hurt member with fortitude, not held by afflictions 6 and 10 nor by a curse, heals a hit point every 60 / fortitude minutes (halved with the trait), 1 to 60
    // orig: RestUp_ (d6spoke.c); C: the interval is an int division, the halving a signed one; the record's hit points
    // (+0xF6, the creature's MemberHitPoints here) gain the point, held to the most (+0xF8), and the creature's (+0x1FC) take them
    private bool Heal(int member, PartyMember pc, Physics.Creature c, int curses)
    {
        var fortitude = pc.Abilities[FortitudeAbility];
        if (pc.MaxHitPoints <= c.MemberHitPoints || fortitude <= 0 || c.Afflictions[Affliction.PoisonStrength] != 0 || c.Afflictions[Affliction.Diseased] != 0 || (curses & NoHealingCurse) != 0)
        {
            return false;
        }
        var interval = MostInterval / fortitude;
        if (sheet.TraitUsable(member, (int)Trait.Regeneration))
        {
            interval /= 2;
        }
        interval = Clamp(interval, MostInterval);
        if (state.Minute % interval != 0)
        {
            return false;
        }
        var hp = (short)(c.MemberHitPoints + 1);
        c.MemberHitPoints = hp > pc.MaxHitPoints ? pc.MaxHitPoints : hp;
        c.HitPoints = c.MemberHitPoints;
        return true;
    }

    // an interval in minutes held from 1 to the most, as the original's two tests do
    // not Math.Clamp: a most under 1 gives 1 here (the low bound first), where Math.Clamp would throw
    private static int Clamp(int minutes, int most) => minutes < 1 ? 1 : minutes > most ? most : minutes;

    // a member with spirituality and no curse gains 10 / (60 / spirituality, 1 to 60, a quarter less with the trait) mana a minute, kept as a float fraction; whole
    // points go to every school it has, up to the school's most
    // orig: RestUp_ (d6spoke.c); as the original behaves: fild, fdivr qword 10.0, fadd dword, fst dword, floor of the unrounded sum
    // C: the sum is kept as a float but floor reads it before the rounding to float; the whole part is compared as float bits (signed) with 1.0f; each school adds the float
    // part to the word in x87 and chops (__CHP)
    private bool RegainMana(int member, PartyMember pc, int curses)
    {
        var spirituality = pc.Abilities[SpiritualityAbility];
        if (spirituality <= 0 || (curses & NoManaCurse) != 0)
        {
            return false;
        }
        var interval = Clamp(MostInterval / spirituality, MostInterval);
        if (sheet.TraitUsable(member, (int)Trait.ManaSeed))
        {
            interval -= interval / 4;
        }
        var sum = ManaPerMinute / interval + state.ManaFraction[member];
        state.ManaFraction[member] = (float)sum;
        var whole = (float)X87.Floor(sum);
        if (X87.BitsBelow(whole, 1f))
        {
            return false;
        }
        state.ManaFraction[member] -= whole;
        var changed = false;
        for (var school = 0; school < pc.MaxMana.Length; school++)
        {
            if (pc.MaxMana[school] <= 0)
            {
                continue;
            }
            var mana = (short)X87.Chop(pc.Mana[school] + (double)whole);
            pc.Mana[school] = mana > pc.MaxMana[school] ? pc.MaxMana[school] : mana;
            changed = true;
        }
        return changed;
    }
}

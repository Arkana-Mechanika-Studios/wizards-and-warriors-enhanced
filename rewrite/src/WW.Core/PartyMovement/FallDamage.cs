using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What a fall's damage calls outside the rule.</summary>
// new: the boundary of FallDamage
public interface IFallSeams
{
    /// <summary>The game's <c>gSpokeNumber</c>: 0 in single play.</summary>
    // orig: _gSpokeNumber (d6glob.c)
    int SpokeNumber { get; }

    /// <summary>A roll of dice.</summary>
    // orig: DamageDice_ (combat.c); C# (Damage.Roll)
    int Dice(int count, int sides, int bonus);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    Characters.ITraitQueries Traits { get; }

    /// <summary>A party member's level of a skill.</summary>
    // orig: SkillLevel_ (pcskill.c); C# (PartyMember.SkillLevel)
    int SkillLevel(int member, int skill);

    /// <summary>A creature takes damage from no attacker; true when it took any (the damage's own line is shown by the damage).</summary>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt)
    bool Hurt(int member, int amount);

    /// <summary>The line that tells a member took <paramref name="amount"/> from a fall: with its name, to the combat window.</summary>
    // orig: MyName_, sprintf_ of combatstr[9], CombatMessage_ (combat.c) seams: presentation
    void Told(int member, int amount);
}

/// <summary>A fall of 2048 units or more hurts every living party member of the falling member's group who is on foot.</summary>
// new: holds FallDamage_ of monster.c
public sealed class FallDamage(CreatureTable table, ObjectWorld world, IFallSeams seams)
{
    private const double OneOver1024 = 0.0009765625;
    private const int Landing = 4, LandingHard = 5, LandingCap = 6, Athletics = 19, ToughTrait = 56, SmallestHurt = 2, BonusShare = 5;

    /// <summary>The creature flags that spare a member: levitating (0x40) or on a ladder (0x1000 of the word at +0x270).</summary>
    private const MoveFlags Levitating = MoveFlags.Levitate;

    /// <summary>Hurts the members of <paramref name="member"/>'s group by a fall of <paramref name="height"/> units; <paramref name="how"/> is the landing's area (4 or 5: a soft landing).</summary>
    // orig: FallDamage_ (monster.c); as the original behaves
    // C: 2 hit points a 1024 units, halved (at most 6) when landing and not in the spoke game; halved again by trait 56 (under 2: none); less athletics; a fifth of it
    // C: (rounded to zero) is the dice's bonus, at least 2 sides; each is told only if it hurt
    public void Apply(int member, int height, int how)
    {
        foreach (var mon in world.Party)
        {
            var c = table[mon];
            if (c.InUse == 0 || c.DeathState != 0 || (c.Flags & Levitating) != 0 || (c.Flags2 & MoveFlags2.Ladder) != 0 || c.Group != table[member].Group)
            {
                continue;
            }
            var damage = 2 * X87.Chop(height * OneOver1024);
            if (seams.SpokeNumber == 0 && how is Landing or LandingHard)
            {
                damage /= 2;
                if (damage > LandingCap)
                {
                    damage = LandingCap;
                }
            }
            if (seams.Traits.HasTrait(mon, ToughTrait))
            {
                damage /= 2;
                if (damage < SmallestHurt)
                {
                    continue;
                }
            }
            damage -= seams.SkillLevel(mon, Athletics);
            var bonus = damage / BonusShare;
            damage -= bonus;
            if (damage < SmallestHurt)
            {
                damage = SmallestHurt;
            }
            var hit = seams.Dice(1, damage, bonus < 0 ? 0 : bonus);
            if (hit > 0 && seams.Hurt(mon, hit))
            {
                seams.Told(mon, hit);
            }
        }
    }
}

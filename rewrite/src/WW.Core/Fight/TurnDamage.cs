using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>
/// The damage a creature's own turn deals it: the poison's tick and being crushed, and drowning when its air is gone. The amounts and the clocks are the turn's;
/// the damage itself is the fight's (<see cref="Damage.Hurt"/>).
/// </summary>
// orig: MonsterUpdateMON_ (monster.c); and BreathUnderwater_ (monster.c)
// as the original behaves
public sealed class TurnDamage(CreatureTable table, Party party, Damage damage, CreatureDecisions decisions, GameRandom random, IFightSeams seams)
{
    private const int NoAttacker = -1, NoSound = -1, NoKind = -1, NoEffect = -2;
    private const int LethalDamage = 1000;
    private const float Tenth1000 = 1e-4f;
    private const int FirstCry = 0x2A7, SecondCry = 0x2A9;

    /// <summary>The ten sounds of being crushed, one drawn per blow.</summary>
    // orig: _crushSfx (monster.c); sound numbers
    public static ReadOnlySpan<int> CrushSounds => [4, 18, 20, 566, 567, 568, 571, 572, 573, 574];

    /// <summary>One creature's poison and crushing for this frame, each if due.</summary>
    // orig: MonsterUpdateMON_ (monster.c); as the original behaves
    // C: the poison's clock is loaded as an unsigned 64-bit value and scaled by the speed of game time as a float; a creature with more hit points than the poison's
    // amount (unsigned) loses it, otherwise it is left 1 and takes 1,000; crushing is 1d5+1, or 1,000 for a creature flagged so, with a sound of ten drawn after the dice
    public void Timed(int mon, int gameMs, bool crushTick, float phaseMultiplier)
    {
        var c = table[mon];
        if (c.DeathState == 0 && c.Afflictions[Affliction.PoisonStrength] != 0)
        {
            Poison(mon, c, gameMs, phaseMultiplier);
        }
        if (crushTick && (c.AiFlags & CreatureFlags.Crushed) != 0)
        {
            c.AiFlags &= ~CreatureFlags.Crushed;
            var amount = damage.Roll(new Dice(1, 5, 1));
            if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
            {
                amount = LethalDamage;
            }
            var sound = CrushSounds[random.Next(CrushSounds.Length)];
            if (damage.Hurt(mon, amount, NoAttacker, sound, NoKind) != 0)
            {
                seams.Log.Report(new FightReport(FightLine.Crushed, mon, NoAttacker, 0, 0, -1, amount));
            }
        }
    }

    private void Poison(int mon, Creature c, int gameMs, float phaseMultiplier)
    {
        var scale = (float)(phaseMultiplier * (double)Tenth1000);
        var period = X87.Chop((double)(uint)c.Afflictions[Affliction.PoisonClock] * scale);
        if (gameMs < period)
        {
            decisions.SetAffliction(mon, (int)Affliction.PoisonClock, X87.Chop((period - gameMs) / (double)scale));
            return;
        }
        decisions.SetAffliction(mon, (int)Affliction.PoisonClock, c.Afflictions[Affliction.PoisonPeriod]);
        if ((uint)(int)c.HitPoints > (uint)c.Afflictions[Affliction.PoisonStrength])
        {
            c.HitPoints = (short)(c.HitPoints - (short)c.Afflictions[Affliction.PoisonStrength]);
            seams.StateTold(mon);
            seams.Log.Report(new FightReport(FightLine.Poisoned, mon, NoAttacker, 0, 0, -1, c.Afflictions[Affliction.PoisonStrength]));
            return;
        }
        c.HitPoints = 1;
        damage.Hurt(mon, LethalDamage, NoAttacker, NoSound, NoKind);
        if (c.DeathState != 0)
        {
            seams.Log.Report(new FightReport(FightLine.PoisonKilled, mon, NoAttacker, 0, 0, -1, 0));
        }
    }

    /// <summary>A creature with no air left drowns a little: one die of a tenth of its most hit points, at least 2 sides, plus a tenth, at least 1.</summary>
    // orig: BreathUnderwater_ (monster.c); as the original behaves
    // C: the tenths are signed divisions of the most hit points; a party member that took it cries out, by its sex, after its line
    public void Drown(int mon)
    {
        var c = table[mon];
        var sides = c.MaxHitPoints / 10;
        var bonus = sides;
        var amount = damage.Roll(new Dice(1, sides < 2 ? 2 : sides, bonus < 1 ? 1 : bonus));
        if (damage.Hurt(mon, amount, NoAttacker, NoSound, NoEffect) == 0 || mon >= CreatureTable.PartySlots)
        {
            return;
        }
        seams.Log.Report(new FightReport(FightLine.Drowning, mon, NoAttacker, 0, 0, -1, amount));
        seams.Sound(party[mon]!.Sex == 1 ? FirstCry : SecondCry, mon);
    }
}

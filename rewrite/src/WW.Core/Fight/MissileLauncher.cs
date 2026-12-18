using WW.Core.Creatures;
using WW.Core.Missiles;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>
/// A queued missile leaves for its flight: the attack queue's entry becomes <c>Missile_Launch_</c>'s arguments. It flies as the object that left the hand, from
/// where that object is, or as a new item object from four fifths of the shooter's height above its feet.
/// </summary>
// orig: ATQCheck_ (atqlist.c); as the original behaves; the start place (the hand's object) and (none)
// orig: ATQCheck_ (atqlist.c); the call
// C: the call passes eax the shooter, edx the target, ebx the entry's kind, ecx the hand's object, then 13 stack words
// tests: WW.FunctionTests FightAdapters (ATQCheck_)
public sealed class MissileLauncher(CreatureTable table, MissileFlight flight)
{
    // orig: ATQCheck_ (atqlist.c); the floats it multiplies the height by in this order (4.0f) and (0.2f)
    private const float HeightFactor = 4f, HeightShare = 0.2f;

    /// <summary>The flight the missiles go to.</summary>
    public MissileFlight Flight => flight;

    /// <summary>The queued missile is launched.</summary>
    // orig: ATQCheck_ (atqlist.c), Missile_Launch_ (missile.c); the first's call of the second
    public void Launch(int mon, in MissileEvent missile, WorldObject? held) => flight.Launch(Arguments(table, mon, missile, held));

    // Drop the item at its current position before a different player can inherit either end of the flight.
    internal void ForgetMember(int member)
    {
        foreach (var missile in flight.Missiles.Slots)
        {
            if (!missile.Active)
            {
                continue;
            }
            if (missile.Shooter == member || missile.Target == member)
            {
                flight.Drop(missile);
            }
            else if (missile.LastHit == member)
            {
                missile.LastHit = CreatureTable.NoTarget;
            }
        }
    }

    /// <summary>
    /// What the launch is given. The stage is 0, the kept seventh word is the throwing hand, the item that hits is the weapon and the second the ammunition.
    /// </summary>
    // orig: ATQCheck_ (atqlist.c); as the original behaves
    // C: tracking is a byte to the callee (only the entry's low byte counts); with no object in the hand the start is the creature's place, its height times 4.0f
    // C: then 0.2f rounded once to a float, added to y (Vec3_AddVec3_)
    public static MissileLaunch Arguments(CreatureTable table, int mon, in MissileEvent missile, WorldObject? held)
    {
        Vec3 from;
        if (held is not null)
        {
            from = held.Position;
        }
        else
        {
            var c = table[mon];
            var lift = (float)((double)c.Height * HeightFactor * HeightShare);
            from = c.Position with { Y = c.Position.Y + lift };
        }
        var hit = new BlowLanding.MissileHit(missile.Weapon, missile.Ammunition, missile.Parry, missile.AccuracyBonus, missile.Heft,
            new Dice(missile.DiceCount, missile.DiceSides, missile.DiceBonus));
        return new MissileLaunch(mon, missile.Target, missile.Kind, held is null ? null : new MissileBody(held), 0, from, (short)missile.Hand, missile.Speed,
            (byte)missile.Tracking != 0, hit);
    }
}

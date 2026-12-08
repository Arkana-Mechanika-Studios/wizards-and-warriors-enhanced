using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Missiles;

/// <summary>
/// A moving object's swept line against the level's objects and creatures, and what a hit on the party means: a missile that strikes a party member strikes a
/// member of the same group, drawn at random, or its own target when that is one of them.
/// </summary>
// orig: SM_Model_Collide_ (smcoll.c); as the original behaves; tests: WW.FunctionTests MissileAdapters
public sealed class ModelSweep(CreatureTable table, ObjectWorld world, GameRandom random, IMissileSeams seams)
{
    private const int Nothing = -1, Solid = -2;

    /// <summary>The last sweep met something (<c>_smcoll_bHit</c>): the spells' effects read it.</summary>
    // orig: _smcoll_bHit (smcoll.c)
    public bool HitSomething { get; private set; }

    /// <summary>
    /// The line from <paramref name="from"/> to <paramref name="to"/> swept with an object: the creature hit, -2 something solid, -1 nothing. A party member hit
    /// stands for its group: each living member of the group (in the party's order) draws, and the first, or one whose draw of the party's size is 0, is taken; the
    /// sweep's own target wins when it is of the same group.
    /// </summary>
    // orig: SM_Model_Collide_ (smcoll.c); as the original behaves
    // C: the walk is told whether the place lies outside every interior; a hit is a tag with the creature bit, -1 a solid hit; a member hit whose slot is not in use is
    // C: replaced by the draw's pick before the target's test; a group is the byte at pc +0x2758
    public int Sweep(WorldObject obj, Vec3 from, ref Vec3 to, int shooter, int target, int how)
    {
        HitSomething = false;
        var area = seams.Areas.AreaAt(from);
        if (area == -1)
        {
            area = seams.Areas.AreaBoundsAt(from);
        }
        var met = seams.ObjectSweep(obj, from, ref to, area == -1, shooter, target, how);
        if (ObjectRef.Of(met).IsCreature && met != Nothing)
        {
            var mon = ObjectRef.Of(met).Index;
            HitSomething = true;
            return mon < CreatureTable.PartySlots ? StandIn(mon, target) : mon;
        }
        if (met == Nothing)
        {
            HitSomething = true;
            return Solid;
        }
        HitSomething = met != 0;
        return Nothing;
    }

    // the party member who takes a hit on a member
    private int StandIn(int mon, int target)
    {
        var pick = Nothing;
        var size = world.Party.Count;
        foreach (var slot in world.Party)
        {
            var c = table[slot];
            if (c.InUse != 0 && c.DeathState < DeathStates.Dead && seams.PartyGroup(slot) == seams.PartyGroup(mon) && (random.Next(size) == 0 || pick == Nothing))
            {
                pick = slot;
            }
        }
        var hit = table[mon].InUse == 0 ? pick : mon;
        return target is >= 0 and < CreatureTable.PartySlots && seams.PartyGroup(target) == seams.PartyGroup(hit) ? target : pick;
    }
}

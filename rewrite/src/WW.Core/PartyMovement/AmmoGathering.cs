using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What gathering ammunition asks of the world.</summary>
// new: the boundary of AmmoGathering
public interface IAmmoSeams
{
    /// <summary>Whether the fight's ramp runs (<c>gMonstersRamping</c>): nothing is gathered then.</summary>
    // orig: _gMonstersRamping (d6glob.c)
    bool Ramping { get; }

    /// <summary>The kind of the item an object is (<c>gTerrObjData</c> of its slot), 0 or less for none.</summary>
    // orig: _gTerrObjData (scenload.c)
    int KindOf(WorldObject body);

    /// <summary>A kind of item.</summary>
    // orig: _Item (d6glob.c)
    ItemKind Kind(int kind);

    /// <summary>Whether the member carries an item of the kind (<c>PCHaveItem_</c> answers a slot, not -1).</summary>
    // orig: PCHaveItem_ (townsmit.c); C# (Inventory.Find)
    bool Carries(int member, int kind);

    /// <summary>The member asks to take the item object of a tag.</summary>
    // orig: NetMsg_REQITEM_ (network.c); C# (ItemRequests.RequestItem), with the long-reach tool 0
    void Take(int member, uint tag);
}

/// <summary>A member walking over loose gold, and over the arrows, bolts, keys or the like of a kind it already carries, picks them up.</summary>
// new: holds GatherAmmoInRadius_ of monster.c
public sealed class AmmoGathering(ObjectGrid grid, IAmmoSeams seams)
{
    private const uint ItemTag = ObjectRef.ItemTag, HeldBit = ObjectRef.HeldItemBit;
    private const short Gold = 12, Ammunition = 2, Weapon = 1, ThrownWeapon = 1, Key = 7, Gem = 8;

    /// <summary>Asks to take each loose item within <paramref name="radius"/> of <paramref name="at"/> that member <paramref name="member"/> picks up by itself.</summary>
    // orig: GatherAmmoInRadius_ (monster.c); as the original behaves
    // C: nine cells, the z row outer; an item on the floor (0x40000000 and not 0x02000000) whose centre is not farther than the radius (a NaN is not); gold goes
    // C: at once; a stackable key or gem, a thrown weapon (kind 1) or any ammunition only when the member has one of its kind
    public void Gather(int member, Vec3 at, float radius)
    {
        if (seams.Ramping)
        {
            return;
        }
        var (cx, cz) = ObjectGrid.CellOf(at);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if ((uint)z >= ObjectGrid.Size || (uint)x >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if ((o.ObjectTag & ItemTag) == 0 || (o.ObjectTag & HeldBit) != 0 || X87.Above(PartyOrders.Distance(at, o.CollisionBase), radius))
                    {
                        continue;
                    }
                    var kind = seams.KindOf(o);
                    // C: the original tests the kind against 0 only; a negative kind would read before the kind table there, the C# passes it over
                    if (kind > 0 && Wanted(member, kind))
                    {
                        seams.Take(member, o.ObjectTag);
                    }
                }
            }
        }
    }

    private bool Wanted(int member, int kind)
    {
        var item = seams.Kind(kind);
        if (item.Category == Gold)
        {
            return true;
        }
        if ((item.Flags & ItemKind.Stacks) != 0 && item.Category is Key or Gem)
        {
            return seams.Carries(member, kind);
        }
        return ((item.Category == Weapon && item.WeaponKind == ThrownWeapon) || item.Category == Ammunition) && seams.Carries(member, kind);
    }
}

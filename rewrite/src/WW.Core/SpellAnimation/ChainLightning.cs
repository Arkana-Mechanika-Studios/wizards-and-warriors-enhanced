using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.SpellAnimation;

/// <summary>
/// Chain lightning (effect kind 46): a bolt of lightning from the caster to its victim, then a fork from the victim's chest to the chest of every other creature
/// in play within 2,048 units of the bolt's end (but the caster), each fork the victim's own bolt with the same spell.
/// </summary>
// orig: init_chain_lightning_ (particle.c); as the original behaves; tests: WW.FunctionTests VmAdaptersE
public sealed class ChainLightning(CreatureTable creatures, ObjectWorld world, IEffectSeams seams)
{
    // orig: init_chain_lightning_ (particle.c); the forks' reach, the chest's share of a creature's height
    private const float ForkReach = 2048f;

    // every bolt is lightning (kind 2); a fork's flags are 1
    private const int Lightning = 2;
    private const short ForkFlags = 1;

    // orig: init_chain_lightning_ (particle.c); the cells it walks around the bolt's end: 0 to 96 (cmp 0x60, jg)
    private const int LastCell = 0x60;

    /// <summary>The chain starts: the bolt, then the forks, cell by cell around the bolt's end (z outer, x inner), each cell's objects in their order.</summary>
    // orig: init_chain_lightning_ (particle.c); as the original behaves
    // C: the cells are taken up to 96, one past the grid, where OListHeadXZ_ stops the game (here Head throws); a NaN distance counts as within reach
    // C: only the object's tag says it is a creature (no turning-object test), and the creature's use word is read after the distance
    public void Start(Vec3 from, Vec3 to, int owner, int target, int spell, short flags)
    {
        seams.StartEffect(Lightning, from, to, owner, target, spell, flags);
        var (x0, z0) = ObjectGrid.CellOf(to);
        for (var z = z0 - 1; z <= z0 + 1; z++)
        {
            if (z is < 0 or > LastCell)
            {
                continue;
            }
            for (var x = x0 - 1; x <= x0 + 1; x++)
            {
                if (x is < 0 or > LastCell)
                {
                    continue;
                }
                for (var obj = world.Grid.Head(x, z); obj is not null; obj = obj.GridNext)
                {
                    Fork(obj, to, owner, target, spell);
                }
            }
        }
    }

    // orig: init_chain_lightning_ (particle.c)
    // one object of a cell: a creature in play near the bolt's end, neither the victim nor the caster, gets a fork
    private void Fork(WorldObject obj, Vec3 end, int owner, int target, int spell)
    {
        if (obj.Kind != ObjectKind.Creature || !X87.Below(VectorMath.Magnitude(VectorMath.Delta(end, obj.Position)), ForkReach))
        {
            return;
        }
        var slot = obj.Slot;
        if (creatures[slot].InUse == 0 || slot == target || slot == owner)
        {
            return;
        }
        seams.StartEffect(Lightning, Chest(creatures[target]), Chest(creatures[slot]), target, slot, spell, ForkFlags);
    }

    // orig: init_chain_lightning_ (particle.c); a creature's chest: three quarters of its height above its place
    private static Vec3 Chest(Creature c) => c.Position with { Y = (float)(c.Height * Creature.ChestShare + c.Position.Y) };
}

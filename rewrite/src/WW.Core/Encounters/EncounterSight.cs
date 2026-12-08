using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Encounters;

/// <summary>Whether an interior point can conceal a new encounter from every living party member.</summary>
// orig: BaseOOSight_ (genenc.c)
public static class EncounterSight
{
    /// <summary>Test room first, then each living member's collision base in slot order. The view test clips the base to the interior.</summary>
    public static bool Hidden(Vec3 at, int interior, CreatureTable table, ObjectWorld world, Func<Vec3, float, int, bool> spaceFree,
        Func<int, Vec3, Vec3, bool> visible)
    {
        if (!spaceFree(at, 544f, interior))
        {
            return false;
        }
        for (var slot = 0; slot < CreatureTable.PartySlots; slot++)
        {
            var member = table[slot];
            if (member.InUse == 0 || member.DeathState >= 3 || !world.CreatureObjects.TryGetValue(slot, out var body))
            {
                continue;
            }
            var distance = (float)Collision.VectorMath.Magnitude(Collision.VectorMath.Delta(at, body.CollisionBase));
            // The original uses a signed integer comparison of the float bits, including the sign of a NaN.
            var withinReach = float.IsNaN(distance) ? float.IsNegative(distance) : distance < 17408f;
            if (withinReach && visible(interior, at, body.CollisionBase))
            {
                return false;
            }
        }
        return true;
    }
}

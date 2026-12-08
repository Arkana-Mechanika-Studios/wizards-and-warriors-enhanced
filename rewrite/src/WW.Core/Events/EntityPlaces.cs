using WW.Core.Collision;

namespace WW.Core.Events;

/// <summary>Where an entity of a BSP is in the world.</summary>
// new: the home of GetEntityWorldPos_
public static class EntityPlaces
{
    private const float Half = 0.5f, WorldScale = 16f;

    /// <summary>
    /// The middle of the entity's model's box, in the world: half the box's size added to its smallest corner, scaled up from the BSP's units and moved by the BSP's
    /// place. An id with no entity is the point (0, 0, 0), not moved.
    /// </summary>
    // orig: GetEntityWorldPos_ (entity.c); as the original behaves: the entity lookup, the model's box, VectorScale_ by 0.5, the corner added, Bsp2WorldTrans_
    // C: the box is the model's as the collision holds it now, so a door that has moved is placed where it is
    public static Vec3 WorldPosition(BspEntities bsp, int entityId)
    {
        if (entityId < 0 || entityId >= bsp.Lookup.Length || bsp.Lookup[entityId] < 0)
        {
            return default;
        }
        var model = bsp.Models[bsp.Entities[bsp.Lookup[entityId]].Model];
        var middle = VectorMath.Sum(model.Mins, VectorMath.Scale(VectorMath.Delta(model.Mins, model.Maxs), Half));
        return VectorMath.Sum(bsp.Origin, VectorMath.Scale(middle, WorldScale));
    }
}

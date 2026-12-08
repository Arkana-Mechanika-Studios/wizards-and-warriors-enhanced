using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>What the water test asks of the level.</summary>
// new: the level's water queries as GetPhysicsFlags_ makes them; the party's steering and a creature's turn both need them
public interface IWaterQueries
{
    /// <summary>Which interior holds a point, or -1 outdoors.</summary>
    // orig: InBSPArea_ (bsp_phys.c); C#
    int AreaAt(Vec3 position);

    /// <summary>The contents of an interior's leaf at a world point (-3 water, -5 the second liquid, -1 open).</summary>
    // orig: bsp_getleafcontents_ (bspfile.c); C#
    int LeafContents(int area, Vec3 point);

    /// <summary>The water surface of the interior at a point.</summary>
    // orig: Collide_BspWaterY_ (collide.c); C#
    double BspWaterY(Vec3 point);

    /// <summary>Whether a point is under the outdoor water; the surface there (0 when dry).</summary>
    // orig: Terrain_IsUnderwater_ (terrain.c); C#
    bool IsUnderTerrainWater(Vec3 point, out float surface);
}

/// <summary>Whether a creature stands in water, and whether its head went under.</summary>
// orig: GetPhysicsFlags_ (monster.c)
// as the original behaves; tests: WorldMoveOracleTests
public sealed class WaterSense(IWaterQueries queries)
{
    private const int OpenLeaf = -1;
    private const int InWater = -3;
    private const int InSecondLiquid = -5;
    private const int HoverCopy = 2;
    private const double GetWet = 0.75;
    private const double BelowFeet = -32.0;

    /// <summary>Reads the water at a creature's place into its move flags: bit 0x10 in water, 8 head under. Also whether the head's bit changed.</summary>
    public (int Flags, bool Changed) Sense(Creature m, WorldObject body)
    {
        var flags = 0;
        m.Flags = (m.Flags & MoveFlags.Hover) != 0 ? m.Flags | (MoveFlags)HoverCopy : m.Flags & ~(MoveFlags)HoverCopy;
        var area = queries.AreaAt(m.Position);
        if (area != OpenLeaf)
        {
            body.State &= ~PhysicsState.InLiquid;
            var p = m.Position;
            var contents = queries.LeafContents(area, p);
            if (contents == InWater)
            {
                flags |= 0x10;
                m.WaterY = (float)queries.BspWaterY(m.Position);
                p = p with { Y = (float)((double)p.Y + m.Height * GetWet) };
                flags |= queries.LeafContents(area, p) == InWater ? 8 : 0;
            }
            else if (contents == InSecondLiquid)
            {
                flags |= 0x10;
                m.WaterY = (float)queries.BspWaterY(m.Position);
                body.State |= PhysicsState.InLiquid;
                p = p with { Y = body.CollisionBase.Y };
                flags |= queries.LeafContents(area, p) == InSecondLiquid ? 8 : 0;
            }
            else if (contents == OpenLeaf)
            {
                p = p with { Y = (float)((double)p.Y + BelowFeet) };
                if (queries.LeafContents(area, p) == InSecondLiquid)
                {
                    flags |= 0x10;
                    body.State |= PhysicsState.InLiquid;
                    m.WaterY = (float)queries.BspWaterY(p);
                }
            }
        }
        else
        {
            var p = m.Position;
            flags |= queries.IsUnderTerrainWater(p, out var surface) ? 0x10 : 0;
            m.WaterY = surface;
            p = p with { Y = (float)((double)p.Y + m.Height * GetWet) };
            flags |= queries.IsUnderTerrainWater(p, out surface) ? 8 : 0;
            m.WaterY = surface;
        }
        var changed = (flags & 8) != ((int)m.Flags & 8);
        m.Flags = (MoveFlags)(((int)m.Flags & 0xE7) | flags);
        return (flags, changed);
    }
}

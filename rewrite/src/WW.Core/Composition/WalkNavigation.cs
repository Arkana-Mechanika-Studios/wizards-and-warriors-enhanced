using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Composition;

/// <summary>Builds a game's navigation tables from the level's files: its own copy, because A* writes into the points.</summary>
// orig: AdjustTerrainNavPnts_, AdjustBspNavPnts_ (scenload.c); the C at scenload.c
public static class WalkNavigation
{
    private const NavFlags Inherited = NavFlags.None;
    private const float TerrainRaise = 1024f;
    private const int InWaterContents = -3, InSecondLiquidContents = -5;

    /// <summary>A game's tables: the terrain points on the ground, every point's water marked.</summary>
    public static NavTables Build(StartingNav nav, WalkLevelData level, WorldMover mover)
    {
        var tables = new NavTables { Links = nav.Links };
        var terrain = new NavNode[nav.Terrain.Count];
        for (var i = 0; i < terrain.Length; i++)
        {
            terrain[i] = i == 0 ? new NavNode() : Node(nav.Terrain[i]);
        }
        for (var i = 1; i < terrain.Length; i++)
        {
            AdjustTerrainPoint(terrain[i], level, mover);
        }
        tables.Terrain = new NavTable(terrain);
        foreach (var (area, interior) in nav.Interiors)
        {
            var nodes = new NavNode[interior.Points.Count];
            nodes[0] = new NavNode();
            for (var i = 1; i < nodes.Length; i++)
            {
                nodes[i] = Node(interior.Points[i]);
                MarkInterior(nodes[i], level.Areas[area]);
            }
            tables.Areas[area] = new NavTable(nodes);
        }
        return tables;
    }

    private static NavNode Node(in StartingNavPoint p)
    {
        var n = new NavNode { Position = p.Position, Radius = p.Radius, Flags = p.Flags | Inherited };
        for (var i = 0; i < NavNode.LinkCount; i++)
        {
            n.Links[i] = p.Links[i];
        }
        return n;
    }

    // orig: AdjustTerrainNavPnts_ (scenload.c); the C
    private static void AdjustTerrainPoint(NavNode n, WalkLevelData level, WorldMover mover)
    {
        n.Position = mover.AdjustBase(n.Position, TerrainRaise);
        MarkNoRoute(n);
        var water = TerrainWaterAt(n.Position, level);
        if ((water & 1) != 0)
        {
            n.Flags |= NavFlags.AltKind;
        }
        if ((water & 2) != 0)
        {
            n.Flags |= NavFlags.Water;
        }
    }

    // orig: AdjustBspNavPnts_ (scenload.c); the C
    private static void MarkInterior(NavNode n, BspArea area)
    {
        MarkNoRoute(n);
        var contents = area.ContentsAt(n.Position);
        var water = contents == InWaterContents ? 1 : contents == InSecondLiquidContents ? 3 : 0;
        if ((water & 1) != 0)
        {
            n.Flags |= NavFlags.AltKind;
        }
        if ((water & 2) != 0)
        {
            n.Flags |= NavFlags.Water;
        }
    }

    private static void MarkNoRoute(NavNode n)
    {
        if ((n.Flags & NavFlags.NoWander) != 0)
        {
            n.Flags |= NavFlags.NoRoute;
        }
    }

    // orig: InTerrainWaterTile_ (scenload.c); bit 0 water, bit 1 outside the map
    private static int TerrainWaterAt(Vec3 position, WalkLevelData level)
    {
        var water = level.Water;
        var x = X87.Chop(position.X) >> TerrainTiles.TileShift;
        var z = X87.Chop(position.Z) >> TerrainTiles.TileShift;
        if (x < 0 || z < 0 || x >= water.Width || z >= water.Height)
        {
            return 2;
        }
        return water.Water[z * water.Width + x] != 0 ? 1 : 0;
    }
}

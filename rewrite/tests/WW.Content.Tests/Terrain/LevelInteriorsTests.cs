using WW.Content.ExeTables;
using WW.Content.Objects;
using WW.Content.Terrain;
using WW.Core;
using WW.Core.Physics;

namespace WW.Content.Tests.Terrain;

/// <summary>
/// The level's placed BSPs and the map's tile BSP, made from the outdoor spokes' object lists and maps and from the EXE's dungeon placements. The comparison with
/// what the running game holds is in WW.Core.Tests (the stream's level record); here: every shipped layout builds, and the tree agrees with the rectangles.
/// </summary>
// new: test of LevelInteriorsReader and InteriorMap against the player's files; replaces nothing in the original
public sealed class LevelInteriorsTests
{
    private static IEnumerable<(string Spoke, InteriorMap Map)> OutdoorSpokes()
    {
        foreach (var tol in GameFiles.Find("spoke*.tol"))
        {
            var tmr = Path.ChangeExtension(tol, ".tmr");
            var found = GameFiles.Find(Path.GetFileName(tmr));
            var map = TerrainMapReader.Parse(File.ReadAllBytes(found[0]));
            yield return (Path.GetFileNameWithoutExtension(tol), LevelInteriorsReader.ForOutdoorSpoke(ObjectListReader.Parse(File.ReadAllBytes(tol)), map));
        }
    }

    /// <summary>Every outdoor spoke's placements read and its tile BSP builds with a clean cut at every region (the original's failure path is never met).</summary>
    [Fact]
    public void EveryOutdoorSpokeBuildsItsTileBsp()
    {
        var spokes = OutdoorSpokes().ToList();
        if (GameFiles.Directory is null)
        {
            return; // NOT RUN without a game (reported by Find): the count below is the retail files'
        }
        Assert.Equal(3, spokes.Count);
        foreach (var (spoke, map) in spokes)
        {
            Assert.Equal(map.Interiors.Count, map.TerrainCount);
            Assert.True(map.Interiors.Count > 0, spoke);
            Assert.All(map.Interiors, i => Assert.True(i.Tiles.East > i.Tiles.West && i.Tiles.South > i.Tiles.North, spoke + " " + i.Name));
            // a tree with cuts has 2 x cuts + 1 leaves, and leaf 0 is the unused one
            Assert.Equal(map.Tiles.Nodes.Count + 2, map.Tiles.Leaves.Count);
        }
        // the session's spoke: 14 buildings (scene-files.md, read from the running game)
        Assert.Equal(14, spokes.Single(s => s.Spoke.Equals("SPOKE00", StringComparison.OrdinalIgnoreCase)).Map.Interiors.Count);
    }

    /// <summary>On every tile of every outdoor map, the tile BSP's leaf names the first building whose rectangle holds the tile, or -1: the tree partitions the rectangles.</summary>
    [Fact]
    public void TheTileBspAgreesWithTheRectanglesOnEveryTile()
    {
        foreach (var (spoke, map) in OutdoorSpokes())
        {
            var mismatches = 0;
            for (var x = 0; x < map.TilesWide; x++)
            {
                for (var z = 0; z < map.TilesHigh; z++)
                {
                    var leaf = map.Tiles.Leaves[map.Tiles.LeafAt(x, z)];
                    Assert.True(leaf.Tiles.Holds(x, z), $"{spoke}: leaf of tile {x},{z} does not hold it");
                    var holders = Enumerable.Range(0, map.TerrainCount).Where(i => map.Interiors[i].Tiles.Holds(x, z)).ToList();
                    if (!(holders.Count == 0 ? leaf.Interior == -1 : holders.Contains(leaf.Interior)))
                    {
                        mismatches++;
                    }
                }
            }
            Assert.True(mismatches == 0, $"{spoke}: {mismatches} tiles whose leaf names a building that does not hold them");
        }
    }

    /// <summary>The lookups at a building's rectangle and box edges: tiles inside on the west and north edge, outside on the east and south; the box strictly inside.</summary>
    [Fact]
    public void TheLookupsMeetTheEdgesAsTheOriginal()
    {
        foreach (var (spoke, map) in OutdoorSpokes())
        {
            for (var i = 0; i < map.TerrainCount; i++)
            {
                var p = map.Interiors[i];
                // a tile is 1024 units; 0.5 into the west tile column is inside, the east edge itself is the first tile outside
                var inside = new Vec3(p.Tiles.West * 1024f + 0.5f, 0, p.Tiles.North * 1024f + 0.5f);
                var firstHolder = Enumerable.Range(0, map.TerrainCount).First(j => map.Interiors[j].Tiles.Holds(p.Tiles.West, p.Tiles.North));
                if (p.Tiles.West >= 0 && p.Tiles.North >= 0 && p.Tiles.West < map.TilesWide && p.Tiles.North < map.TilesHigh)
                {
                    Assert.True(map.Tiles.Leaves[map.Tiles.LeafAt(p.Tiles.West, p.Tiles.North)].Interior >= 0, spoke + " " + p.Name);
                    Assert.Contains(map.AreaAt(inside), Enumerable.Range(0, map.TerrainCount).Where(j => map.Interiors[j].Tiles.Holds(p.Tiles.West, p.Tiles.North)));
                    Assert.True(firstHolder >= 0);
                }
                Assert.Equal(-1, map.InteriorAt(inside));         // InBSPOnly_ looks only past the map's buildings
                var box = p.Box;
                Assert.NotEqual(i, map.TerrainInteriorAt(new Vec3(box.MinX, 0, (box.MinZ + box.MaxZ) / 2)));   // the edge is outside
                Assert.NotEqual(i, map.TerrainInteriorAt(new Vec3(box.MaxX, 0, (box.MinZ + box.MaxZ) / 2)));
            }
            Assert.Equal(-1, map.AreaAt(new Vec3(float.NaN, 0, 0)));
            Assert.Equal(-1, map.TerrainInteriorAt(new Vec3(float.NaN, 0, 0)));
            Assert.Equal(-1, map.TerrainInteriorAt(new Vec3(0, 0, map.TilesHigh * 1024f)));
        }
    }

    /// <summary>A dungeon's placements give the loader's world box and origin: the height's zero is -0.0, as fchs makes it.</summary>
    [Fact]
    public void ADungeonPlacementGivesTheLoadersBoxAndOrigin()
    {
        if (GameFiles.Find("deep6.exe") is not [var exe])
        {
            return;
        }
        var tables = GameExeTables.Read(File.ReadAllBytes(exe));
        var crypta = tables.DungeonPlacements.First(p => p.BspName.Equals("CRYPTA", StringComparison.OrdinalIgnoreCase));
        var placed = crypta.ToPlacedInterior();
        Assert.False(placed.OnTerrain);
        Assert.Equal((crypta.FootprintTileX - 2) * 1024f, placed.Box.MinX);
        Assert.Equal((crypta.FootprintTileY + crypta.FootprintTilesHigh + 2) * 1024f, placed.Box.MaxZ);
        if (crypta.ModelHeightTiles == 0)
        {
            Assert.True(float.IsNegative(placed.Origin.Y));
        }
        var map = LevelInteriorsReader.ForDungeon(tables.DungeonPlacements.Where(p => p.Spoke == crypta.Spoke));
        Assert.Equal(0, map.TerrainCount);
        Assert.Single(map.Tiles.Leaves);
    }
}

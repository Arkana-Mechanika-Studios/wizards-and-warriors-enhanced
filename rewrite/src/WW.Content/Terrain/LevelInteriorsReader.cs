using WW.Content.ExeTables;
using WW.Content.Objects;
using WW.Core;
using WW.Core.Physics;

namespace WW.Content.Terrain;

/// <summary>
/// The BSPs a level places and the map's tile BSP, as the interior lookups read them (<see cref="InteriorMap"/>): for an outdoor spoke from its object list's
/// BSP placements ('B' records of SPOKEnn.TOL) and its map's size (SPOKEnn.TMR); for a dungeon from the placements compiled into the EXE.
/// </summary>
// orig: LoadTerrainBsps_ (scenload.c), Terrain_BSPLoad_ (terrain.c), TerBSP_Calculate_ (terbsp.c)
public static class LevelInteriorsReader
{
    private const int MaxBsps = 16;      // LoadTerrainBsps_'s seen-flags: a slot outside 0..15 is a D6Err_

    /// <summary>
    /// An outdoor spoke's level: every BSP placement of its object list in slot order (the record's byte 32), each a building of the map, over a map of the
    /// given size. Throws <see cref="ContentFormatException"/> where the original stops with an error: a slot out of range, twice, or missing.
    /// </summary>
    // orig: LoadTerrainBsps_ (scenload.c); as the original behaves; tests: LevelInteriorsTests
    public static InteriorMap ForOutdoorSpoke(ObjectList objects, TerrainMap map) => new(map.Width, map.Height, Placements(objects));

    /// <summary>The BSP placements of an object list in slot order, as the loader turns them into its arguments.</summary>
    // orig: LoadTerrainBsps_ (scenload.c); as the original behaves; tests: LevelInteriorsTests
    // C: the slot, the model's tile x, its height and tile z are the signed bytes 32..35; the footprint's corner is (int)x / 1024 and (int)z / 1024 (__CHP, fistp,
    // then a signed divide that truncates); its size is (int) of the rotation's x and z; the claimed rectangle's offset repeats the model's tile x and z, so it
    // is the footprint itself; the last argument is 1
    public static IReadOnlyList<PlacedInterior> Placements(ObjectList objects)
    {
        var slots = new PlacedInterior?[MaxBsps];
        var count = 0;
        foreach (var r in objects.Records.Where(r => r.Kind == Objects.ObjectKind.BspPlacement))
        {
            var slot = (sbyte)r.Parameter;
            if (slot < 0 || slot >= MaxBsps || slots[slot] is not null)
            {
                throw new ContentFormatException($"BSP placement record {r.Tag}: slot {slot} out of range or used twice");
            }
            sbyte modelX = (sbyte)r.Extra33, height = (sbyte)r.Extra34, modelZ = (sbyte)r.Extra35;
            slots[slot] = PlacedInterior.Place(r.BspName, X87.Chop(r.Position.X) / (1 << TerrainTiles.TileShift), X87.Chop(r.Position.Z) / (1 << TerrainTiles.TileShift),
                X87.Chop(r.Rotation.X), X87.Chop(r.Rotation.Z), modelX, height, modelZ, modelX, modelZ, onTerrain: true);
            count++;
        }
        for (var i = 0; i < count; i++)
        {
            if (slots[i] is null)
            {
                throw new ContentFormatException($"BSP placement slot {i} missing of {count}");
            }
        }
        return slots.Take(count).Select(p => p!).ToArray();
    }

    /// <summary>
    /// A dungeon level: the entries in the order the game loaded them, each a placement of the EXE (the BSPs are not on a map) or, where null, the placeholder
    /// entry; the map of a dungeon has no tiles.
    /// </summary>
    // orig: LoadSpokeSegment_ (d6spoke.c), Terrain_BSPLoad_ (terrain.c), Terrain_BSPNull_ (terrain.c)
    // which entries a segment loads is game logic, so the caller chooses them
    public static InteriorMap ForDungeon(IEnumerable<DungeonPlacement?> loaded) =>
        new(0, 0, loaded.Select(p => p is null ? PlacedInterior.Null() : p.ToPlacedInterior()).ToArray());
}

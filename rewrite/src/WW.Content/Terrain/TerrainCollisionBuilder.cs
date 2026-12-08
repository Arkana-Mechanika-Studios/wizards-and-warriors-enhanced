using WW.Content.ExeTables;
using WW.Core;
using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Content.Terrain;

/// <summary>Turns a terrain map into what the movement rules read of it: the wall flags, heights, two triangle planes per tile, corner lights and the water.</summary>
// orig: Terrain_Load_ (terrain.c), Terrain_LoadPage_ (terrain.c), Terrain_CalcPagePlanes_ (terrain.c)
// tests: TerrainCollisionTests
public static class TerrainCollisionBuilder
{
    private const float TileSize = TerrainTiles.TileSize;
    private const int FloatsPerTile = 10;
    private const int FloatsPerPlane = 5;
    private const byte DiagonalOtherWay = 0x02 | 0x08;
    private const int LightsPerTile = 4;

    /// <summary>The movement rules' view of a map.</summary>
    public static TerrainTiles Tiles(TerrainMap map)
    {
        var tiles = map.Tiles.Count;
        var walls = new byte[tiles];
        var heights = new short[tiles];
        var lights = new byte[tiles * LightsPerTile];
        var textured = new byte[tiles];
        for (var i = 0; i < tiles; i++)
        {
            var tile = map.Tiles[i];
            walls[i] = tile.WallFlags;
            heights[i] = tile.Height;
            textured[i] = (byte)(tile.TextureIndex != 0 ? 1 : 0);
            // Terrain_SetAmbient_ reads the expanded light bytes +6, +9, +12 and +18: the corners 0, 1, 2 of the first triangle and corner 1 of the second
            lights[i * LightsPerTile] = tile.FirstLight.Corner0;
            lights[i * LightsPerTile + 1] = tile.FirstLight.Corner1;
            lights[i * LightsPerTile + 2] = tile.FirstLight.Corner2;
            lights[i * LightsPerTile + 3] = tile.SecondLight.Corner1;
        }
        return new TerrainTiles(map.Width, map.Height, walls, heights, Planes(map)) { CornerLights = lights, Textured = textured };
    }

    /// <summary>The outdoor water of a map; the sine and cosine tables are the game's own.</summary>
    public static TerrainWater Water(TerrainMap map, WaveTable[] tables, TrigTables trig)
    {
        var sine = new float[TrigTables.Steps];
        var cosine = new float[TrigTables.Steps];
        for (var i = 0; i < TrigTables.Steps; i++)
        {
            sine[i] = trig.Sine(i);
            cosine[i] = trig.Cosine(i);
        }
        return new TerrainWater(map.Width, map.Height, [.. map.Tiles.Select(t => t.WaterKind)], tables, sine, cosine);
    }

    // orig: Terrain_CalcPagePlanes_ (terrain.c); as the original behaves
    // C: heights are loaded as integers and stored as floats; the edges run from the triangle's third corner, the plane is Vec3_CrossProduct_, Vec3_Normalize_, Vec3_DotProduct_
    // C: at the map's last column or row the missing neighbours are the tile itself
    private static float[] Planes(TerrainMap map)
    {
        var planes = new float[map.Tiles.Count * FloatsPerTile];
        var at = 0;
        for (var z = 0; z < map.Height; z++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var lastColumn = x == map.Width - 1;
                var lastRow = z == map.Height - 1;
                float h00 = map[x, z].Height;
                float h10 = map[lastColumn ? x : x + 1, z].Height;
                float h01 = map[x, lastRow ? z : z + 1].Height;
                float h11 = lastColumn || lastRow ? h00 : map[x + 1, z + 1].Height;
                float left = x * TileSize, near = z * TileSize, right = left + TileSize, far = near + TileSize;
                if ((map[x, z].WallFlags & DiagonalOtherWay) != 0)
                {
                    Store(planes, at, new Vec3(right, h10, near), new Vec3(-TileSize, h00 - h10, 0f), new Vec3(0f, h11 - h10, TileSize));
                    Store(planes, at + FloatsPerPlane, new Vec3(left, h01, far), new Vec3(TileSize, h11 - h01, 0f), new Vec3(0f, h00 - h01, -TileSize));
                }
                else
                {
                    Store(planes, at, new Vec3(left, h00, near), new Vec3(0f, h01 - h00, TileSize), new Vec3(TileSize, h10 - h00, 0f));
                    Store(planes, at + FloatsPerPlane, new Vec3(right, h11, far), new Vec3(0f, h10 - h11, -TileSize), new Vec3(-TileSize, h01 - h11, 0f));
                }
                at += FloatsPerTile;
            }
        }
        return planes;
    }

    private static void Store(float[] planes, int at, Vec3 corner, Vec3 first, Vec3 second)
    {
        var normal = VectorMath.NormalizedByInverse(VectorMath.Cross(first, second));
        planes[at] = normal.X;
        planes[at + 1] = normal.Y;
        planes[at + 2] = normal.Z;
        planes[at + 3] = (float)VectorMath.Dot(corner, normal);
    }
}

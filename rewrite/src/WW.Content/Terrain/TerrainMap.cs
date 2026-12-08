namespace WW.Content.Terrain;

/// <summary>Baked light of one triangle of a tile: the shade row (0..31 of the tile palette) at each of its three corners.</summary>
/// <param name="Corner0">Shade row at the first corner.</param>
/// <param name="Corner1">Shade row at the second corner.</param>
/// <param name="Corner2">Shade row at the third corner.</param>
// orig: Terrain_LoadPage_ (terrain.c); the original copies each byte to three colour channels (shifted left by 3 on a 3D card)
public readonly record struct TriangleLight(byte Corner0, byte Corner1, byte Corner2);

/// <summary>One square of the terrain.</summary>
/// <param name="TextureIndex">Index into <see cref="TerrainMap.TileNames"/>; 0 = void (nothing is drawn and the tile is invisible).</param>
/// <param name="Height">Height of the tile's corner at (x, y) in world units (planes are built from it and the +x, +y, +x+y neighbours).</param>
/// <param name="FirstLight">Baked light of the first triangle (UNCERTAIN: which of the tile's two triangles comes first).</param>
/// <param name="SecondLight">Baked light of the second triangle.</param>
/// <param name="WallHeight">The word at +10 (TILE.unk4 in memory): the height of the walls standing on this corner, in world units; 4096 in every shipped tile. The drawing raises each wall's top corner by it.</param>
/// <param name="WallFlags">Low nibble: wall shape (0xF solid, single bits diagonal; bits 2 and 8 flip the triangle split). High nibble: the sides where a wall borders open ground (+x 0x10, +y 0x20, -x 0x40, -y 0x80).</param>
/// <param name="WaterKind">0 = dry, 1..6 = water types (select the surface height and the splash).</param>
/// <param name="WallType">0 none, 1 tree wall, 2 castle wall. The original clears bit 7 at load (it is the runtime "seen by the ray caster" mark).</param>
// orig: Terrain_LoadPage_ (terrain.c); field meanings from the SDK terrain.md and the original's TILE struct
public readonly record struct TerrainTile(
    ushort TextureIndex,
    short Height,
    TriangleLight FirstLight,
    TriangleLight SecondLight,
    short WallHeight,
    byte WallFlags,
    byte WaterKind,
    byte WallType);

/// <summary>A terrain map (SPOKExx.TMR): a square grid of tiles and the table that names their textures.</summary>
/// <param name="Width">Tiles along x (a multiple of 32, the "acre" size).</param>
/// <param name="Height">Tiles along y (a multiple of 32).</param>
/// <param name="EditorHeader">The 4096-byte header minus its first two words (width and height): editor leftovers the game never reads, kept so the file can be written back.</param>
/// <param name="TileNames">1024 four-character corner-type names, one per texture index; entry 0 is empty. Bytes are kept as Latin-1 characters (bit 7 of the fourth is a marker).</param>
/// <param name="Tiles">Row-major, <c>y * Width + x</c>.</param>
// orig: Terrain_Load_ (terrain.c), Terrain_LoadPage_ (terrain.c)
public sealed record TerrainMap(
    int Width,
    int Height,
    ReadOnlyMemory<byte> EditorHeader,
    IReadOnlyList<string> TileNames,
    IReadOnlyList<TerrainTile> Tiles)
{
    /// <summary>The tile at column x, row y.</summary>
    public TerrainTile this[int x, int y] => Tiles[(y * Width) + x];

    /// <summary>
    /// Whether the game loads a texture for this name-table entry: not an empty name, not one starting with X or x, and not one
    /// with bit 7 set in its fourth byte (a marker for entries that are never drawn; none is used by a tile).
    /// </summary>
    // orig: Terrain_LoadTextures_ (terrain.c)
    public bool IsTextureLoaded(int index)
    {
        var name = TileNames[index];
        return name[0] != '\0' && name[0] is not ('X' or 'x') && name[3] < 0x80;
    }
}

namespace WW.Content.Terrain;

/// <summary>
/// The pictures of the terrain's walls and their shade tables, as the game loads them for a world segment: four tree walls (128 x 512), the trees' canopy (128 x 128),
/// the castle wall and the castle's canopy. Spoke 11 (the jungle) has palm trees in place of the forest's.
/// </summary>
// orig: Terrain_LoadTextures_ (terrain.c)
// orig: Terrain_LoadPalettes_ (terrain.c)
// the seven Bitmap_LoadFromBMP calls into TERRMAP.walls; the palettes 6 and 7
public static class TerrainWallFiles
{
    /// <summary>The slot of the first tree wall; the four tree walls are slots 0 to 3.</summary>
    public const int FirstTreeWall = 0;

    /// <summary>The slot of the trees' canopy.</summary>
    public const int TreeCanopy = 4;

    /// <summary>The slot of the castle wall.</summary>
    public const int CastleWall = 5;

    /// <summary>The slot of the castle's canopy.</summary>
    public const int CastleCanopy = 6;

    /// <summary>How many slots.</summary>
    public const int Count = 7;

    private const int PalmSpoke = 11;

    /// <summary>The picture file of wall slot <paramref name="slot"/> (0..6) in world segment <paramref name="spoke"/>.</summary>
    public static string Picture(int spoke, int slot)
    {
        var trees = spoke == PalmSpoke ? "plm" : "for";
        return slot switch
        {
            >= FirstTreeWall and < TreeCanopy => $"tiles/forest/{trees}wal{slot:00}.bmp",
            TreeCanopy => $"tiles/forest/{trees}can00.bmp",
            CastleWall => "tiles/forest/caswal00.bmp",
            CastleCanopy => "tiles/forest/cascan00.bmp",
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "a wall slot is 0..6"),
        };
    }

    /// <summary>The shade table that colours wall slot <paramref name="slot"/>: the trees' (palette 6) for slots 0 to 4, the castle's (palette 7) for 5 and 6.</summary>
    public static string Palette(int spoke, int slot) => slot switch
    {
        >= FirstTreeWall and < CastleWall => spoke == PalmSpoke ? "tiles/forest/plmwal.p16" : "tiles/forest/forwal.p16",
        CastleWall or CastleCanopy => "tiles/forest/caswal.p16",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "a wall slot is 0..6"),
    };
}

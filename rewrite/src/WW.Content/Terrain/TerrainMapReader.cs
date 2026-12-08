using System.Text;

namespace WW.Content.Terrain;

/// <summary>Reader of terrain map files.</summary>
// orig: Terrain_Load_ (terrain.c), Terrain_LoadPage_ (terrain.c)
public static class TerrainMapReader
{
    /// <summary>Size of the header and of the tile-name table, each.</summary>
    public const int BlockSize = 4096;

    /// <summary>Number of texture names in the table.</summary>
    public const int NameCount = 1024;

    /// <summary>Bytes of one tile record.</summary>
    public const int TileSize = 16;

    private const int AcreSize = 32;
    private const byte WallTypeMask = 0x7F;
    private const string Kind = "terrain map";

    /// <summary>
    /// Parses a whole file: header, name table, then width * height tile records. Raises <see cref="ContentFormatException"/> for a
    /// size that is not a multiple of the acre (the original's "Terrain Map Does Not Conform To Acre Boundaries") or a file whose
    /// length does not match the dimensions.
    /// </summary>
    public static TerrainMap Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, Kind);
        if (file.Length < 2 * BlockSize)
        {
            throw r.Fail("shorter than the header and the name table");
        }
        var width = r.ReadInt32();
        var height = r.ReadInt32();
        if (width <= 0 || height <= 0 || width % AcreSize != 0 || height % AcreSize != 0)
        {
            throw r.Fail($"{width} x {height} tiles does not conform to the 32-tile acre");
        }
        var expected = (2L * BlockSize) + ((long)width * height * TileSize);
        if (file.Length != expected)
        {
            throw r.Fail($"size {file.Length} does not match {width} x {height} tiles ({expected})");
        }
        var editorHeader = file.Slice(8, BlockSize - 8);
        r.Seek(BlockSize);
        var names = new string[NameCount];
        for (var i = 0; i < NameCount; i++)
        {
            names[i] = Encoding.Latin1.GetString(r.Take(4));
        }
        var tiles = new TerrainTile[width * height];
        for (var i = 0; i < tiles.Length; i++)
        {
            tiles[i] = ReadTile(r);
        }
        return new TerrainMap(width, height, editorHeader, names, tiles);
    }

    private static TerrainTile ReadTile(ByteReader r)
    {
        var texture = r.ReadUInt16();
        var height = r.ReadInt16();
        var first = new TriangleLight(r.ReadByte(), r.ReadByte(), r.ReadByte());
        var second = new TriangleLight(r.ReadByte(), r.ReadByte(), r.ReadByte());
        var wallHeight = r.ReadInt16();
        var wallFlags = r.ReadByte();
        var water = r.ReadByte();
        var wallType = (byte)(r.ReadByte() & WallTypeMask);
        if (r.ReadByte() != 0)
        {
            throw r.Fail("a tile record's last byte is not 0");
        }
        return new TerrainTile(texture, height, first, second, wallHeight, wallFlags, water, wallType);
    }
}

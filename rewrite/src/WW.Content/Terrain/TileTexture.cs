namespace WW.Content.Terrain;

/// <summary>
/// The 128 x 128 colour-index image of one terrain tile (a <c>tiles/80n/NAME.mip</c> file keeps four mip levels, 128, 64, 32 and 16
/// pixels wide, one byte per pixel; only the first is kept here). The indices select colours of the tile directory's <c>pal.p16</c>.
/// </summary>
/// <param name="Indices">128 x 128 palette indices, row by row.</param>
// orig: Load_TerrainMipMap_ (terrain.c) reads four levels of (128 >> k) squared bytes
public sealed record TileTexture(ReadOnlyMemory<byte> Indices)
{
    /// <summary>Width and height of the first level.</summary>
    public const int Size = 128;

    /// <summary>Size of the whole file: the four levels one after the other.</summary>
    public const int FileSize = (Size * Size) + (64 * 64) + (32 * 32) + (16 * 16);
}

/// <summary>Reads a terrain tile texture file.</summary>
// orig: Load_TerrainMipMap_ (terrain.c)
public static class TileTextureReader
{
    /// <summary>Parses a <c>.mip</c> file.</summary>
    /// <exception cref="ContentFormatException">The file is not exactly four mip levels long.</exception>
    public static TileTexture Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "tile texture");
        if (file.Length != TileTexture.FileSize)
        {
            throw reader.Fail($"size {file.Length}, expected {TileTexture.FileSize}");
        }
        return new TileTexture(reader.ReadBytes(TileTexture.Size * TileTexture.Size));
    }
}

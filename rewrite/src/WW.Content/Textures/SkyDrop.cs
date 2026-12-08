namespace WW.Content.Textures;

/// <summary>
/// The outdoor sky's panorama (<c>skydrop.m2k</c>): a band of <see cref="Width"/> x <see cref="Height"/> pixels around the whole horizon, each pixel an index into
/// a table of 2,048 RGB565 colours (the game makes its fades from that table). Spoke 0's is 1,024 x 90 and uses 1,532 colours.
/// </summary>
/// <param name="Width">Pixels around the horizon (the whole turn).</param>
/// <param name="Height">Pixel rows, the top row first.</param>
/// <param name="ColoursUsed">How many of the table's colours the file says it uses.</param>
/// <param name="Rgb565">The colour table, 2,048 entries.</param>
/// <param name="Indices">Width x Height colour indices, row by row.</param>
// orig: LoadSkyAndTree_ (d6spoke.c); reads the file into _gSkyDrop
// orig: MakeSkyPal2K565_ (d6spoke.c); builds the screen colours from its 2K table
public sealed record SkyDrop(int Width, int Height, int ColoursUsed, ReadOnlyMemory<ushort> Rgb565, ReadOnlyMemory<ushort> Indices)
{
    /// <summary>Entries of the colour table.</summary>
    public const int TableSize = 2048;

    /// <summary>The RGB565 colour of pixel (x, y); an index past the table is black.</summary>
    public ushort Color(int x, int y)
    {
        var index = Indices.Span[(y * Width) + x];
        return index < TableSize ? Rgb565.Span[index] : (ushort)0;
    }
}

/// <summary>Reads <c>skydrop.m2k</c>: three 32-bit integers (width, height, colours used), the 2,048-colour table, then the pixels as 16-bit indices.</summary>
// orig: LoadSkyAndTree_ (d6spoke.c)
// the layout checked by size on the retail file
public static class SkyDropReader
{
    private const int HeaderSize = 12;

    /// <summary>Parses the whole file; a size that disagrees with its width and height is malformed.</summary>
    public static SkyDrop Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "M2K");
        var width = reader.ReadInt32();
        var height = reader.ReadInt32();
        var used = reader.ReadInt32();
        if (width <= 0 || height <= 0 || file.Length != HeaderSize + (SkyDrop.TableSize * 2) + (2L * width * height))
        {
            throw reader.Fail($"size {file.Length} does not fit {width} x {height}");
        }
        var table = new ushort[SkyDrop.TableSize];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = reader.ReadUInt16();
        }
        var indices = new ushort[width * height];
        for (var i = 0; i < indices.Length; i++)
        {
            indices[i] = reader.ReadUInt16();
        }
        return new SkyDrop(width, height, used, table, indices);
    }
}

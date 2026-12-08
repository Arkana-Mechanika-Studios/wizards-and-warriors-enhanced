namespace WW.Content.Textures;

/// <summary>
/// One shade table: 32 brightness rows of 256 colours, each colour RGB565. Row 31 is the full colour, row 0 the darkest.
/// Used as the palette of a wad texture, of a model, of a font or of terrain tiles. The values are the file's own
/// (no gamma applied; the original applies gamma and a pixel-format conversion at load time, which is a host concern).
/// </summary>
/// <param name="Rgb565">32 x 256 colours, row by row (shade-major).</param>
// orig: Pal16_Load_ (pal16.c), RefPal16_Load_ (pal16.c); read the .p16 file
// orig: Texlist_LoadBSPWadfile_ (texlist.c); reads the same block inside a .twd
public sealed record ShadeTable(ReadOnlyMemory<ushort> Rgb565)
{
    /// <summary>Number of brightness rows.</summary>
    public const int Rows = 32;

    /// <summary>Colours per row (one per pixel index).</summary>
    public const int Columns = 256;

    /// <summary>Size of one table in a file, in bytes.</summary>
    public const int FileSize = Rows * Columns * 2;

    /// <summary>The RGB565 colour of pixel index <paramref name="index"/> (0..255) at brightness <paramref name="shade"/> (0..31).</summary>
    public ushort Color(int shade, int index)
    {
        if ((uint)shade >= Rows || (uint)index >= Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(shade), $"shade {shade} / index {index} outside {Rows} x {Columns}");
        }
        return Rgb565.Span[shade * Columns + index];
    }

    /// <summary>Reads one table (<see cref="FileSize"/> bytes) at the reader's position.</summary>
    internal static ShadeTable Read(ByteReader reader)
    {
        var colours = new ushort[Rows * Columns];
        for (var i = 0; i < colours.Length; i++)
        {
            colours[i] = reader.ReadUInt16();
        }
        return new ShadeTable(colours);
    }
}

/// <summary>Reads a stand-alone <c>.p16</c> shade table file (tiles, fonts, effects): exactly one <see cref="ShadeTable"/>.</summary>
// orig: Pal16_Load_ (pal16.c), RefPal16_Load_ (pal16.c)
public static class ShadeTableReader
{
    /// <summary>Parses a whole <c>.p16</c> file; any size other than 0x4000 bytes is malformed.</summary>
    public static ShadeTable Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "P16");
        if (file.Length != ShadeTable.FileSize)
        {
            throw reader.Fail($"size {file.Length}, expected {ShadeTable.FileSize}");
        }
        return ShadeTable.Read(reader);
    }
}

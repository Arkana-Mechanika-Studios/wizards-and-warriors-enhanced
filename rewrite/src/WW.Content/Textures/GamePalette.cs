namespace WW.Content.Textures;

/// <summary>
/// The game's default palette file <c>DEEP6.PAL</c>: 256 RGB888 base colours, followed by a 32 x 256 byte lookup table
/// that only the original's assembler span routine uses.
/// </summary>
/// <param name="BaseColors">768 bytes, R G B for pixel index 0..255.</param>
/// <param name="ShadeLookup">8192 bytes, 32 rows x 256 (UNCERTAIN meaning: a pixel-to-pixel remap per brightness row; not needed by a new renderer).</param>
// orig: Palette_Load_ (palette.c)
public sealed record GamePalette(ReadOnlyMemory<byte> BaseColors, ReadOnlyMemory<byte> ShadeLookup)
{
    /// <summary>Size of the file in bytes (the original reads exactly this much).</summary>
    public const int FileSize = 8960;
}

/// <summary>Reads <c>DEEP6.PAL</c>.</summary>
// orig: Palette_Load_ (palette.c)
public static class GamePaletteReader
{
    private const int BaseColorBytes = 256 * 3;

    /// <summary>Parses the file; it must be exactly <see cref="GamePalette.FileSize"/> bytes.</summary>
    public static GamePalette Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "PAL");
        if (file.Length != GamePalette.FileSize)
        {
            throw reader.Fail($"size {file.Length}, expected {GamePalette.FileSize}");
        }
        var colours = reader.ReadBytes(BaseColorBytes);
        var lookup = reader.ReadBytes(GamePalette.FileSize - BaseColorBytes);
        return new GamePalette(colours, lookup);
    }
}

namespace WW.Content.Lighting;

/// <summary>A light colour. The fourth byte of the file record is unused padding.</summary>
// orig: Load_BSP_ColoredLights_ (cardlite.c) reads .rgb
public readonly record struct LightColor(byte Red, byte Green, byte Blue, byte UnusedPadding);

/// <summary>The colours of a level's lights (.rgb), 4 bytes each, in the same order as the .lgt lights.</summary>
// orig: Load_BSP_ColoredLights_ (cardlite.c)
public sealed record LightColorList(IReadOnlyList<LightColor> Colors)
{
    private const int RecordSize = 4;

    /// <summary>Reads a .rgb file.</summary>
    public static LightColorList Parse(ReadOnlyMemory<byte> file)
    {
        if (file.Length % RecordSize != 0)
        {
            throw new ContentFormatException($"Light colours: {file.Length} bytes is not a multiple of {RecordSize}");
        }
        var reader = new ByteReader(file, "Light colours");
        var colors = new LightColor[file.Length / RecordSize];
        for (var i = 0; i < colors.Length; i++)
        {
            colors[i] = new LightColor(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
        }
        return new LightColorList(colors);
    }
}

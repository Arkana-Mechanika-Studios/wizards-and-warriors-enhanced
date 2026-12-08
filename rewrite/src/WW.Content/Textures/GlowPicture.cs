namespace WW.Content.Textures;

/// <summary>
/// A glow picture (<c>.alf</c> in efxgfx\): an RGB565 colour and an alpha of 0 (see-through) to 31 (solid) for each pixel, drawn blended over the scene.
/// </summary>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Alpha">The pixels' alphas, row by row.</param>
/// <param name="Colours">The pixels' colours, row by row.</param>
// orig: Alpha_Load_ (alpha.c); the magic " FLA" and version 1, the width and height (4 bytes each), then the alphas, then the colours
public sealed record GlowPicture(int Width, int Height, byte[] Alpha, ushort[] Colours)
{
    private const uint Magic = 0x414C4620;
    private const int Version = 1, HeaderBytes = 16;

    /// <summary>The highest alpha: a solid pixel.</summary>
    // orig: Alpha_Init_ (alpha.c); its tables blend in 32 steps
    public const int Solid = 31;

    /// <summary>The picture of a file; null for anything else or a file cut short (the original stops with an error).</summary>
    public static GlowPicture? Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderBytes || BitConverter.ToUInt32(file[..4]) != Magic || BitConverter.ToInt32(file[4..8]) != Version)
        {
            return null;
        }
        int width = BitConverter.ToInt32(file[8..12]), height = BitConverter.ToInt32(file[12..16]);
        var size = (long)width * height;
        if (width <= 0 || height <= 0 || HeaderBytes + (size * 3) > file.Length)
        {
            return null;
        }
        var alpha = file.Slice(HeaderBytes, (int)size).ToArray();
        var colours = new ushort[size];
        for (var i = 0; i < size; i++)
        {
            colours[i] = BitConverter.ToUInt16(file[(HeaderBytes + (int)size + (i * 2))..]);
        }
        return new GlowPicture(width, height, alpha, colours);
    }
}

using WW.Content;
using WW.Content.Text;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>
/// A game font (a <c>D6FNTnn.FNT</c>) as glyph bytes: its line height and its own 128 glyphs (an empty glyph where it has none), for the font builder of a
/// language pack's pixel fonts, which sees the game's fonts through this and not through the file reader.
/// </summary>
/// <param name="Height">The line height in rows.</param>
/// <param name="Glyphs">Its glyphs by code, 0 to 127.</param>
// new: not in the original; the 1.1 pixel fonts (rewrite/packaging/the project's design notes)
public sealed record GameFontFace(int Height, IReadOnlyList<PixelGlyph> Glyphs)
{
    /// <summary>The font file <paramref name="file"/> of the game's files; null, and why, when it is missing or cannot be read.</summary>
    public static GameFontFace? Read(IGameFiles files, string file, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(files);
        problem = null;
        if (!files.Exists(file))
        {
            problem = $"{file}: not in the game folder";
            return null;
        }
        try
        {
            var font = FontGlyphReader.Read(files.Read(file), file);
            return new GameFontFace(font.Height, [.. font.Glyphs.Take(GameFont.OwnGlyphs).Select(g => PixelGlyph.Of(g, font.Height))]);
        }
        catch (ContentFormatException e)
        {
            problem = $"{file}: {e.Message}";
            return null;
        }
    }

    /// <summary>A PNG's pixels (RGBA, row by row); an <see cref="InvalidDataException"/> for a file that is no PNG this program reads.</summary>
    public static (int Width, int Height, byte[] Rgba) Picture(byte[] png)
    {
        try
        {
            return PngReader.Read(png);
        }
        catch (ContentFormatException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }
}

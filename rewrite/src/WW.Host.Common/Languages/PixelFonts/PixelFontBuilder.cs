using System.Text;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// Makes the accented Latin letters a language needs in one of the game's own font faces, in its own look (rewrite/packaging/the project's design notes, "Fonts in
/// the game's own look"): the accented letters of Latin-1 and Latin Extended-A by putting the accent onto the face's own base letter (<see cref="GlyphMarks"/>),
/// the Latin letters no face has a base for drawn from our own pixel designs fitted to the face's rows, widths and strokes (<see cref="GlyphDesigns"/>), the
/// rest of the languages' letters and signs made from the face's glyphs (<see cref="GlyphSpecials"/>); every new stroke in the face's colours and ring
/// (<see cref="FaceStyle"/>). Only the letters the face lacks are made: the game's own 128 glyphs stay the player's file's. Greek and Cyrillic are not built:
/// they are drawn in HD (<see cref="DrawnInHd"/>); the Russian letters are drawn in a face only for the converter's letter guess (<see cref="Russian"/>).
/// </summary>
// new: not in the original; Darklands Restoration's Fonts/PixelFontBuilder.cs, for this game's faces (one-plane and colour, plain and outlined, 7 to 19 rows).
// The game's glyphs are read from the player's files here and never stored in the program.
public static class PixelFontBuilder
{
    /// <summary>The code points the built letters start at: the game's fonts hold 0 to 127.</summary>
    public const char FirstBuilt = (char)128;

    /// <summary>The accented Latin letters (and signs) made for <paramref name="font"/>, by code point (none below <see cref="FirstBuilt"/>).</summary>
    public static IReadOnlyDictionary<char, PixelGlyph> Build(GameFontFace font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var (face, all, made, add) = Start(font);
        AddDesigns(c => !DrawnInHd(c), face, all, add);
        foreach (var (letter, glyph) in GlyphSpecials.Made(all, face))
        {
            add(letter, glyph);
        }
        foreach (var range in LatinRanges)
        {
            for (var code = range.First; code <= range.Last; code++)
            {
                add((char)code, Accented((char)code, all, face));
            }
        }
        return made;
    }

    /// <summary>
    /// The Russian letters drawn in <paramref name="font"/>'s face (those its Latin glyphs draw, А = A ...; the others from our designs; Ё and Й with their
    /// marks), for the converter's letter guess to compare a keyboard-coded translation's glyphs with (<see cref="KeyboardFontLetters"/>); never written into a
    /// pack: Cyrillic is drawn in HD.
    /// </summary>
    internal static IReadOnlyDictionary<char, PixelGlyph> Russian(GameFontFace font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var (face, all, made, add) = Start(font);
        foreach (var (letter, latin) in LookAlikes)
        {
            add(letter, all.GetValueOrDefault(latin)?.Copy());
        }
        AddDesigns(DrawnInHd, face, all, add);
        foreach (var letter in "ЁЙёй")
        {
            add(letter, Accented(letter, all, face));
        }
        return made;
    }

    /// <summary>Whether a letter is Greek or Cyrillic: drawn in HD, never in a pack's pixel fonts (a pack built by an earlier version has them; not read).</summary>
    public static bool DrawnInHd(char letter) => letter is >= (char)0x0370 and <= (char)0x052F;

    // the face, every glyph it has and is given (its own and those made), the letters made, and the step that adds a made one the face lacks
    private static (FaceStyle Face, Dictionary<char, PixelGlyph> All, SortedDictionary<char, PixelGlyph> Made, Action<char, PixelGlyph?> Add) Start(GameFontFace font)
    {
        var face = FaceStyle.Of(font);
        var all = face.Glyphs.ToDictionary(p => p.Key, p => p.Value);
        var made = new SortedDictionary<char, PixelGlyph>();
        void Add(char c, PixelGlyph? glyph)
        {
            if (glyph is not null && c >= FirstBuilt && !all.ContainsKey(c))
            {
                all[c] = glyph;
                made[c] = glyph;
            }
        }
        return (face, all, made, Add);
    }

    // the drawings the face lacks a letter for, fitted to it: a small letter of a face of capitals takes its capital's drawing (at the capitals' rows in a
    // face whose small letters are its capitals, at the small letters' rows in a face of small capitals)
    private static void AddDesigns(Func<char, bool> wanted, FaceStyle face, Dictionary<char, PixelGlyph> all, Action<char, PixelGlyph?> add)
    {
        foreach (var (letter, design) in GlyphDesigns.All.Where(d => wanted(d.Key)).OrderBy(d => d.Key))
        {
            var capital = char.ToUpperInvariant(letter);
            if (face.CapsOnly && capital != letter && (all.GetValueOrDefault(capital) ?? Fitted(capital, face, asSmall: false)) is { } same)
            {
                add(letter, same.Copy());
                continue;
            }
            var asSmall = face.SmallCaps && capital != letter && GlyphDesigns.All.TryGetValue(capital, out var big);
            add(letter, asSmall ? GlyphDesigns.Fit(GlyphDesigns.All[capital], face, asSmall: true) : GlyphDesigns.Fit(design, face, asSmall: false));
        }
    }

    private static PixelGlyph? Fitted(char letter, FaceStyle face, bool asSmall) =>
        GlyphDesigns.All.TryGetValue(letter, out var design) ? GlyphDesigns.Fit(design, face, asSmall) : null;

    // a letter that is a base letter and marks (its Unicode decomposition) made from the base letter's glyph; null when the face lacks the base or a mark
    private static PixelGlyph? Accented(char code, Dictionary<char, PixelGlyph> all, FaceStyle face)
    {
        if (all.ContainsKey(code) || char.IsSurrogate(code))
        {
            return null;
        }
        var decomposed = code.ToString().Normalize(NormalizationForm.FormD);
        if (decomposed.Length < 2 || !all.TryGetValue(decomposed[0], out var glyph))
        {
            return null;
        }
        foreach (var mark in decomposed[1..])
        {
            if (GlyphMarks.Compose(glyph, mark, decomposed[0], face) is not { } marked)
            {
                return null;
            }
            glyph = marked;
        }
        return glyph;
    }

    // the accented Latin letters: Latin-1 and Latin Extended-A, Romanian Ș ș Ț ț (comma below)
    private static readonly IReadOnlyList<(int First, int Last)> LatinRanges = [(0x00C0, 0x017F), (0x0218, 0x021B)];

    // ---------------------------------------------------------------- the Russian letters the Latin glyphs draw (the converter's letter guess only)
    private static readonly IReadOnlyList<(char Letter, char Latin)> LookAlikes =
    [
        ('А', 'A'), ('В', 'B'), ('Е', 'E'), ('К', 'K'), ('М', 'M'), ('Н', 'H'), ('О', 'O'), ('Р', 'P'), ('С', 'C'), ('Т', 'T'), ('Х', 'X'),
        ('а', 'a'), ('е', 'e'), ('о', 'o'), ('р', 'p'), ('с', 'c'), ('у', 'y'), ('х', 'x'),
    ];
}

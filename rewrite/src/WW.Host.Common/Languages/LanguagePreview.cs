using WW.Host.Common.Languages.PixelFonts;
using WW.Host.Common.Packs;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages;

/// <summary>
/// A text drawn as the game draws it, for the translators' editor (the W&amp;W Workshop): its lines in the skin's font of its box (the player's own
/// <c>D6FNT*.FNT</c> glyphs in the original's lettering, the HD faces, a pack's own <c>hd-fonts.json</c> faces over them, in HD lettering), how wide the widest
/// line is against the box's room, and the letters no face can draw.
/// </summary>
/// <param name="Width">The picture's width in its pixels.</param>
/// <param name="Height">Its height.</param>
/// <param name="Rgba">Its pixels, four bytes each (red, green, blue, alpha), row by row.</param>
/// <param name="Scale">The picture's pixels a pixel of the 640 x 480 screen.</param>
/// <param name="Measured">The widest line, in the 640 x 480 screen's pixels, as the game measures it (before a line wider than its box is narrowed).</param>
/// <param name="Lines">The lines drawn (a message broken at its window's width, its line breaks and page ends kept).</param>
/// <param name="Hd">
/// Drawn in the HD lettering, wholly or in part (the setting's default; forced when a text holds letters past the game's fonts' 128 and the pack has no pixel
/// fonts; a line holding a letter the pack's pixel fonts lack).
/// </param>
/// <param name="Lacking">The letters no face of the lettering drawn can draw ("" none).</param>
// new: not in the original; the Workshop's live preview (Darklands Restoration's TextPreview, drawn by this program's SkinWriter)
public sealed record PreviewPicture(int Width, int Height, byte[] Rgba, int Scale, int Measured, IReadOnlyList<string> Lines, bool Hd, string Lacking);

/// <summary>
/// The Workshop's live preview of texts (Darklands Restoration's <c>TextPreview</c>, fitted to this program): each line drawn by the same <c>SkinWriter</c> the
/// game's screens use, on the software canvas, in the font of the text's box. A message (<c>@</c> a line break, <c>]</c> a page end) is broken at its window's
/// width in the font that draws it, as the game breaks a translated message. Reads the player's own game files and, when given, a pack's own fonts (its HD
/// faces and its letters built in the look of the game's fonts).
/// </summary>
// new: not in the original; the Workshop's preview
public sealed class LanguagePreview
{
    /// <summary>The font of a text whose box no screen of the tour measured: the message window's.</summary>
    public const string DefaultFont = "dialog";

    /// <summary>The message window's width in the 640 x 480 screen's pixels: where a message with no box is broken (the overlay's own width).</summary>
    public const int WindowWidth = 408;

    /// <summary>The picture's pixels a screen pixel.</summary>
    private const int Scale = 2;

    private const int Pad = 4;

    private static readonly (byte R, byte G, byte B) Paper = (36, 28, 20);
    private static readonly (byte R, byte G, byte B) Ink = (236, 226, 200);

    private readonly SkinPictures _pictures;
    private readonly FontSet _fonts;
    private readonly Framebuffer _picture = new(UiPlacement.ScreenWidth * Scale, UiPlacement.ScreenHeight * Scale);
    private readonly UiPlacement _place = new(UiPlacement.ScreenWidth * Scale, UiPlacement.ScreenHeight * Scale, 1, UiScaling.Sharp, []);

    /// <summary>The preview over the game in <paramref name="files"/>, with the pack at <paramref name="pack"/>'s own HD fonts when it has any.</summary>
    /// <param name="files">The player's game files (the original's fonts).</param>
    /// <param name="pack">A language pack's folder or zip (null: the shipped HD faces).</param>
    /// <param name="report">Where a problem with the pack's fonts is said (they are then the shipped faces).</param>
    public LanguagePreview(IGameFiles files, string? pack = null, Action<string>? report = null)
    {
        var packFiles = pack is null ? null : PackFiles.Open(pack, out _);
        Glyphs = packFiles is null ? new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>>() : PixelFontFile.ByFont(PixelFontFile.ReadAll(packFiles, report ?? (_ => { })));
        _pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(files) { AddedGlyphs = Glyphs }) { Report = false };
        _fonts = packFiles is not null && packFiles.Has(PackFonts.FileName) ? PackFonts.Read(packFiles, report ?? (_ => { })) ?? FontSet.Default : FontSet.Default;
    }

    /// <summary>The pack's letters built in the look of the game's fonts, by font file (none: empty).</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<char, PixelGlyph>> Glyphs { get; }

    /// <summary>Whether a letter can be drawn in the original's lettering in the skin font <paramref name="font"/> (its own 128, or the pack's built letters).</summary>
    public bool OriginalHas(string font, char c) => _pictures.Font(font.Length > 0 && _pictures.Font(font) is not null ? font : DefaultFont)?.Has(c) == true;

    /// <summary>Whether a letter can be drawn in the HD lettering (a face of the set has it).</summary>
    public bool HdHas(char c) => _fonts.Faces.Concat(FontSet.Default.Faces).Any(f => f.Has(c));

    /// <summary>
    /// Draws <paramref name="text"/> (the game's form: <c>@</c> a line break, <c>]</c> a page end) in the skin font <paramref name="font"/>, in the HD lettering
    /// or the original's, as the game draws a pack's text: in HD whatever is asked when the text holds letters past the game's fonts and the pack has no pixel
    /// fonts; with them, a line holding a letter they lack in HD. A <paramref name="windowed"/> text (a message) is broken at <paramref name="room"/> (the
    /// message window's width when 0); another text's line wider than its box's <paramref name="room"/> is narrowed to fit it, as the game draws a pack's words
    /// (<c>SkinWriter.Text</c>), while <see cref="PreviewPicture.Measured"/> keeps its full width.
    /// </summary>
    public PreviewPicture Draw(string text, string font, bool hd, bool windowed, int room)
    {
        ArgumentNullException.ThrowIfNull(text);
        var key = font.Length > 0 && _pictures.Font(font) is not null ? font : DefaultFont;
        hd |= Glyphs.Count == 0 && text.Any(c => c > '~');
        var writer = new SkinWriter(_pictures) { Mode = hd ? TextMode.Hd : TextMode.Original, Fonts = _fonts, HdFallback = true };
        var image = _pictures.Font(key);
        var width = windowed ? (room > 0 ? room : WindowWidth) : 0;
        var lines = text.Split('@', ']').SelectMany(part => width > 0 ? writer.Broken(new TextStyle(Font: key), part.Trim(' '), width) : [part]).ToList();
        var height = image?.Height ?? WW.Fonts.PixelFont.Height;
        var rows = Math.Min(lines.Count, (UiPlacement.ScreenHeight - (2 * Pad)) / Math.Max(1, height + 2));
        var measured = lines.Count == 0 ? 0 : lines.Max(l => writer.Measure(image, l));
        var fitTo = windowed ? 0 : room;
        var (w, h) = (Math.Clamp((fitTo > 0 ? fitTo : Math.Max(measured, room)) + (2 * Pad), 16, UiPlacement.ScreenWidth), (rows * (height + 2)) + (2 * Pad));
        _picture.Clear(Paper.R, Paper.G, Paper.B);
        var canvas = new FramebufferCanvas(_picture);
        for (var row = 0; row < rows; row++)
        {
            writer.Line(canvas, _place, image, lines[row], Pad, Pad + (row * (height + 2)), Ink, fitTo);
        }
        var lacking = string.Concat(text.Where(c => c > '~' && !char.IsWhiteSpace(c) && !HdHas(c) && (hd || image?.Has(c) != true)).Distinct());
        var inHd = hd || lines.Any(l => l.Any(c => c > '~' && image?.Has(c) != true));
        return new PreviewPicture(w * Scale, h * Scale, Crop(w * Scale, h * Scale), Scale, measured, lines, inHd, lacking);
    }

    // the top left part of the picture
    private byte[] Crop(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            Array.Copy(_picture.Rgba, y * _picture.Width * 4, rgba, y * width * 4, width * 4);
        }
        return rgba;
    }
}

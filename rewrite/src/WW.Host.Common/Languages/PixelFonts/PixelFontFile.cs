using System.Text;
using System.Text.Json;
using WW.Runner.Assets;
using WW.Host.Common.Packs;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>A language pack's letters built in the look of one of the game's fonts: the font file, its line height, the letters by code point.</summary>
/// <param name="FontFile">The game's font file the letters are for (<c>D6FNT57.FNT</c>).</param>
/// <param name="Height">Their rows (the font's line height).</param>
/// <param name="Glyphs">The letters, each its width and its bytes.</param>
// new: not in the original; a pack's pixel font (rewrite/packaging/the project's design notes)
public sealed record PixelFont(string FontFile, int Height, IReadOnlyDictionary<char, PixelGlyph> Glyphs);

/// <summary>
/// A language pack's pixel fonts (capability <c>pixel-fonts</c>; rewrite/packaging/the project's design notes): in its
/// <c>pixel-fonts/</c> folder, for each of the game's font files it adds letters to, a <c>D6FNTnn.json</c> and its picture <c>D6FNTnn.png</c>. The JSON says
/// <c>format</c> (1), the <c>font</c> file, its <c>height</c>, the <c>image</c>, and each letter's place in it, <c>[x, y, width]</c>. The picture is 8-bit grey:
/// a pixel's grey level is the byte the game's font file would hold (0 nothing; a one-plane font's 1 the letter and 255 its outline; a colour font's the
/// colour's number in its palette), so the letters draw through the game's own palettes. Only letters past the font's own 128 are read: the game's own glyphs
/// stay the player's files'. A pack whose pixel fonts hold Greek or Cyrillic letters (built by an earlier version) has none of its pixel fonts read: it is
/// drawn in HD as the same pack without them.
/// </summary>
// new: not in the original; Darklands Restoration's fonts/slotN.json and .png (a picture and the glyphs' boxes), for this game's fonts by file and their bytes
public static class PixelFontFile
{
    /// <summary>The folder of a pack's pixel fonts.</summary>
    public const string Folder = "pixel-fonts/";

    /// <summary>The format this version reads and writes.</summary>
    public const int Format = 1;

    private const int Columns = 32;

    /// <summary>The JSON's name for a font file (<c>D6FNT57.FNT</c>: <c>D6FNT57.json</c>).</summary>
    public static string JsonOf(string fontFile) => Path.GetFileNameWithoutExtension(fontFile).ToUpperInvariant() + ".json";

    /// <summary>Writes a font's built letters into the pack folder's <see cref="Folder"/> (its JSON and its picture).</summary>
    public static void Write(string pack, string fontFile, int height, IReadOnlyDictionary<char, PixelGlyph> glyphs)
    {
        ArgumentNullException.ThrowIfNull(glyphs);
        var ordered = glyphs.OrderBy(g => g.Key).ToList();
        var cell = Math.Max(1, ordered.Select(g => g.Value.Width).DefaultIfEmpty(0).Max() + 1);
        var rows = Math.Max(1, (ordered.Count + Columns - 1) / Columns);
        var (width, imageHeight) = (Columns * cell, rows * (height + 1));
        var grey = new byte[width * imageHeight];
        var boxes = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        for (var i = 0; i < ordered.Count; i++)
        {
            var (code, glyph) = ordered[i];
            var (x0, y0) = (i % Columns * cell, i / Columns * (height + 1));
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < glyph.Width; x++)
                {
                    grey[((y0 + y) * width) + x0 + x] = glyph[x, y];
                }
            }
            boxes[code.ToString()] = [x0, y0, glyph.Width];
        }
        var folder = Path.Combine(pack, Folder.TrimEnd('/'));
        Directory.CreateDirectory(folder);
        var image = Path.GetFileNameWithoutExtension(JsonOf(fontFile)) + ".png";
        File.WriteAllBytes(Path.Combine(folder, image), PngWriter.EncodeGrey(width, imageHeight, grey));
        var json = new Dictionary<string, object>
        {
            ["format"] = Format, ["font"] = Path.GetFileName(fontFile).ToUpperInvariant(), ["height"] = height, ["image"] = image, ["glyphs"] = boxes,
        };
        File.WriteAllText(Path.Combine(folder, JsonOf(fontFile)),
            JsonSerializer.Serialize(json, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n",
            new UTF8Encoding(false));
    }

    /// <summary>
    /// What the pack check says of a pack's pixel fonts (warnings: the game then draws those letters in HD): a font that cannot be read, two for one font file,
    /// letters of the game's own 128 (never read), Greek or Cyrillic letters (built by an earlier version: the pack's pixel fonts not read), a picture no font names.
    /// </summary>
    public static IEnumerable<PackProblem> Problems(PackFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var problems = new List<PackProblem>();
        var fonts = ReadAll(files, line => problems.Add(new PackProblem(false, line.Replace("text: the language pack's ", "", StringComparison.Ordinal))));
        foreach (var font in fonts.Where(f => f.Glyphs.Keys.Any(c => c < PixelFontBuilder.FirstBuilt)))
        {
            var own = string.Concat(font.Glyphs.Keys.Where(c => c < PixelFontBuilder.FirstBuilt).Order());
            problems.Add(new PackProblem(false, $"{Folder}{JsonOf(font.FontFile)} gives letters of the game's own ({own}): they are not read (the game's own glyphs are its files')"));
        }
        var named = files.Files.Where(IsFontFile).Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        problems.AddRange(files.Files.Where(f => f.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) && !f[Folder.Length..].Contains('/')
            && f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !named.Contains(Path.GetFileNameWithoutExtension(f)))
            .Select(f => new PackProblem(false, $"{f} is no pixel font's picture: it is ignored")));
        return problems;
    }

    /// <summary>
    /// Every pixel font of a pack (its <see cref="Folder"/>'s JSON files), by font file; none when any holds a Greek or Cyrillic letter (a pack built by an
    /// earlier version: drawn in HD as without pixel fonts, since Greek and Cyrillic are always drawn in HD); what cannot be read, and fonts left out, are said
    /// to <paramref name="report"/>.
    /// </summary>
    public static IReadOnlyList<PixelFont> ReadAll(PackFiles files, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(report);
        var fonts = new List<PixelFont>();
        var inHd = false;
        foreach (var json in files.Files.Where(IsFontFile).Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var font = Read(files, json);
                inHd |= font.Glyphs.Keys.Any(PixelFontBuilder.DrawnInHd);
                fonts.Add(font);
            }
            catch (Exception e) when (e is JsonException or InvalidDataException or IOException or KeyNotFoundException
                or InvalidOperationException or FormatException or UnauthorizedAccessException)
            {
                report($"text: the language pack's {json} cannot be read ({e.Message}): its letters are drawn in HD");
            }
        }
        if (inHd)
        {
            report($"text: the language pack's {Folder} holds Greek or Cyrillic letters (built by an earlier version): its pixel fonts are not read, the pack is drawn in HD");
            return [];
        }
        foreach (var twice in fonts.GroupBy(f => f.FontFile, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            report($"text: the language pack has two pixel fonts for {twice.Key}: the first is used");
        }
        return [.. fonts.DistinctBy(f => f.FontFile, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The fonts' letters by the game's font file (its name, any case): what the game's font loader adds (<c>InterfaceAssets.AddedGlyphs</c>).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<char, PixelGlyph>> ByFont(IEnumerable<PixelFont> fonts) =>
        fonts.ToDictionary(f => Path.GetFileName(f.FontFile), f => f.Glyphs, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a pack's file is a pixel font's JSON (directly in <see cref="Folder"/>).</summary>
    public static bool IsFontFile(string file) =>
        file.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !file[Folder.Length..].Contains('/');

    // one font's JSON and picture
    private static PixelFont Read(PackFiles files, string json)
    {
        using var document = JsonDocument.Parse(files.Read(json), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;
        var format = root.GetProperty("format").GetInt32();
        if (format != Format)
        {
            throw new InvalidDataException($"made for pixel font format {format}; this version reads format {Format}");
        }
        var font = root.GetProperty("font").GetString() ?? throw new InvalidDataException("\"font\" names no font file");
        var height = root.GetProperty("height").GetInt32();
        var image = Folder + (root.GetProperty("image").GetString() ?? throw new InvalidDataException("\"image\" names no picture"));
        if (height is < 1 or > 64 || !files.Has(image))
        {
            throw new InvalidDataException(height is < 1 or > 64 ? $"a height of {height} rows" : $"its picture {image} is not in the pack");
        }
        var (width, pictureHeight, rgba) = GameFontFace.Picture(files.Read(image));
        var glyphs = new Dictionary<char, PixelGlyph>();
        foreach (var entry in root.GetProperty("glyphs").EnumerateObject())
        {
            var box = entry.Value.EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (entry.Name.Length != 1 || box.Length != 3 || box[2] < 1 || box[0] < 0 || box[1] < 0 || box[0] + box[2] > width || box[1] + height > pictureHeight)
            {
                throw new InvalidDataException($"the letter \"{entry.Name}\" has no place of {height} rows in its picture ([x, y, width] inside it)");
            }
            var pixels = new byte[box[2] * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < box[2]; x++)
                {
                    var at = (((box[1] + y) * width) + box[0] + x) * 4;
                    pixels[(y * box[2]) + x] = rgba[at + 3] == 0 ? (byte)0 : rgba[at];
                }
            }
            glyphs[entry.Name[0]] = new PixelGlyph(box[2], height, pixels);
        }
        return new PixelFont(font, height, glyphs);
    }
}

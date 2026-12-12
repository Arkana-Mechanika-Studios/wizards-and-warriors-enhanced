using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages.PixelFonts;

/// <summary>
/// Builds a language pack's pixel fonts from the player's own game fonts (<c>--make-font-pack</c>, the Workshop's <b>Font pack…</b>; rewrite/packaging/docs/
/// LOCALISATION.md, "Fonts in the game's own look"): for every font face the game draws its text in, the accented Latin letters made in that face's look
/// (<see cref="PixelFontBuilder"/>), written to the pack's <c>pixel-fonts/</c> (<see cref="PixelFontFile"/>), with a chart of each face's letters (four times
/// their pixels, as the game draws them) in <c>pixel-fonts/charts/</c> for judging them. A language written in other letters gets a sentence instead
/// (<see cref="Refusal"/>): Greek and Cyrillic, Chinese, Japanese and Korean are drawn in HD.
/// </summary>
// new: not in the original; Darklands Restoration's Fonts/FontPackMaker.cs, TranslatorCommands.MakeFontPack and Workshop.Text/FontNeeds.cs, for this game's faces
public static class PixelFontPack
{
    /// <summary>The charts' folder in a pack.</summary>
    public const string Charts = PixelFontFile.Folder + "charts/";

    /// <summary>The sentence a Chinese, Japanese or Korean pack gets instead of a font.</summary>
    public const string CjkRefusal =
        "Chinese, Japanese and Korean cannot be drawn in the game's own pixel fonts: their letters are drawn in HD, with a face of the pack's own that has them "
        + "(fonts/ and hd-fonts.json). A pixel font for them is planned for a later version.";

    /// <summary>The sentence a Greek or Cyrillic pack (or <c>--scripts greek,cyrillic</c>) gets instead of a font.</summary>
    public const string HdScriptsRefusal =
        "Greek and Cyrillic are drawn in HD text, in the shipped HD faces or the pack's own (fonts/ and hd-fonts.json): the font builder makes accented Latin "
        + "letters only.";

    // the languages written in Greek or Cyrillic letters (their primary subtag)
    private static readonly IReadOnlySet<string> GreekLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "el", "grc" };
    private static readonly IReadOnlySet<string> CyrillicLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ru", "uk", "be", "bg", "sr", "mk", "kk", "ky", "tg", "mn",
    };

    /// <summary>The font files the game draws its text in (the classic skin's), each built once.</summary>
    public static IReadOnlyList<string> Faces() =>
        [.. Skin.Classic.Fonts.Values.Select(f => f.File.ToUpperInvariant()).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>The primary subtag of a language tag (pt-BR: pt).</summary>
    public static string Primary(string language) => (language ?? "").Split('-', '_')[0];

    /// <summary>Whether <paramref name="language"/> is written in Chinese, Japanese or Korean letters (no pixel font is built for it).</summary>
    public static bool IsCjk(string language) => Primary(language).ToLowerInvariant() is "zh" or "ja" or "ko" or "yue";

    /// <summary>Whether <paramref name="language"/> is written in Greek or Cyrillic letters (drawn in HD: no pixel font is built for it).</summary>
    public static bool IsHdScript(string language) => GreekLanguages.Contains(Primary(language)) || CyrillicLanguages.Contains(Primary(language));

    /// <summary>Why no pixel font is built for <paramref name="language"/> (<see cref="CjkRefusal"/>, <see cref="HdScriptsRefusal"/>); null: one is.</summary>
    public static string? Refusal(string language) => IsCjk(language) ? CjkRefusal : IsHdScript(language) ? HdScriptsRefusal : null;

    /// <summary>
    /// Builds the pixel fonts (accented Latin) from the game's fonts in <paramref name="files"/> into the pack folder <paramref name="pack"/>; the letters of
    /// each font file. A font file the game folder lacks is passed over (said to <paramref name="report"/>).
    /// </summary>
    public static IReadOnlyList<(string Font, int Letters)> Make(IGameFiles files, string pack, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(report);
        var made = new List<(string Font, int Letters)>();
        var built = new Dictionary<string, IReadOnlyDictionary<char, PixelGlyph>>(StringComparer.OrdinalIgnoreCase);
        foreach (var face in Faces())
        {
            if (GameFontFace.Read(files, face, out var problem) is not { } font)
            {
                report($"{problem}: no letters built for it");
                continue;
            }
            var glyphs = PixelFontBuilder.Build(font);
            PixelFontFile.Write(pack, face, font.Height, glyphs);
            built[face] = glyphs;
            made.Add((face, glyphs.Count));
        }
        WriteCharts(files, pack, built);
        Declare(pack);
        return made;
    }

    // a pack.json naming its capabilities gets "pixel-fonts" among them (one without the list is read from its files: the folder is enough)
    private static void Declare(string pack)
    {
        var path = Path.Combine(pack, Packs.PackManifest.FileOf(Packs.PackKind.Language));
        if (!File.Exists(path) || JsonNode.Parse(File.ReadAllText(path)) is not JsonObject manifest || manifest["capabilities"] is not JsonArray list
            || list.Any(c => c?.GetValueKind() == JsonValueKind.String && c.GetValue<string>() == "pixel-fonts"))
        {
            return;
        }
        list.Add("pixel-fonts");
        File.WriteAllText(path, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n",
            new UTF8Encoding(false));
    }

    /// <summary>
    /// The command <c>--make-font-pack FOLDER [--scripts latin]</c>: the accented Latin letters, unless the pack's language (or <c>--scripts</c>) asks only
    /// for letters drawn in HD (Greek, Cyrillic, Chinese, Japanese, Korean: refused with a sentence); the exit code.
    /// </summary>
    public static int Run(string pack, IGameFiles files, string? scripts, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var read = Packs.Pack.Read(pack, ProductVersion.Text);
        if (read.Manifest is null && scripts is null)
        {
            // no language to build for: the pack's own problems say why (--scripts builds anyway)
            output.WriteLine($"{pack} is not a pack this version reads: " + string.Join("; ", read.Problems.Where(p => p.Refuses).Select(p => p.Text)));
            return Packs.PackCheck.Refused;
        }
        if ((scripts is null ? Refusal(read.Manifest?.Language ?? "") : Latin(scripts, output)) is { } why)
        {
            if (why.Length > 0)
            {
                output.WriteLine(why);
            }
            return Packs.PackCheck.Refused;
        }
        if (!Faces().Any(files.Exists))
        {
            output.WriteLine("No game fonts: give the game folder with --game DIR (or the settings' game folder).");
            return Packs.PackCheck.Refused;
        }
        var made = Make(files, pack, output.WriteLine);
        output.WriteLine($"Pixel fonts (accented Latin): {string.Join(", ", made.Select(m => $"{m.Font} {m.Letters} letters"))} in "
            + $"{Path.Combine(pack, PixelFontFile.Folder)}; charts in {Path.Combine(pack, Charts)}. They are made from your game's fonts; your pack may include them when you share it.");
        return Packs.PackCheck.Clean;
    }

    // a --scripts value (latin, greek, cyrillic, comma-separated): null when it asks for Latin (Greek or Cyrillic also named: their sentence said first);
    // else why nothing is built ("" when said already)
    private static string? Latin(string scripts, TextWriter output)
    {
        var names = scripts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(n => n.ToLowerInvariant()).ToList();
        if (names.FirstOrDefault(n => n is not ("latin" or "greek" or "cyrillic")) is { } unknown)
        {
            return $"--scripts: {unknown} is not latin, greek or cyrillic";
        }
        if (names.Any(n => n is "greek" or "cyrillic"))
        {
            output.WriteLine(HdScriptsRefusal);
            return names.Contains("latin") ? null : "";
        }
        return null;
    }

    // a chart of a face's letters, four times their pixels as the game draws them (in their palette's colours; a one-plane font's dark on parchment, its
    // outline lighter), 16 a row, a frame round each cell; the letters in order in a .txt beside it
    private static void WriteCharts(IGameFiles files, string pack, IReadOnlyDictionary<string, IReadOnlyDictionary<char, PixelGlyph>> built)
    {
        var assets = new InterfaceAssets(files) { AddedGlyphs = built };
        var folder = Path.Combine(pack, Charts.TrimEnd('/'));
        Directory.CreateDirectory(folder);
        foreach (var source in Skin.Classic.Fonts.Values.DistinctBy(f => f.File.ToUpperInvariant()))
        {
            if (!built.TryGetValue(source.File, out var letters) || letters.Count == 0
                || assets.Font(source.File, source.Palette.Length > 0 ? source.Palette : null) is not { } font)
            {
                continue;
            }
            var codes = letters.Keys.Order().ToList();
            var name = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(source.File).ToUpperInvariant()}-latin");
            File.WriteAllBytes(name + ".png", GlyphChart.Draw(font, codes));
            File.WriteAllText(name + ".txt", string.Join('\n', codes.Chunk(GlyphChart.PerRow).Select(r => string.Join(' ', r))) + "\n", new UTF8Encoding(false));
        }
    }
}

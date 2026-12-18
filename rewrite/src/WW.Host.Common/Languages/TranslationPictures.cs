using System.Text.RegularExpressions;
using WW.Host.Common.Ui;
using WW.Runner.Assets;
using WW.Runner.Mods;

namespace WW.Host.Common.Languages;

/// <summary>
/// A keyboard-coded translation's own pictures (rewrite/packaging/the project's design notes): every file of the translation's folder that the game
/// also has, of a picture's ending, and whose bytes differ from the game's. A bitmap of 24 bits a pixel (the interface's pictures: the options book's title, its
/// tabs, the buttons) is read as the interface loads it and becomes the pack's <c>textures/NAME.png</c> under the game's picture name: its pixels as the
/// translation drew them, see-through where the game's masked load of that file makes them (the classic skin's mask colour for it). Any other changed picture
/// (an 8-bit bitmap coloured by a palette elsewhere, a tile, a sprite) is not placed and is named with why; so is every other changed file of the game's that
/// is neither a text the converter reads nor a font.
/// </summary>
// new: not in the original
public static class TranslationPictures
{
    // the endings of the game's pictures (a mod's or a pack's picture of a file replaces one of these: ModAssetChecks)
    private static IEnumerable<string> PictureEndings => [".bmp", ".mip", ".m2k", ".alf"];

    /// <summary>A picture placed in the pack: its name (<c>config/cfg_gfx</c>), the translation's file and its PNG.</summary>
    /// <param name="Name">The game's picture name the PNG replaces.</param>
    /// <param name="File">The translation's file, from its folder's top.</param>
    /// <param name="Png">The PNG written as <c>textures/NAME.png</c>.</param>
    // new: not in the original; the converter's result
    public sealed record Placed(string Name, string File, byte[] Png);

    /// <summary>What the converter found of the translation's pictures.</summary>
    /// <param name="Pictures">The pictures placed in the pack, by name.</param>
    /// <param name="NotPlaced">Changed pictures it could not place, each with why.</param>
    /// <param name="Same">How many of the translation's pictures are the game's own bytes (skipped).</param>
    /// <param name="OtherChanged">Other changed files of the game's (not texts, fonts or pictures): the pack does not carry them.</param>
    // new: not in the original; the converter's result
    public sealed record Found(IReadOnlyList<Placed> Pictures, IReadOnlyList<(string File, string Why)> NotPlaced, int Same, IReadOnlyList<string> OtherChanged)
    {
        /// <summary>The line of the console's summary and the note.</summary>
        public string Summary => $"Pictures: {Pictures.Count} placed in the pack (textures/), {Same} the same as the game's (skipped), "
            + $"{NotPlaced.Count} changed but not placed" + (NotPlaced.Count == 0 ? "" : $" ({string.Join(", ", NotPlaced.Take(5).Select(n => n.File))})") + ".";
    }

    /// <summary>
    /// The pictures of the translation in <paramref name="folder"/> against the game in <paramref name="game"/>; <paramref name="textFiles"/> names the files the
    /// texts were read from (left out of <see cref="Found.OtherChanged"/>, as are the fonts and their colour tables).
    /// </summary>
    public static Found Read(string folder, IGameFiles game, Func<string, bool> textFiles)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(textFiles);
        var masks = Masks();
        var (placed, notPlaced, other, same) = (new List<Placed>(), new List<(string, string)>(), new List<string>(), 0);
        foreach (var full in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
        {
            var file = Path.GetRelativePath(folder, full).Replace('\\', '/');
            if (!game.Exists(file))
            {
                continue;
            }
            var picture = PictureEndings.Any(e => file.EndsWith(e, StringComparison.OrdinalIgnoreCase));
            if (!picture && (textFiles(file) || IsFont(file)))
            {
                continue;
            }
            if (!picture)
            {
                if (Differs(full, game, file))
                {
                    other.Add(file);
                }
                continue;
            }
            var bytes = File.ReadAllBytes(full);
            if (bytes.AsSpan().SequenceEqual(game.Read(file)))
            {
                same++;
                continue;
            }
            var mask = masks.FirstOrDefault(m => m.File.IsMatch(file)).Mask;
            if (InterfaceAssets.TrueColourPicture(bytes, file, mask) is not { } image)
            {
                notPlaced.Add((file, "not a 24-bit bitmap (the interface's pictures are): its colours come from a palette elsewhere, or it is a tile or a sprite"));
                continue;
            }
            placed.Add(new Placed(ModShelf.PictureNameOfFile(file), file, PngWriter.EncodeRgba(image.Width, image.Height, image.Rgba.ToArray())));
        }
        return new Found(placed, notPlaced, same, other);
    }

    /// <summary>
    /// The game's own picture <paramref name="file"/> (<c>config/cfg_gfx.bmp</c>) as a pack's <c>textures/NAME.png</c> to start a translated picture from: its
    /// pixels as the interface loads them, see-through where the classic skin's masked load makes them; null when the game has no such 24-bit bitmap.
    /// </summary>
    public static byte[]? GamePng(IGameFiles game, string file)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (!game.Exists(file))
        {
            return null;
        }
        var mask = Masks().FirstOrDefault(m => m.File.IsMatch(file)).Mask;
        return InterfaceAssets.TrueColourPicture(game.Read(file), file, mask) is { } image ? PngWriter.EncodeRgba(image.Width, image.Height, image.Rgba.ToArray()) : null;
    }

    // whether a file's bytes differ from the game's of its path (another length, else read)
    private static bool Differs(string full, IGameFiles game, string file)
    {
        using (var stream = game.Open(file))
        {
            if (stream.Length != new FileInfo(full).Length)
            {
                return true;
            }
        }
        return !File.ReadAllBytes(full).AsSpan().SequenceEqual(game.Read(file));
    }

    // a game font or its colour table (D6FNTnn.FNT, D6FNTnn.P16): read for the letters only, the pack's text is drawn in HD
    private static bool IsFont(string file) =>
        Path.GetFileName(file).StartsWith("d6fnt", StringComparison.OrdinalIgnoreCase)
        && (file.EndsWith(".fnt", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".p16", StringComparison.OrdinalIgnoreCase));

    // the classic skin's masked loads: each picture file (a numbered one's pattern) with the colour its load makes see-through
    private static List<(Regex File, int? Mask)> Masks() =>
        [.. Skin.Classic.Pictures.Values.Where(p => p.File.Length > 0 && !p.Pointer && !p.Movie && p.MaskColour is not null)
            .Select(p => (new Regex("^" + Regex.Replace(Regex.Escape(p.File.Replace('\\', '/')), @"\\\{[^}]*}", @"\d+") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), p.MaskColour))];
}

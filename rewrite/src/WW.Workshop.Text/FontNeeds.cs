using WW.Host.Common.Languages.PixelFonts;
using WW.Runner.Assets;

namespace WW.Workshop.Text;

/// <summary>
/// What a pack's language needs of the fonts (the Workshop's <b>Font pack…</b> and the new pack's "Build a matching font"): the accented Latin letters of the
/// language the game's fonts lack (they hold the 128 codes of ASCII and no more), and the pack's pixel fonts built from the player's own game fonts
/// (<see cref="PixelFontPack"/>). A language in other letters (Greek, Cyrillic, Chinese, Japanese, Korean) is drawn in HD: <see cref="PixelFontPack.Refusal"/>.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.FontNeeds (the same author's, GPL-3.0; rewrite/PROVENANCE.md), for this game's 128-glyph fonts
public static class FontNeeds
{
    // letters each language uses beyond English (a sample, enough to tell whether the game's fonts can write it); Darklands Restoration's table
    private static readonly IReadOnlyDictionary<string, string> Letters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["fr"] = "àâæçéèêëîïôœùûüÿÀÂÇÉÈÊÎÔŒÙÛ",
        ["es"] = "áéíóúñüÁÉÍÓÚÑ¿¡",
        ["pt"] = "àáâãçéêíóôõúÀÁÂÃÇÉÊÍÓÔÕÚ",
        ["it"] = "àèéìòùÀÈÉÌÒÙ",
        ["de"] = "äöüßÄÖÜ",
        ["nl"] = "éëïöü",
        ["pl"] = "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ",
        ["cs"] = "áčďéěíňóřšťúůýžÁČĎÉĚÍŇÓŘŠŤÚŮÝŽ",
        ["sk"] = "áäčďéíĺľňóôŕšťúýžÁČĎÉÍĽŇÓŠŤÚÝŽ",
        ["hu"] = "áéíóöőúüűÁÉÍÓÖŐÚÜŰ",
        ["ro"] = "ăâîșțĂÂÎȘȚ",
        ["hr"] = "čćđšžČĆĐŠŽ",
        ["sl"] = "čšžČŠŽ",
        ["sv"] = "åäöÅÄÖ",
        ["da"] = "æøåÆØÅ",
        ["no"] = "æøåÆØÅ",
        ["nb"] = "æøåÆØÅ",
        ["fi"] = "äöÄÖ",
        ["is"] = "áðéíóúýþæöÁÐÉÍÓÚÝÞÆÖ",
        ["tr"] = "çğıöşüÇĞİÖŞÜ",
        ["ca"] = "àçèéíïòóúüÀÇÈÉÍÏÒÓÚÜ",
    };

    /// <summary>
    /// The accented Latin letters of <paramref name="language"/> the game's fonts lack (a sample; "" for English, and for a language this table does not know).
    /// Greek, Cyrillic, Chinese, Japanese and Korean: "" (drawn in HD, no pixel font is built for them: <see cref="PixelFontPack.Refusal"/>).
    /// </summary>
    public static string LackedByTheGame(string language) => Letters.GetValueOrDefault(PixelFontPack.Primary(language), "");

    /// <summary>Whether the pack at <paramref name="folder"/> has pixel fonts of its own.</summary>
    public static bool HasPixelFonts(string folder) => Directory.Exists(Path.Combine(folder, PixelFontFile.Folder.TrimEnd('/')));

    /// <summary>
    /// Builds the pack's pixel fonts for <paramref name="language"/> from the player's fonts in <paramref name="game"/> into the pack at <paramref name="folder"/>;
    /// a line saying what was built (or what kept it from being built).
    /// </summary>
    public static string Build(IGameFiles game, string folder, string language)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (PixelFontPack.Refusal(language) is { } refused)
        {
            return refused;
        }
        if (!PixelFontPack.Faces().Any(game.Exists))
        {
            return "No game fonts: choose the game folder (… › Game folder) and build again.";
        }
        var passed = new List<string>();
        var made = PixelFontPack.Make(game, folder, passed.Add);
        return $"Built {made.Sum(m => m.Letters):N0} letters in {made.Count} of the game's fonts into {Path.Combine(folder, PixelFontFile.Folder)}."
            + (passed.Count > 0 ? " " + string.Join(" ", passed) : "");
    }

    /// <summary>The glyph charts the build wrote (one a face), for showing them.</summary>
    public static IReadOnlyList<string> Charts(string folder)
    {
        var charts = Path.Combine(folder, PixelFontPack.Charts.TrimEnd('/'));
        return Directory.Exists(charts) ? [.. Directory.GetFiles(charts, "*.png").Order(StringComparer.Ordinal)] : [];
    }
}

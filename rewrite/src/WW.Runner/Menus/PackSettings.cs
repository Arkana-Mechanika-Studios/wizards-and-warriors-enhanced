namespace WW.Runner.Menus;

/// <summary>
/// The packs the player chose (<c>packs</c> in the settings file): the language pack, by id (empty: the English; not saved with a
/// game), and the mods new games play, by id (a game keeps its own mods in its save, as it keeps its rules).
/// </summary>
// new: no original counterpart
public sealed record PackSettings
{
    private const int MostIdLength = 64;

    /// <summary>The language pack's id (empty: the English).</summary>
    public string Language { get; init; } = "";

    /// <summary>The ids of the mods new games play, in order (empty: none).</summary>
    public IReadOnlyList<string> Mods { get; init; } = [];

    /// <summary>The language pack's subtitles over the movies, where it has them (on by default).</summary>
    public bool Subtitles { get; init; } = true;

    /// <summary>Whether a text is a pack's id: 1 to 64 of a-z, 0-9, '.', '_' and '-', starting with a letter or a digit.</summary>
    public static bool IsId(string text) =>
        text.Length is > 0 and <= MostIdLength && (char.IsAsciiLetterLower(text[0]) || char.IsAsciiDigit(text[0]))
        && text.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');

    internal PackSettings Validated(List<string> problems)
    {
        var language = Language ?? "";
        if (language.Length > 0 && !IsId(language))
        {
            language = GameSettings.Replaced(problems, $"language pack '{Language}' is not a pack's id: the English is used", "");
        }
        var mods = (Mods ?? []).Where(m => m is not null && IsId(m)).Distinct().ToList();
        if (mods.Count != (Mods?.Count ?? 0))
        {
            problems.Add($"mods {string.Join(", ", (Mods ?? []).Select(m => $"'{m}'"))}: what is not a mod's id, or named twice, is left out");
        }
        return new PackSettings { Language = language, Mods = mods, Subtitles = Subtitles };
    }
}

using WW.Core.Screens;

namespace WW.Host.Common.Languages;

/// <summary>
/// Where the screens draw what the player typed: a member's name, a map note, the talk's input
/// line, a typed line in a request. A language pack never translates them, whatever key's English they match in any case: the drawing shows them as
/// typed, and the members' names are kept as typed inside other lines too (<see cref="WW.Localization.TextOverlay.PlayerWord"/>).
/// </summary>
// new: not in the original, which draws its English bytes; the values' names are ScreenValues', InnValues', GraveyardValues', JournalValues', MapValues' and WorldValues'
internal static class PlayerTexts
{
    /// <summary>Whether the value <paramref name="name"/> holds a member's name (the journal's, a save's party, the inn's roster, a grave, a temple's patient).</summary>
    public static bool IsName(string name) =>
        name == "journal.name" || name.StartsWith("save.roster.name.", StringComparison.Ordinal)
        || (name.StartsWith("Roster@", StringComparison.Ordinal) && name.EndsWith(".name", StringComparison.Ordinal))
        || (name.StartsWith("Grave@", StringComparison.Ordinal) && name.Contains(".name", StringComparison.Ordinal))
        || (name.StartsWith("Patient@", StringComparison.Ordinal) && name.EndsWith(".name", StringComparison.Ordinal));

    /// <summary>Whether the value <paramref name="name"/> holds what the player typed: a member's name, a map note's line, the talk's input line.</summary>
    public static bool IsTyped(string name) =>
        IsName(name) || name.StartsWith("map.note.", StringComparison.Ordinal) || name == Runner.Screens.WorldValues.TalkInput;

    /// <summary>Whether the element of <paramref name="screen"/> is a request's typed line (a member's name, a save's description, a note being typed).</summary>
    public static bool IsTyped(string screen, string command, int argument) =>
        screen == nameof(HostApi.ScreenKind.Request) && command == "Text" && argument is ClassicRequestLayout.InputLine or ClassicRequestLayout.InputLineSmall;
}

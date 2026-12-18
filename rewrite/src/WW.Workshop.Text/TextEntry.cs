using System.Text.RegularExpressions;
using WW.Localization;

namespace WW.Workshop.Text;

/// <summary>The state of a text in a pack: not translated yet, translated, or translated with a problem the check found.</summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextState (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
public enum TextState
{
    /// <summary>The pack has no words for it: the English is shown.</summary>
    Untranslated,

    /// <summary>The pack has words for it, or it needs none (<see cref="TextEntry.NothingToTranslate"/>).</summary>
    Translated,

    /// <summary>The pack has words for it, with an error or a warning of the check.</summary>
    Problem,
}

/// <summary>
/// One text of the template, as the translator's template writes it (<see cref="TranslatorTemplate"/>): its key, its Fluent id, its file, its English as a
/// Fluent value, the comment over it (key, box, arguments), its box (null: no screen of the tour measured it) and the English in the game's own form.
/// </summary>
/// <param name="Key">The program's key (<c>str:1100</c>, <c>npc:5/3</c>, <c>ww:settings.row.windowSize.name</c>).</param>
/// <param name="Id">Its Fluent id (<see cref="KeyMangling.ToFluentId"/>).</param>
/// <param name="File">Its file from the pack's language folder (<see cref="TranslatorTemplate.FileOf"/>).</param>
/// <param name="Value">The English as a Fluent value (<see cref="GameTextFormat.ToFluent"/>).</param>
/// <param name="Comment">The template's comment (<see cref="TranslatorTemplate.Comment"/>).</param>
/// <param name="Box">Its box, or null.</param>
/// <param name="Original">The English as the game's files hold it (<c>%s</c>, <c>@</c>, <c>]</c>).</param>
// new: Darklands Restoration's TranslatorTemplate.Message, as this program's template writes a text
public sealed record TemplateText(string Key, string Id, string File, string Value, string Comment, TextBox? Box, string Original)
{
    /// <summary>The text's arguments in the original's order (<c>$arg0</c>: a text, a number ...).</summary>
    public IReadOnlyList<GameTextArgument> Arguments => GameTextFormat.Arguments(Key, Original);

    /// <summary>The template text of a key and its English, with its box.</summary>
    public static TemplateText Of(string key, string english, TextBox? box) =>
        new(key, KeyMangling.ToFluentId(key), TranslatorTemplate.FileOf(key), GameTextFormat.ToFluent(key, english), TranslatorTemplate.Comment(key, english, box,
            WW.Host.Common.Languages.LanguageTools.Note(key)), box, english);
}

/// <summary>One text of the game to translate: the template's text (its key, English, comment, box) and the pack's words for it.</summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextEntry, fitted to this program's keys
public sealed partial class TextEntry(TemplateText template)
{
    /// <summary>The template's text.</summary>
    public TemplateText Template => template;

    /// <summary>The Fluent id.</summary>
    public string Id => template.Id;

    /// <summary>The program's key.</summary>
    public string Key => template.Key;

    /// <summary>The English as the template writes it (Fluent value: placeables, tags).</summary>
    public string English => template.Value;

    /// <summary>The pack's value as written in its file (null: not translated).</summary>
    public string? Translation { get; internal set; }

    /// <summary>
    /// The version of the program that added this text, or first showed it (a game's text a new screen reads), when it is newer than the pack (its
    /// <c>pack.json</c> "base": <see cref="TextProject.Base"/>); null when the pack is as new as the text (<see cref="WW.Host.Common.Languages.TextHistory"/>).
    /// </summary>
    public string? NewIn { get; internal set; }

    /// <summary>Whether the text is new since the pack was made (<see cref="NewIn"/>).</summary>
    public bool IsNew => NewIn is not null;

    /// <summary>The check's findings for this text (after <see cref="TextProject.Check"/>).</summary>
    public IReadOnlyList<LanguageCheck.Finding> Problems { get; internal set; } = [];

    /// <summary>
    /// The English has no words to translate: only arguments, breaks, spaces, digits or signs (<c>{ $arg0 }{ $arg1 }</c>), the same in every language
    /// (<see cref="GameTextFormat.HasWords"/>). It is done without a translation: the game draws the English.
    /// </summary>
    public bool NothingToTranslate => !GameTextFormat.HasWords(Key, template.Original);

    /// <summary>Whether the text is done: the pack has words for it, or it needs none (<see cref="NothingToTranslate"/>).</summary>
    public bool Done => Translation is not null || NothingToTranslate;

    /// <summary>Whether the text is done (<see cref="Done"/>), and with a problem.</summary>
    public TextState State => !Done ? TextState.Untranslated : Problems.Count > 0 ? TextState.Problem : TextState.Translated;

    /// <summary>
    /// The pack gives this text word for word as the English (spaces and line breaks aside): most likely left in English. A text with no words of its own
    /// (a number, an argument, punctuation) is the same in every language and never counts.
    /// </summary>
    public bool SameAsEnglish => IsSameAsEnglish(English, Translation);

    /// <summary>Where the text is shown: its box's screens, or "not seen" when no screen of the tour drew it.</summary>
    public IReadOnlyList<string> Screens => template.Box is { Screens.Count: > 0 } box ? box.Screens : [TextProject.NotSeen];

    /// <summary>Whether <paramref name="translation"/> (null: none) is <paramref name="english"/> word for word (<see cref="SameAsEnglish"/>).</summary>
    public static bool IsSameAsEnglish(string english, string? translation)
    {
        ArgumentNullException.ThrowIfNull(english);
        return translation is not null && HasWords(english) && Collapsed(translation) == Collapsed(english);
    }

    [GeneratedRegex(@"\{[^{}]*\}|<[^<>]*>")]
    private static partial Regex Codes();

    // the text with every run of spaces and line breaks as one space, trimmed
    private static string Collapsed(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // whether the text has a letter of its own: outside its placeables ({ $arg0 }) and its tags (<br>)
    private static bool HasWords(string text) => Codes().Replace(text, "").Any(char.IsLetter);
}

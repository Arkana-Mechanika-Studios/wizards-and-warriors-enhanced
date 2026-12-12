using System.Text;
using System.Text.RegularExpressions;
using WW.Host.Common.Languages;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Workshop.Text;

/// <summary>
/// The editor's live preview: a text (the English or the words being typed) drawn as the game draws it, in the font of its box from the player's own
/// game files (<see cref="LanguagePreview"/>, the program's own text drawing), its arguments filled with samples, its breaks kept; how wide it is against
/// its box's room. HD when asked, and where the text holds letters the fonts lack (as the game does: past the game's fonts with no pixel fonts of the pack's,
/// a line holding a letter its pixel fonts lack).
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextPreview (the same author's, GPL-3.0; rewrite/PROVENANCE.md), drawn by this program's SkinWriter
public sealed partial class TextPreview(IGameFiles game, string? pack = null)
{
    /// <summary>A text argument's sample in the preview.</summary>
    public const string TextSample = "Name";

    /// <summary>A number argument's sample.</summary>
    public const string NumberSample = "99";

    private readonly LanguagePreview _preview = new(game, pack);

    [GeneratedRegex(@"^\{\s*""((?:[^""\\]|\\.)*)""\s*\}$")]
    private static partial Regex Literal();

    [GeneratedRegex(@"^\{\s*\$([A-Za-z][A-Za-z0-9_-]*)\s*\}$")]
    private static partial Regex Argument();

    [GeneratedRegex(@"^\{\s*-([A-Za-z][A-Za-z0-9_-]*)\s*\}$")]
    private static partial Regex Term();

    [GeneratedRegex(@"\*\[[^\]]*\]\s*([^\n}]*)")]
    private static partial Regex DefaultVariant();

    /// <summary>Draws <paramref name="value"/> (a Fluent value; null: the English) of <paramref name="entry"/>, the pack's <paramref name="variables"/> filled in.</summary>
    public PreviewPicture Draw(TextEntry entry, string? value, bool hd, IReadOnlyList<PackVariable>? variables = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var text = GameText(value ?? entry.English, entry.Template, variables ?? []);
        var box = entry.Template.Box;
        var windowed = box?.Windowed ?? GameTextFormat.Group(entry.Key) is "msg" or "talk" or "npc" or "gm";
        return _preview.Draw(text, box?.Font ?? "", hd, windowed, box?.Room ?? 0);
    }

    /// <summary>
    /// A Fluent value as the game would show it: its attributes (<c>.typed</c>) left out, its lines joined, each argument a sample (the box's own when it
    /// measured one), a literal its text, a pack variable its value, a choice its default words, <c>&lt;br&gt;</c> and <c>&lt;page&gt;</c> the game's codes.
    /// </summary>
    public static string GameText(string value, TemplateText template, IReadOnlyList<PackVariable> variables)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(template);
        var lines = value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Where(l => !l.TrimStart().StartsWith('.')).Select(l => l.Trim());
        var arguments = template.Arguments.ToDictionary(a => a.Name, StringComparer.Ordinal);
        var text = new StringBuilder();
        foreach (var token in TextTokens.Split(string.Join(' ', lines.Where(l => l.Length > 0))))
        {
            text.Append(token.Kind switch
            {
                TokenKind.Words or TokenKind.Tag => token.Text,
                _ when Literal().Match(token.Text) is { Success: true } m => Regex.Unescape(m.Groups[1].Value),
                _ when Argument().Match(token.Text) is { Success: true } m => template.Box?.Arguments?.GetValueOrDefault(m.Groups[1].Value)
                    ?? (arguments.TryGetValue(m.Groups[1].Value, out var a) && !a.IsText && a.Code != "$" ? NumberSample : TextSample),
                _ when Term().Match(token.Text) is { Success: true } m => variables.FirstOrDefault(v => v.Name == m.Groups[1].Value)?.Value.Trim() ?? token.Text,
                _ when DefaultVariant().Match(token.Text) is { Success: true } m => m.Groups[1].Value.Trim(),
                _ => token.Text,
            });
        }
        return GameTextFormat.FromFluent(text.ToString());
    }
}

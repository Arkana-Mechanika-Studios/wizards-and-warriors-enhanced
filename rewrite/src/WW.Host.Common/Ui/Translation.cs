using System.Text.Json;
using WW.Runner.Menus;

namespace WW.Host.Common.Ui;

/// <summary>
/// The player's translation of this program's own words in the game's window, read from <c>translation.json</c> beside the settings file: the tooltips'
/// names (its <c>"tooltips"</c> section, as <see cref="Skin.NameTable"/>) and the menus' and settings' words (its other sections, <see cref="MenuTexts"/>).
/// Only what is drawn changes: the settings file, saves and replays keep the English names and the file's values.
/// </summary>
/// <param name="Tooltips">The tooltips' names by screen, then key (empty: the skin's own).</param>
/// <param name="Texts">The menus' and settings' words.</param>
// new: a translation of our own texts (they are not the game's: those come from the game's files)
internal sealed record Translation(IReadOnlyDictionary<string, Dictionary<string, string>> Tooltips, MenuTexts Texts)
{
    /// <summary>The translation file's name, beside the settings file (beside the program).</summary>
    public const string FileName = "translation.json";

    /// <summary>The section of the tooltips' names (screen, then key); every other section holds keys of <see cref="MenuTexts"/> under its name.</summary>
    public const string TooltipsSection = "tooltips";

    /// <summary>No translation: the English.</summary>
    public static Translation None { get; } = new(new Dictionary<string, Dictionary<string, string>>(), MenuTexts.English);

    /// <summary>
    /// The translation in <paramref name="path"/>; no file: <see cref="None"/>. A key the program does not know is named in <paramref name="report"/> and
    /// ignored (the tooltips' when a skin takes them); a file that cannot be read is named there and the English is used.
    /// </summary>
    public static Translation Read(string path, Action<string> report)
    {
        if (!File.Exists(path))
        {
            return None;
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("the file is not a JSON object");
            }
            var tooltips = document.RootElement.TryGetProperty(TooltipsSection, out var names) ? Skin.ParseNames(names.GetRawText())
                : new Dictionary<string, Dictionary<string, string>>();
            return new Translation(tooltips, MenuTexts.Translated(SectionTexts(document.RootElement, path, report), path, report));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            report($"texts: {path} is not readable ({e.Message}); the English texts are used");
            return None;
        }
    }

    // the texts of every section but the tooltips', by full key (section.key); a section that is not an object, or a value that is not a text, is reported
    private static List<KeyValuePair<string, string>> SectionTexts(JsonElement root, string path, Action<string> report)
    {
        var texts = new List<KeyValuePair<string, string>>();
        foreach (var section in root.EnumerateObject().Where(s => s.Name != TooltipsSection))
        {
            if (section.Value.ValueKind != JsonValueKind.Object)
            {
                report($"texts: {path}: \"{section.Name}\" is not a section of keys; it is ignored");
                continue;
            }
            foreach (var entry in section.Value.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String)
                {
                    texts.Add(new($"{section.Name}.{entry.Name}", entry.Value.GetString()!));
                }
                else
                {
                    report($"texts: {path}: \"{section.Name}.{entry.Name}\" is not a text; it is ignored");
                }
            }
        }
        return texts;
    }
}

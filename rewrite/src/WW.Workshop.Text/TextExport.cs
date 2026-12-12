using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WW.Localization;

namespace WW.Workshop.Text;

/// <summary>
/// One text as a whole-file export gives it (to a CAT tool, a spreadsheet or an AI chat): its key, where the game shows it, the English, the translation
/// so far, the room it has, what must stay (its arguments and breaks), the glossary terms its English holds, and the template's note.
/// </summary>
/// <param name="Key">The program's key (<c>str:1100</c>).</param>
/// <param name="Where">Where the game shows it.</param>
/// <param name="English">The English (Fluent value).</param>
/// <param name="Translation">The translation so far, or null.</param>
/// <param name="Room">Its box in words ("110 px (English 63 px)"), or "".</param>
/// <param name="Keep">What must stay: its arguments and its breaks.</param>
/// <param name="Terms">The glossary's terms its English holds.</param>
/// <param name="Note">The template's note (its arguments described).</param>
// new: Darklands Restoration's Darklands.Workshop.Text.ExportItem (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
public sealed record ExportItem(string Key, string Where, string English, string? Translation, string Room, IReadOnlyList<string> Keep,
    IReadOnlyList<GlossaryTerm> Terms, string Note);

/// <summary>
/// The Workshop's whole-file export: a selection of a project's texts as JSON or CSV (and XLIFF, <see cref="TextXliff"/>), each with its context, and an
/// instruction header so a file pasted into an AI chat gives a usable answer ("Copy for AI"). Nothing is sent anywhere.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextExport, without its card rows (this game has none)
public static class TextExport
{
    /// <summary>The style line when the pack says none (pack.json "style", the Workshop's "Notes for translators and AI").</summary>
    public const string DefaultStyle = "A fantasy role-playing game of 1993 in a land of wizards and warriors; address the party as \"you\" (second person).";

    /// <summary>The CSV columns, in order.</summary>
    public static IReadOnlyList<string> CsvColumns { get; } = ["key", "where", "english", "translation", "room", "keep", "glossary", "note"];

    private static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The instruction header of a file of <paramref name="project"/>'s texts.</summary>
    public static IReadOnlyList<string> Instructions(TextProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var language = Languages.Of(project.Language) is { } known ? $"{known.English} ({project.Language})" : project.Language;
        var style = project.Style is { Length: > 0 } own ? own : DefaultStyle;
        return
        [
            $"Wizards & Warriors translation, English → {language}. Translate the \"english\" of each text into \"translation\".",
            "Keep every {…} placeholder and every <br> and <page> as they are (you may move them in the sentence), and as many ~ marks as the English has.",
            "Stay within \"room\". Use the glossary's terms. Leave \"key\" unchanged.",
            .. style.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0),
        ];
    }

    /// <summary>The export items of <paramref name="entries"/>.</summary>
    public static IReadOnlyList<ExportItem> Items(TextProject project, IEnumerable<TextEntry> entries, Glossary glossary)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(glossary);
        var groups = new TextGroups(project);
        return [.. entries.Select(e => new ExportItem(e.Key, groups.Where(e), e.English, e.Translation, Room(e), Keep(e), glossary.In(e.English), Note(e)))];
    }

    // what must stay: the English's arguments and breaks
    private static IReadOnlyList<string> Keep(TextEntry entry) =>
        [.. TextTokens.Split(entry.English).Where(t => t.Kind != TokenKind.Words && !t.Text.StartsWith("{\"", StringComparison.Ordinal)).Select(t => t.Text)
            .Distinct(StringComparer.Ordinal)];

    // the template's note without its key and its box: what each argument is
    private static string Note(TextEntry entry) =>
        string.Join("; ", entry.Template.Arguments.Select(a => a.Describe()));

    private static string Room(TextEntry entry) => entry.Template.Box switch
    {
        { Windowed: true } box => $"{box.Room} px a line, wrapped in its window",
        { } box => $"{box.Room} px (English {box.English} px)",
        _ => "",
    };

    /// <summary>The items as JSON: the header (instructions, languages, the Workshop), then one object a text.</summary>
    public static string Json(TextProject project, IReadOnlyList<ExportItem> items)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(items);
        var texts = new JsonArray();
        foreach (var item in items)
        {
            var text = new JsonObject
            {
                ["key"] = item.Key,
                ["where"] = item.Where,
                ["english"] = item.English,
                ["translation"] = item.Translation ?? "",
                ["room"] = item.Room,
            };
            if (item.Keep.Count > 0)
            {
                text["keep"] = new JsonArray([.. item.Keep.Select(k => JsonValue.Create(k))]);
            }
            if (item.Terms.Count > 0)
            {
                text["glossary"] = new JsonArray([.. item.Terms.Select(t => new JsonObject { ["term"] = t.Term, ["translation"] = t.Translation })]);
            }
            if (item.Note.Length > 0)
            {
                text["note"] = item.Note;
            }
            texts.Add(text);
        }
        var root = new JsonObject
        {
            ["instructions"] = new JsonArray([.. Instructions(project).Select(l => JsonValue.Create(l))]),
            ["source"] = "en",
            ["target"] = project.Language,
            [WorkshopVersion.ManifestField] = WorkshopVersion.Current,
            ["texts"] = texts,
        };
        return root.ToJsonString(Written) + "\n";
    }

    /// <summary>The items as CSV (UTF-8, RFC 4180 quoting): the header as # lines, the columns' names, then one row a text.</summary>
    public static string Csv(TextProject project, IReadOnlyList<ExportItem> items)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(items);
        var csv = new StringBuilder();
        csv.Append("# written by ").Append(WorkshopVersion.Label).Append("\r\n");
        foreach (var line in Instructions(project))
        {
            csv.Append("# ").Append(line).Append("\r\n");
        }
        csv.Append(string.Join(",", CsvColumns)).Append("\r\n");
        foreach (var item in items)
        {
            string[] cells =
            [
                item.Key, item.Where, item.English, item.Translation ?? "", item.Room, string.Join("; ", item.Keep),
                string.Join("; ", item.Terms.Select(t => $"{t.Term} = {t.Translation}")), item.Note,
            ];
            csv.Append(string.Join(",", cells.Select(Quote))).Append("\r\n");
        }
        return csv.ToString();
    }

    /// <summary>
    /// "Copy for AI": the texts as JSON with a request before it, for a chat: translate, and answer with the same JSON, the translations filled in. The
    /// answer pasted back is read by <see cref="TextImport.Read"/> (its fenced JSON block).
    /// </summary>
    public static string ForAi(TextProject project, IReadOnlyList<ExportItem> items) =>
        "Please translate these texts of the game Wizards & Warriors. Follow the instructions in the JSON. Answer with the same JSON in one ```json block, "
        + "each \"translation\" filled in.\n\n```json\n" + Json(project, items) + "```\n";

    private static string Quote(string cell) =>
        cell.IndexOfAny([',', '"', '\n', '\r']) < 0 && !cell.StartsWith('#') ? cell : "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

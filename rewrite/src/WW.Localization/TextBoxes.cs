using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Localization;

/// <summary>
/// The box of one keyed text, as the screens drew it on the screen tour's stops: the widest the English was drawn (in the original's fonts, the 640 x 480
/// screen's pixels), the least room it had (a message window's width when <see cref="Windowed"/>: its lines wrap there), the skin's font key it was drawn
/// in, and the arguments of its widest drawing by their Fluent names (to measure a translation the same way).
/// </summary>
// new: from the Darklands Restoration's Darklands.Localization (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this game
public sealed record TextBox(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("english")] int English,
    [property: JsonPropertyName("room")] int Room,
    [property: JsonPropertyName("windowed")] bool Windowed,
    [property: JsonPropertyName("font")] string Font,
    [property: JsonPropertyName("args")] IReadOnlyDictionary<string, string>? Arguments)
{
    /// <summary>The screens the text was drawn on (the translators' editor groups by them; empty: not recorded).</summary>
    [JsonPropertyName("screens")]
    public IReadOnlyList<string> Screens { get; init; } = [];

    /// <summary>Where the text was first drawn, in the 640 x 480 screen's pixels (null: not recorded).</summary>
    [JsonPropertyName("x")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? X { get; init; }

    /// <summary>The row the text was first drawn at (null: not recorded).</summary>
    [JsonPropertyName("y")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Y { get; init; }
}

/// <summary>
/// The boxes file (<c>boxes.json</c>, shipped with the program and beside a translator's template): keys and numbers, never the game's words (each
/// argument stripped to filler of its length). Made by the screen tour's stops drawn with every text recognised (a developer's run,
/// <c>WW_WRITE_TEXT_BOXES</c>) and merged: the widest English, the least room.
/// </summary>
// new: from the Darklands Restoration's Darklands.Localization (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this game
public static class TextBoxes
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>The version of the program whose screens the boxes were measured on (the file's "base").</summary>
    public const string Base = "1.1";

    // new: the boxes file's shape (Darklands Restoration's)
    private sealed record File(
        [property: JsonPropertyName("base")] string Base,
        [property: JsonPropertyName("boxes")] IReadOnlyList<TextBox> Boxes);

    /// <summary>The boxes of <paramref name="boxes"/> merged by key: the widest English (with its arguments), the least room (and its kind), the first font.</summary>
    public static IReadOnlyList<TextBox> Merge(IEnumerable<TextBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        var byKey = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        foreach (var b in boxes)
        {
            if (!byKey.TryGetValue(b.Key, out var was))
            {
                byKey[b.Key] = b;
                continue;
            }
            var wider = b.English > was.English;
            var tighter = b.Room < was.Room;
            byKey[b.Key] = was with
            {
                Screens = [.. was.Screens.Union(b.Screens, StringComparer.Ordinal).Order(StringComparer.Ordinal)],
                English = wider ? b.English : was.English,
                Arguments = wider ? b.Arguments : was.Arguments,
                Room = tighter ? b.Room : was.Room,
                Windowed = tighter ? b.Windowed : was.Windowed,
                Font = was.Font.Length > 0 ? was.Font : b.Font,
                X = was.X ?? b.X,
                Y = was.Y ?? b.Y,
            };
        }
        return [.. byKey.Values.OrderBy(b => b.Key, StringComparer.Ordinal)];
    }

    /// <summary>
    /// <paramref name="boxes"/> without the game's words: each recorded argument replaced by filler of its length (a letter or any other
    /// character by <c>n</c>, a digit by <c>0</c>, a space kept), so a translation is still measured about as the screen drew it; keys,
    /// widths, fonts and screens kept (the boxes the Workshop ships).
    /// </summary>
    public static IReadOnlyList<TextBox> Strip(IEnumerable<TextBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        static string Filler(string value) =>
            string.Concat(value.Select(c => c == ' ' ? ' ' : char.IsAsciiDigit(c) ? '0' : 'n'));
        return [.. Merge(boxes).Select(b => b with
        {
            Arguments = b.Arguments?.ToDictionary(a => a.Key, a => Filler(a.Value), StringComparer.Ordinal),
        })];
    }

    /// <summary>The boxes of a file's text (as <see cref="Write"/> writes it).</summary>
    public static IReadOnlyList<TextBox> Parse(string json) =>
        Merge(JsonSerializer.Deserialize<File>(json ?? "{}", Options)?.Boxes ?? []);

    /// <summary>Writes <paramref name="boxes"/> (merged) to <paramref name="path"/>.</summary>
    public static void Write(string path, IEnumerable<TextBox> boxes) =>
        System.IO.File.WriteAllText(path, JsonSerializer.Serialize(new File(Base, Merge(boxes)), Options));

    /// <summary>The boxes of a file written by <see cref="Write"/>; of a folder, every <c>*.json</c> in it merged.</summary>
    public static IReadOnlyList<TextBox> Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var files = Directory.Exists(path) ? Directory.GetFiles(path, "*.json").Order(StringComparer.Ordinal).ToArray() : [path];
        return Merge(files.SelectMany(f => JsonSerializer.Deserialize<File>(System.IO.File.ReadAllText(f), Options)?.Boxes ?? []));
    }
}

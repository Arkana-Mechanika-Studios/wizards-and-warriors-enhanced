using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WW.Host.Common.Packs;

/// <summary>A pack's kind, named by its manifest's file.</summary>
// new: not in the original
public enum PackKind
{
    /// <summary>A language pack (<c>pack.json</c>): what is drawn, never saved with a game.</summary>
    Language,

    /// <summary>A mod (<c>mod.json</c>): the game; a game records its mods.</summary>
    Mod,
}

/// <summary>A problem a pack has: <see cref="Refuses"/> when the program does not use the pack for it, else a warning.</summary>
/// <param name="Refuses">The program does not use the pack.</param>
/// <param name="Text">The sentence for the player or the pack's author.</param>
// new: not in the original
public sealed record PackProblem(bool Refuses, string Text)
{
    /// <summary>The problem as the checker prints it: "refused: ..." or "warning: ...".</summary>
    public override string ToString() => (Refuses ? "refused: " : "warning: ") + Text;
}

/// <summary>A pack's manifest as read: every required key, of its type (<see cref="Read"/> refuses a manifest that lacks one).</summary>
/// <param name="Kind">The pack's kind (its manifest's file).</param>
/// <param name="Format">The pack format (<see cref="KnownFormat"/>).</param>
/// <param name="Id">The stable id a save names a mod by.</param>
/// <param name="Name">The name players see.</param>
/// <param name="Author">Who made it.</param>
/// <param name="Version">The pack's own version.</param>
/// <param name="Game">The version of the program it was made for.</param>
/// <param name="Capabilities">What it uses, each one this version knows (<see cref="PackCapabilities"/>).</param>
/// <param name="Language">A language pack's language tag; null for a mod.</param>
/// <param name="Description">A line for the list, or null.</param>
// new: not in the original
public sealed partial record PackManifest(PackKind Kind, int Format, string Id, string Name, string Author, string Version, string Game, IReadOnlyList<string> Capabilities,
    string? Language, string? Description)
{
    /// <summary>The pack format this version reads.</summary>
    public const int KnownFormat = 1;

    /// <summary>The manifest's file of a kind.</summary>
    public static string FileOf(PackKind kind) => kind == PackKind.Language ? "pack.json" : "mod.json";

    private static readonly Regex VersionPattern = new("^[\\x21-\\x7E][\\x20-\\x7E]{0,31}$", RegexOptions.CultureInvariant);
    private static readonly Regex GamePattern = new("^([0-9]+)\\.([0-9]+)(\\.[0-9]+)?$", RegexOptions.CultureInvariant);
    private static readonly Regex LanguagePattern = new("^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$", RegexOptions.CultureInvariant);

    private static readonly IReadOnlyList<string> Keys = ["format", "id", "name", "author", "version", "game", "capabilities", "language", "description", "base", "workshop", "style"];

    // the keys only a language pack has: its language, and Darklands Restoration's "base" (our "game"), "workshop" and "style" (the Workshop's notes)
    private static readonly IReadOnlyList<string> LanguageKeys = ["language", "base", "workshop", "style"];

    /// <summary>The Workshop that last wrote a language pack (its manifest's "workshop", as Darklands Restoration's packs say it), or null: said in the check.</summary>
    public string? Workshop { get; init; }

    /// <summary>
    /// The manifest of <paramref name="json"/> for a pack of <paramref name="kind"/>, or null when it is refused; every problem found is added to
    /// <paramref name="problems"/>. The format is read first: another format refuses the manifest before any other key is read (its keys may mean something else).
    /// </summary>
    /// <remarks>
    /// A language pack's manifest may be Darklands Restoration's (no <c>format</c>: <see cref="DarklandsLanguage"/>), whose missing keys the pack's
    /// <paramref name="path"/> and <paramref name="files"/> give.
    /// </remarks>
    public static PackManifest? Read(string json, PackKind kind, string programVersion, List<PackProblem> problems, string? path = null, IReadOnlyList<string>? files = null)
    {
        var file = FileOf(kind);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            problems.Add(new(true, $"{file} is not JSON ({e.Message})"));
            return null;
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add(new(true, $"{file} is not a JSON object"));
                return null;
            }
            if (kind == PackKind.Language && !root.TryGetProperty("format", out _))
            {
                return DarklandsLanguage(root, programVersion, problems, path, files);
            }
            if (!root.TryGetProperty("format", out var formatValue) || !formatValue.TryGetInt32(out var format))
            {
                problems.Add(new(true, $"{file} has no \"format\" (a whole number; this version reads format {KnownFormat})"));
                return null;
            }
            if (format != KnownFormat)
            {
                problems.Add(new(true, format > KnownFormat
                    ? $"made for pack format {format}; this version reads format {KnownFormat}: a newer version of the program is needed"
                    : $"\"format\" {format} is not a pack format (this version reads format {KnownFormat})"));
                return null;
            }
            var before = problems.Count(p => p.Refuses);
            foreach (var key in root.EnumerateObject().Select(p => p.Name).Where(k => !Keys.Contains(k) || (LanguageKeys.Contains(k) && kind == PackKind.Mod)))
            {
                problems.Add(new(false, $"unknown key \"{key}\" in {file}: it is ignored"));
            }
            var id = Text(root, "id", file, problems, Runner.Menus.PackSettings.IsId, "1 to 64 of a-z, 0-9, '.', '_' and '-', starting with a letter or a digit");
            var name = Text(root, "name", file, problems);
            var author = Text(root, "author", file, problems);
            var version = Text(root, "version", file, problems, VersionPattern.IsMatch, "1 to 32 printable ASCII characters");
            var game = kind == PackKind.Language && !root.TryGetProperty("game", out _) && root.TryGetProperty("base", out _)
                ? Text(root, "base", file, problems, GamePattern.IsMatch, "a version such as \"1.1\"")
                : Text(root, "game", file, problems, GamePattern.IsMatch, "a version such as \"1.1\"");
            var language = kind == PackKind.Language ? Text(root, "language", file, problems, LanguagePattern.IsMatch, "a language tag such as \"ru\" or \"pt-BR\"") : null;
            var description = root.TryGetProperty("description", out var d) ? d.ValueKind == JsonValueKind.String ? d.GetString() : Warn(problems, $"\"description\" in {file} is not a text: it is ignored") : null;
            var capabilities = PackCapabilities.Read(root, kind, file, problems);
            // a language pack made by a build that already has a later version's texts (TextHistory.BaseFor) is no newer than it
            if (game is not null && Newer(game, kind == PackKind.Language ? Languages.TextHistory.BaseFor(programVersion) : programVersion))
            {
                problems.Add(new(false, $"made for version {game} of the program; this is {programVersion}: some of it may not apply"));
            }
            return problems.Count(p => p.Refuses) > before ? null
                : new PackManifest(kind, format, id!, name!, author!, version!, game!, capabilities!, language, description) { Workshop = WorkshopOf(root) };
        }
    }

    // a required text key, matching its pattern where one is given; null (with a refusal) when it is missing, not a text or does not match
    private static string? Text(JsonElement root, string key, string file, List<PackProblem> problems, Func<string, bool>? valid = null, string? shape = null)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } text)
        {
            problems.Add(new(true, $"{file} has no \"{key}\" (a text{(shape is null ? "" : ": " + shape)})"));
            return null;
        }
        if (valid is not null && !valid(text))
        {
            problems.Add(new(true, $"\"{key}\" in {file} is \"{text}\", which is not {shape}"));
            return null;
        }
        return text;
    }

    private static string? Warn(List<PackProblem> problems, string text)
    {
        problems.Add(new(false, text));
        return null;
    }

    /// <summary>Whether the game version a pack names is newer than the program's, by its first two numbers ("1.2" over "1.1.3").</summary>
    public static bool Newer(string game, string programVersion)
    {
        static (long, long)? Of(string v) => GamePattern.Match(v.Split('-', '+')[0]) is { Success: true } m
            && long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            && long.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ? (major, minor) : null;
        return Of(game) is { } pack && Of(programVersion) is { } program && pack.CompareTo(program) > 0;
    }
}

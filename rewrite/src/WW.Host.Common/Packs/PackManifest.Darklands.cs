using System.Text;
using System.Text.Json;

namespace WW.Host.Common.Packs;

// new: not in the original; a language pack's manifest as Darklands Restoration writes it
public sealed partial record PackManifest
{
    private static readonly IReadOnlyList<string> DarklandsKeys = ["language", "name", "author", "base", "workshop", "style", "id", "version", "game",
        "capabilities", "description"];

    /// <summary>
    /// A language pack's manifest without a <c>format</c>: Darklands Restoration's (<c>{ "language": "ru", "name": "Русский", "author": "...", "base": "1.1",
    /// "workshop": "1.1.0" }</c>), so its translators' packs load as they write them. <c>language</c> is required, as there; the rest is optional and means
    /// what it means there: <c>name</c> the name players see (else the id), <c>author</c>, <c>base</c> the version of the program it was made for (our
    /// <c>game</c>), <c>workshop</c> the Workshop that last wrote it (said in the check, never read otherwise), <c>style</c> the Workshop's notes for translators (never read
    /// by the program). Our own keys may stand beside them. What it
    /// lacks of ours: the format is 1, the id the pack's folder or zip name (in lower case, other characters as '-'), the version "1", and the capabilities
    /// what its files hold (<c>text</c> for <c>.ftl</c> files under <c>text/</c>, <c>fonts</c> for an <c>hd-fonts.json</c>).
    /// </summary>
    private static PackManifest? DarklandsLanguage(JsonElement root, string programVersion, List<PackProblem> problems, string? path, IReadOnlyList<string>? files)
    {
        const string file = "pack.json";
        var before = problems.Count(p => p.Refuses);
        foreach (var key in root.EnumerateObject().Select(p => p.Name).Where(k => !DarklandsKeys.Contains(k)))
        {
            problems.Add(new(false, $"unknown key \"{key}\" in {file}: it is ignored"));
        }
        var language = Text(root, "language", file, problems, LanguagePattern.IsMatch, "a language tag such as \"ru\" or \"pt-BR\"");
        var id = root.TryGetProperty("id", out _) ? Text(root, "id", file, problems, Runner.Menus.PackSettings.IsId, "1 to 64 of a-z, 0-9, '.', '_' and '-'")
            : IdOf(path, problems);
        var name = Optional(root, "name", problems) ?? id;
        var author = Optional(root, "author", problems) ?? "";
        var version = root.TryGetProperty("version", out _) ? Text(root, "version", file, problems, VersionPattern.IsMatch, "1 to 32 printable ASCII characters") : "1";
        var game = Optional(root, "game", problems) ?? Optional(root, "base", problems) ?? "";
        var capabilities = root.TryGetProperty("capabilities", out _) ? PackCapabilities.Read(root, PackKind.Language, file, problems)
            : [.. PackCapabilities.Known.Where(c => c.Kinds.Contains(PackKind.Language) && (files ?? []).Any(c.Holds)).Select(c => c.Name)];
        // a pack made by a build that already has a later version's texts (TextHistory.BaseFor) is no newer than it
        if (game.Length > 0 && Newer(game, Languages.TextHistory.BaseFor(programVersion)))
        {
            problems.Add(new(false, $"made for version {game} of the program; this is {programVersion}: some of it may not apply"));
        }
        return problems.Count(p => p.Refuses) > before ? null
            : new PackManifest(PackKind.Language, KnownFormat, id!, name!, author, version!, game, capabilities!, language, Optional(root, "description", problems))
            {
                Workshop = WorkshopOf(root),
            };
    }

    // an optional text key: its text, null when missing (a value that is not a text is a warning)
    private static string? Optional(JsonElement root, string key, List<PackProblem> problems)
    {
        if (!root.TryGetProperty(key, out var value))
        {
            return null;
        }
        return value.ValueKind != JsonValueKind.String ? Warn(problems, $"\"{key}\" in pack.json is not a text: it is ignored")
            : value.GetString() is { Length: > 0 } text ? text : null;      // an empty text: as missing (the template's "author")
    }

    // the manifest's "workshop" (Darklands Restoration's Workshop that last wrote the pack), or null
    private static string? WorkshopOf(JsonElement root) =>
        root.TryGetProperty("workshop", out var w) && w.ValueKind == JsonValueKind.String ? w.GetString() : null;

    // a pack's id from its folder's or zip's name: lower case, any character an id cannot hold as '-'; null (refused) when none is left
    private static string? IdOf(string? path, List<PackProblem> problems)
    {
        var name = path is null ? "" : Path.GetFileNameWithoutExtension(Path.TrimEndingDirectorySeparator(path));
        var sb = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
        {
            sb.Append(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-' ? c : '-');
        }
        var id = sb.ToString().TrimStart('.', '_', '-');
        if (Runner.Menus.PackSettings.IsId(id))
        {
            return id;
        }
        problems.Add(new(true, "pack.json has no \"id\", and the pack's name gives none (1 to 64 of a-z, 0-9, '.', '_' and '-')"));
        return null;
    }
}

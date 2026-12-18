using System.Globalization;
using WW.Localization;

namespace WW.Workshop.Text;

/// <summary>A group of texts in the editor's list: its title and its texts, in the template's order.</summary>
/// <param name="Title">The title ("NPC 5 · Greetings, stranger", "Guildmaster 3 · Thalia").</param>
/// <param name="Entries">Its texts.</param>
// new: Darklands Restoration's TextTitles groups, for this game's texts
public sealed record TextGroup(string Title, IReadOnlyList<TextEntry> Entries);

/// <summary>A section of the editor's list: its name and its groups.</summary>
/// <param name="Name">The section's name ("Game texts", "NPCs", "Guildmasters", "Names", "Our words", "Screens").</param>
/// <param name="Groups">Its groups.</param>
// new: Darklands Restoration's TextTitles sections, for this game's texts
public sealed record TextSection(string Name, IReadOnlyList<TextGroup> Groups);

/// <summary>
/// The editor's sections and groups for this game's texts (Darklands Restoration's <c>TextTitles</c>, which groups card texts): the game's texts (the
/// string table, the narration, the members' lines, the lexicon); each NPC's script (<c>npc:S/N</c> and its keywords <c>kw:S/N</c>, titled by its first
/// words); each guildmaster's script (<c>gm:S/N</c>, titled by the guildmaster's name <c>gmname:S</c>); the data files' names by kind; our own words by
/// their part (tooltips, settings, the launcher ...); and the screens the tour drew each text on.
/// </summary>
// new: not in the original; the Workshop's list for this game's keys
public sealed class TextGroups
{
    /// <summary>The section of the game's own texts.</summary>
    public const string GameTexts = "Game texts";

    /// <summary>The section of the NPCs' scripts.</summary>
    public const string Npcs = "NPCs";

    /// <summary>The section of the guildmasters' scripts.</summary>
    public const string Guildmasters = "Guildmasters";

    /// <summary>The section of the data files' names.</summary>
    public const string Names = "Names";

    /// <summary>The section of this program's own words.</summary>
    public const string OurWords = "Our words";

    /// <summary>The section of the texts new since the pack was made ("New since 1.1"): the first, when there are any.</summary>
    public static string NewSince(TextProject project) => $"New since {project.MadeFor}";

    /// <summary>The section of the texts by the screens they are drawn on.</summary>
    public const string Screens = "Screens";

    private static readonly IReadOnlyList<string> Order = [GameTexts, Npcs, Guildmasters, Names, OurWords];

    private readonly Dictionary<string, (string Section, string Title)> _of = new(StringComparer.Ordinal);

    /// <summary>The groups of <paramref name="project"/>'s texts.</summary>
    public TextGroups(TextProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        foreach (var entry in project.Entries)
        {
            _of[entry.Key] = Place(project, entry);
        }
        // the texts new since the pack was made first (each also in its own section): what a translator has to do after an update
        IReadOnlyList<TextSection> fresh = project.NewTexts is { Count: > 0 } added
            ? [new TextSection(NewSince(project), [.. added.GroupBy(e => _of[e.Key].Title, StringComparer.Ordinal).Select(g => new TextGroup(g.Key, [.. g]))])]
            : [];
        Sections =
        [
            .. fresh,
            .. project.Entries.GroupBy(e => _of[e.Key].Section, StringComparer.Ordinal).OrderBy(g => Order.ToList().IndexOf(g.Key))
                .Select(s => new TextSection(s.Key, [.. s.GroupBy(e => _of[e.Key].Title, StringComparer.Ordinal).Select(g => new TextGroup(g.Key, [.. g]))])),
            new TextSection(Screens, [.. project.ByScreen().Select(s => new TextGroup(s.Screen, s.Entries))]),
        ];
    }

    /// <summary>The sections, in the list's order (the screens last).</summary>
    public IReadOnlyList<TextSection> Sections { get; }

    /// <summary>A text's section and group title (its place in the list, and an export's "where").</summary>
    public (string Section, string Title) Of(TextEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return _of.GetValueOrDefault(entry.Key, (OurWords, entry.Key));
    }

    /// <summary>A text's place in words, for an export: "NPC 5 · Greetings, stranger", "screen: inn".</summary>
    public string Where(TextEntry entry)
    {
        var (section, title) = Of(entry);
        var screens = entry.Screens.Where(s => s != TextProject.NotSeen).ToList();
        return screens.Count > 0 ? $"{section}: {title} · screen: {string.Join(", ", screens)}" : $"{section}: {title}";
    }

    // a text's section and group
    private static (string Section, string Title) Place(TextProject project, TextEntry entry)
    {
        var key = entry.Key;
        var group = GameTextFormat.Group(key);
        return group switch
        {
            "str" => (GameTexts, "The string table"),
            "msg" => (GameTexts, "The narration"),
            "talk" => (GameTexts, "Members' lines " + Script(key, group)),
            "lex" or "gmlex" => (GameTexts, "The lexicon"),
            "npc" or "kw" => (Npcs, NpcTitle(project, Script(key, group))),
            "gm" => (Guildmasters, GuildmasterTitle(project, Script(key, group))),
            GameTextFormat.OwnGroup => (OurWords, OwnTitle(key)),
            _ => (Names, NameTitle(group)),
        };
    }

    // the number before the '/' of "npc:5/3"
    private static int Script(string key, string group) =>
        int.TryParse(key.AsSpan(group.Length + 1, Math.Max(0, key.IndexOf('/', StringComparison.Ordinal) - group.Length - 1)), NumberStyles.None,
            CultureInfo.InvariantCulture, out var n) ? n : 0;

    // "NPC 5 · Greetings, stranger": the script's number and its first line's first words (the script's index is the NPC's species, not a name record)
    private static string NpcTitle(TextProject project, int script) =>
        $"NPC {script}" + (project.FindKey($"npc:{script}/0") is { } first ? " · " + FirstWords(first.Template.Original) : "");

    // "Guildmaster 3 · Thalia": the guildmaster's name
    private static string GuildmasterTitle(TextProject project, int script) =>
        $"Guildmaster {script}" + (project.FindKey($"gmname:{script}") is { } name ? " · " + name.Template.Original.Trim() : "");

    // our own words by their part: "ww:tooltip/inn/x" the tooltips, "ww:settings.row.x" settings
    private static string OwnTitle(string key)
    {
        var rest = key[(GameTextFormat.OwnGroup.Length + 1)..];
        var end = rest.IndexOfAny(['.', '/']);
        var part = end > 0 ? rest[..end] : rest;
        return part switch
        {
            "" => "Other",
            "tooltip" => "Tooltips",
            "mp" => "Multiplayer",
            "settings" when rest.StartsWith("settings.row.subtitles.", StringComparison.Ordinal) => "Subtitles",
            _ => char.ToUpperInvariant(part[0]) + part[1..],
        };
    }

    // the data files' names by kind
    private static string NameTitle(string group) => group switch
    {
        "item" => "Items",
        "mon" => "Monsters",
        "npcname" => "NPCs' names",
        "gmname" => "Guildmasters' names",
        "prop" => "Props",
        _ => group,
    };

    // a line's first words (up to five), its marks and codes left out
    private static string FirstWords(string text)
    {
        var words = text.Replace('~', ' ').Replace('@', ' ').Replace(']', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Take(5)) + (words.Length > 5 ? " …" : "");
    }
}

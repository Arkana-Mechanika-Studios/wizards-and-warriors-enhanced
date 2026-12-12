using System.Globalization;
using System.Text;

namespace WW.Localization;

/// <summary>
/// The translator's template: a pack of the game's English from the
/// player's own files, every text a pack can translate, each message under a comment that gives its key, its box (the room the screen gives it, from the
/// boxes the program ships: "box 220 px (English 181 px)", "box ?" for a text no screen of the tour drew) and what each argument is, as Darklands
/// Restoration writes its template. The files, under <c>text/&lt;language&gt;/</c>: <c>strings.ftl</c> (the string table), <c>messages.ftl</c> (the numbered
/// messages), <c>talk.ftl</c> (the members' lines), <c>lexicon.ftl</c> (the lexicons' keywords), <c>npc/NNN.ftl</c> (an NPC's lines and keywords),
/// <c>guild/NN.ftl</c> (a guildmaster's lines), <c>names.ftl</c> (items, monsters, NPCs, guildmasters, props) and <c>tooltips.ftl</c> (our tooltips).
/// The same writer makes the pseudo-language's pack (<see cref="PseudoLocale"/> over each value).
/// </summary>
// new: not in the original; Darklands Restoration's --translator-template, for this game's texts
public static class TranslatorTemplate
{
    /// <summary>The file of this program's own words (menus, settings, the launcher, key names, notices), from the pack's language folder.</summary>
    public const string OwnFile = "ww.ftl";

    // a file's second heading line: the game's texts are the player's own, ours are free to share
    private const string GameLine = "### Written from your own game files: yours, not to be shared unless it is your translation. Write your words after each \"=\".\n\n";
    private const string OwnLine = "### This program's own words (not the game's): translate them and share them freely. Write your words after each \"=\".\n\n";

    // the start of our tooltips' keys (their own file)
    private const string TooltipPrefix = "ww:tooltip/";

    /// <summary>The start of the keys of the lines the game joins (<see cref="TextJoin"/>: their own file, <c>joins.ftl</c>).</summary>
    public const string JoinPrefix = "ww:join.";

    /// <summary>The file (from the pack's language folder) a key's message goes in.</summary>
    public static string FileOf(string key)
    {
        var group = GameTextFormat.Group(key);
        string Script(int digits) => int.Parse(key[(group.Length + 1)..key.IndexOf('/')], CultureInfo.InvariantCulture).ToString("D" + digits, CultureInfo.InvariantCulture);
        return group switch
        {
            "str" => "strings.ftl",
            "msg" => "messages.ftl",
            "talk" => "talk.ftl",
            "lex" or "gmlex" => "lexicon.ftl",
            "npc" or "kw" => $"npc/{Script(3)}.ftl",
            "gm" => $"guild/{Script(2)}.ftl",
            GameTextFormat.OwnGroup when key.StartsWith(TooltipPrefix, StringComparison.Ordinal) => "tooltips.ftl",
            GameTextFormat.OwnGroup when key.StartsWith(JoinPrefix, StringComparison.Ordinal) => "joins.ftl",
            GameTextFormat.OwnGroup => OwnFile,
            _ => "names.ftl",
        };
    }

    /// <summary>
    /// The template's files (path from the pack's top, text) for <paramref name="language"/>: <c>pack.json</c> and each <c>.ftl</c> file, the texts in the
    /// order given; <paramref name="transform"/> turns each value (the pseudo-language), <paramref name="boxes"/> gives the boxes by key, <paramref name="title"/>
    /// a file's heading words by its first key, <paramref name="name"/> the pack's name, <paramref name="programVersion"/> the program's version it is made for,
    /// <paramref name="notes"/> a key's own words for its arguments (a joined line's parts).
    /// </summary>
    public static IReadOnlyDictionary<string, string> Files(IEnumerable<(string Key, string English)> texts, string language, string name,
        string programVersion, IReadOnlyDictionary<string, TextBox>? boxes = null, Func<string, string>? transform = null, Func<string, string?>? title = null,
        Func<string, string?>? notes = null)
    {
        var files = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal);
        foreach (var (key, english) in texts)
        {
            var file = LanguagePack.TextFolder(language) + FileOf(key);
            if (!files.TryGetValue(file, out var sb))
            {
                files[file] = sb = new StringBuilder();
                sb.Append("### ").Append(Heading(FileOf(key), title?.Invoke(key))).Append('\n');
                sb.Append(GameTextFormat.IsOwn(GameTextFormat.Group(key)) ? OwnLine : GameLine);
            }
            var value = GameTextFormat.ToFluent(key, english);
            sb.Append("# ").Append(Comment(key, english, boxes?.GetValueOrDefault(key), notes?.Invoke(key))).Append('\n');
            sb.Append(FtlSource.Write(KeyMangling.ToFluentId(key), transform is null ? value : transform(value))).Append('\n');
        }
        var all = files.ToDictionary(f => f.Key, f => f.Value.ToString(), StringComparer.Ordinal);
        all["pack.json"] = "{\n  \"language\": \"" + language + "\",\n  \"name\": \"" + name.Replace("\"", "'", StringComparison.Ordinal)
            + "\",\n  \"author\": \"\",\n  \"base\": \"" + programVersion + "\"\n}\n";
        return all;
    }

    /// <summary>
    /// A message's comment: its key, its box, its arguments ("str:3404 · box 408 px, the message window; $arg0: a text (%s), $arg1: a number (%d)"), or
    /// <paramref name="note"/> in place of the arguments' words where given.
    /// </summary>
    public static string Comment(string key, string english, TextBox? box, string? note = null)
    {
        // our own words drawn where no box was measured (the launcher, the settings menu) say none
        var where = box is null ? (GameTextFormat.IsOwn(GameTextFormat.Group(key)) ? null : "box ?") : box.Windowed ? $"box {box.Room} px a line ({box.Font}), wrapped in its window"
            : $"box {box.Room} px (English {box.English} px, {box.Font})";
        var arguments = GameTextFormat.Arguments(key, english);
        var tail = TypedWords.IsKeyword(key) ? "; a keyword: a typed word for it may also be given (.typed = ...)" : "";
        var described = note ?? (arguments.Count > 0 ? string.Join(", ", arguments.Select(a => a.Describe())) : null);
        var told = string.Join("; ", new[] { where, described }.OfType<string>());
        return told.Length == 0 ? key : $"{key} · {told}{tail}";
    }

    // a file's heading
    private static string Heading(string file, string? title) => file switch
    {
        "strings.ftl" => "The string table (D6STRING.DAT): menus, requests, the fight's lines, spell names. ~ parts a request's lines.",
        "messages.ftl" => "The numbered messages (TEXTPAK.000): the narration. <br> is a line break, <page> the end of a page: keep as many of each.",
        "talk.ftl" => "The members' own lines (pctalk/TALKPAK.*).",
        "lexicon.ftl" => "The lexicons (NPCDATA.PAK's and GMDATA.PAK's first slots): the keywords a member can say.",
        "names.ftl" => "The names of the data files: items (name, unidentified name), monsters, NPCs, guildmasters, props.",
        "tooltips.ftl" => "Our tooltips' names (the program's own words).",
        "joins.ftl" => "The lines the game joins from parts (the program's own words): write the whole line in your word order; each $argN is a part, already in your words.",
        OwnFile => "The program's own words: its menus, settings, launcher, key names and notices.",
        _ when file.StartsWith("npc/", StringComparison.Ordinal) => $"An NPC's script (NPCDATA.PAK){(title is null ? "" : ": " + title)}. ~ marks a word a member learns; its keywords are kw-...",
        _ => $"A guildmaster's script (GMDATA.PAK){(title is null ? "" : ": " + title)}.",
    };
}

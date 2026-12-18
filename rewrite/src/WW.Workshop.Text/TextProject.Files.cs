using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WW.Localization;

namespace WW.Workshop.Text;

// new: Darklands Restoration's TextProject (its variables, style and save), fitted to this program's packs
public sealed partial class TextProject
{
    /// <summary>The file a new pack variable goes to.</summary>
    public const string VariablesFile = "variables.ftl";

    private readonly List<(string File, FtlSource.Message Message)> _others = [];
    private readonly List<PackVariable> _variables = [];
    private string? _style;
    private bool _styleRead;
    private bool _styleChanged;

    /// <summary>The pack's messages that are not texts of the template (a key of another version, a hand-written one), kept on save.</summary>
    public IReadOnlyList<(string File, FtlSource.Message Message)> Others => _others;

    /// <summary>
    /// The pack's variables: Fluent terms (<c>-hero = Recke</c>) a translator writes once and uses in many texts as <c>{ -hero }</c>. The program's pack
    /// loader reads them as Fluent does; the check never counts them as texts.
    /// </summary>
    public IReadOnlyList<PackVariable> Variables => _variables;

    /// <summary>Sets the pack variable <paramref name="name"/> (letters, digits, '-' and '_', a letter first) to <paramref name="value"/>.</summary>
    public void SetVariable(string name, string value)
    {
        if (!PackVariables.IsName(name))
        {
            throw new ArgumentException("A variable's name is letters, digits, '-' and '_', a letter first (hero, guild-name).", nameof(name));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var at = _variables.FindIndex(v => v.Name == name);
        if (at >= 0)
        {
            _variables[at] = _variables[at] with { Value = value };
        }
        else
        {
            _variables.Add(new PackVariable(name, value, VariablesFile));
        }
        Dirty = true;
    }

    /// <summary>Removes the pack variable <paramref name="name"/>.</summary>
    public void RemoveVariable(string name)
    {
        if (_variables.RemoveAll(v => v.Name == name) > 0)
        {
            Dirty = true;
        }
    }

    /// <summary>
    /// The pack's notes for translators and AI (pack.json "style": the style an export's instruction header asks for; null: the Workshop's default,
    /// <see cref="TextExport.DefaultStyle"/>). Saved into pack.json with the pack; the program never reads it.
    /// </summary>
    public string? Style
    {
        get
        {
            if (!_styleRead)
            {
                _styleRead = true;
                _style = Manifest()?["style"] is JsonValue v && v.TryGetValue<string>(out var style) && style.Length > 0 ? style : null;
            }
            return _style;
        }
        set
        {
            _styleRead = true;
            _style = string.IsNullOrWhiteSpace(value) ? null : value;
            _styleChanged = true;
            Dirty = true;
        }
    }

    /// <summary>
    /// Writes the pack's files: one per template file (<c>strings.ftl</c>, <c>npc/005.ftl</c>, <c>ww.ftl</c> ...) with its translated texts in the
    /// template's order, each under the template's comment, then the pack's variables and other messages in their own files as they were. A file the pack
    /// had is rewritten, never removed. pack.json gets the Workshop's version (and the style when it changed), its other fields as they are.
    /// </summary>
    public void Save()
    {
        var files = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal);
        StringBuilder FileOf(string name)
        {
            if (!files.TryGetValue(name, out var text))
            {
                files[name] = text = new StringBuilder(Heading(name));
            }
            return text;
        }
        foreach (var entry in Entries.Where(e => e.Translation is not null))
        {
            FileOf(entry.Template.File).Append("# ").Append(entry.Template.Comment).Append('\n').Append(FtlSource.Write(entry.Id, entry.Translation!)).Append("\n\n");
        }
        foreach (var variable in _variables)
        {
            FileOf(variable.File).Append(FtlSource.Write("-" + variable.Name, variable.Value)).Append("\n\n");
        }
        foreach (var (file, message) in _others)
        {
            FileOf(file).Append(FtlSource.Write(message.Id, message.Value)).Append("\n\n");
        }
        // a file the pack had and no longer fills keeps its place (empty but for the heading)
        if (Directory.Exists(TextFolder))
        {
            foreach (var existing in Directory.EnumerateFiles(TextFolder, "*.ftl", SearchOption.AllDirectories))
            {
                FileOf(Path.GetRelativePath(TextFolder, existing).Replace('\\', '/'));
            }
        }
        foreach (var (name, text) in files)
        {
            var path = Path.Combine(TextFolder, name.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
        }
        SaveManifest();
        Dirty = false;
    }

    // a file's heading: who wrote it, and whose words the game's texts are
    private static string Heading(string file) =>
        $"### Written by the {WorkshopVersion.Name}'s text editor.\n"
        + (file is TranslatorTemplate.OwnFile or "tooltips.ftl" or VariablesFile
            ? "### This program's own words, translated: share them freely.\n\n"
            : "### Your translation of the game's texts: share only your own words, never the English.\n\n");

    // the style and the Workshop's version (the one that last wrote the pack) into pack.json, its other fields as they are
    private void SaveManifest()
    {
        var path = Path.Combine(Folder, ManifestName);
        var manifest = Manifest() ?? new JsonObject { ["language"] = Language };
        var written = manifest[WorkshopVersion.ManifestField] is JsonValue w && w.TryGetValue<string>(out var by) ? by : null;
        // every text new since the pack's version done: the pack is made for this one now (its New marks go; v18a)
        var caughtUp = NewTexts is { Count: > 0 } fresh && fresh.All(e => e.Done);
        if (!_styleChanged && !caughtUp && written == WorkshopVersion.Current)
        {
            return;
        }
        if (caughtUp)
        {
            manifest["base"] = WW.Host.Common.Languages.TextHistory.BaseFor(WW.Host.Common.ProductVersion.Text);
        }
        manifest[WorkshopVersion.ManifestField] = WorkshopVersion.Current;
        if (_styleChanged && _style is null)
        {
            manifest.Remove("style");
        }
        else if (_styleChanged)
        {
            manifest["style"] = _style;
        }
        File.WriteAllText(path, manifest.ToJsonString(Written) + "\n", new UTF8Encoding(false));
        _styleChanged = false;
        if (caughtUp)
        {
            MarkNew();
        }
    }
}

/// <summary>One variable of a pack: a Fluent term's name (without its '-'), its value as written, and its file from the pack's language folder.</summary>
/// <param name="Name">The name (<c>hero</c> for <c>-hero</c>).</param>
/// <param name="Value">The value as written.</param>
/// <param name="File">The file it is kept in.</param>
// new: Darklands Restoration's pack variables (its "var-" messages), as Fluent terms: this program's check counts every message as a text of the game
public sealed record PackVariable(string Name, string Value, string File);

/// <summary>The terms of a <c>.ftl</c> file (<c>-name = value</c> and its indented lines), as <see cref="FtlSource"/> reads its messages.</summary>
// new: not in the original; the Workshop's pack variables
public static partial class PackVariables
{
    [System.Text.RegularExpressions.GeneratedRegex(@"^-([A-Za-z][A-Za-z0-9_-]*)[ \t]*=[ \t]?(.*)$")]
    private static partial System.Text.RegularExpressions.Regex TermStart();

    [System.Text.RegularExpressions.GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_-]*$")]
    private static partial System.Text.RegularExpressions.Regex Name();

    /// <summary>Whether a variable may be named <paramref name="name"/>.</summary>
    public static bool IsName(string? name) => name is { Length: > 0 and <= 64 } && Name().IsMatch(name);

    /// <summary>The terms of <paramref name="text"/>, in file order (their file left empty).</summary>
    public static IReadOnlyList<PackVariable> Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<PackVariable>();
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (TermStart().Match(lines[i]) is not { Success: true } m)
            {
                continue;
            }
            var value = new StringBuilder(m.Groups[2].Value);
            while (i + 1 < lines.Length && lines[i + 1].Length > 0 && lines[i + 1][0] is ' ' or '\t')
            {
                value.Append('\n').Append(lines[++i]);
            }
            found.Add(new PackVariable(m.Groups[1].Value, value.ToString(), ""));
        }
        return found;
    }
}

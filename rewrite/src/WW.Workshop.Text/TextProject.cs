using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WW.Host.Common;
using WW.Host.Common.Languages;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Workshop.Text;

/// <summary>
/// A language pack as the translators' editor sees it: every text of the player's game (the translator's template: the game's texts from the player's files,
/// our tooltips and our own words), the pack's words for them, the pack's variables (Fluent terms) and its other messages, kept as they are. Saving writes
/// the pack's <c>.ftl</c> files in the template's layout and order, each message under the template's comment: a pack saved here loads in the game
/// unchanged. The pack lives in its own folder (in the game's <c>packs/languages</c>, or anywhere).
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextProject (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this program's keys
public sealed partial class TextProject
{
    /// <summary>The group of the texts no screen of the tour drew.</summary>
    public const string NotSeen = "not seen";

    /// <summary>The manifest's name in a pack's folder.</summary>
    public const string ManifestName = "pack.json";

    private static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly Dictionary<string, TextEntry> _byId;
    private readonly IReadOnlyList<(string Key, string English)> _english;

    private TextProject(string folder, string language, IGameFiles game, IReadOnlyList<(string Key, string English)> english, List<TextEntry> entries)
    {
        Folder = folder;
        Language = language;
        Game = game;
        _english = english;
        Entries = entries;
        _byId = entries.ToDictionary(e => e.Id, StringComparer.Ordinal);
    }

    /// <summary>The pack's folder (holds <c>pack.json</c>).</summary>
    public string Folder { get; }

    /// <summary>The pack's language tag (its <c>text/&lt;language&gt;/</c> folder).</summary>
    public string Language { get; }

    /// <summary>The player's game files the English comes from (and the preview's fonts).</summary>
    public IGameFiles Game { get; }

    /// <summary>Every text, in the template's order (the game's, then our tooltips, then our own words).</summary>
    public IReadOnlyList<TextEntry> Entries { get; }

    /// <summary>Whether the English holds the game's texts (else only our own words: no game folder was found).</summary>
    public bool HasGameTexts => Entries.Any(e => !GameTextFormat.IsOwn(GameTextFormat.Group(e.Key)));

    /// <summary>Unsaved changes.</summary>
    public bool Dirty { get; private set; }

    /// <summary>The folder of the pack's text files.</summary>
    public string TextFolder => Path.Combine(Folder, LanguagePack.TextFolder(Language));

    /// <summary>The pack's name (pack.json's "name", else the folder's).</summary>
    public string Name => Manifest()?["name"]?.GetValue<string>() is { Length: > 0 } name ? name : Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>
    /// Makes a new pack in <paramref name="folder"/> (its <c>pack.json</c>, Darklands Restoration's manifest, and its empty text folder) and opens it.
    /// </summary>
    public static TextProject Create(string folder, string language, string name, string? author, IGameFiles game)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        Directory.CreateDirectory(Path.Combine(folder, LanguagePack.TextFolder(language)));
        var manifest = new JsonObject { ["language"] = language, ["name"] = name };
        if (author is { Length: > 0 })
        {
            manifest["author"] = author;
        }
        manifest["base"] = TextHistory.BaseFor(ProductVersion.Text);
        manifest[WorkshopVersion.ManifestField] = WorkshopVersion.Current;
        File.WriteAllText(Path.Combine(folder, ManifestName), manifest.ToJsonString(Written) + "\n", new UTF8Encoding(false));
        return Open(folder, game);
    }

    /// <summary>How many texts a pack over the game files <paramref name="game"/> has (the start page's "N of M"; our own words only without a game).</summary>
    public static int TextCount(IGameFiles game) => LanguageTools.English(game).DistinctBy(t => KeyMangling.ToFluentId(t.Key)).Count();

    /// <summary>Opens the pack in <paramref name="folder"/> against the game files <paramref name="game"/> (none there: our own words only).</summary>
    /// <exception cref="InvalidDataException">The folder holds no pack.json, or one without a language.</exception>
    public static TextProject Open(string folder, IGameFiles game) => Open(folder, game, LanguageTools.English(game));

    /// <summary>Opens the pack in <paramref name="folder"/> against the texts <paramref name="english"/> (key, English) of the game files <paramref name="game"/>.</summary>
    internal static TextProject Open(string folder, IGameFiles game, IReadOnlyList<(string Key, string English)> english)
    {
        ArgumentNullException.ThrowIfNull(game);
        var language = LanguageOf(folder);
        var boxes = LanguageTools.Boxes();
        var entries = english.DistinctBy(t => KeyMangling.ToFluentId(t.Key)).Select(t => new TextEntry(TemplateText.Of(t.Key, t.English, boxes.GetValueOrDefault(t.Key))))
            .ToList();
        var project = new TextProject(folder, language, game, english, entries);
        project.Read();
        project.MarkNew();
        return project;
    }

    // the pack's language (pack.json's "language")
    private static string LanguageOf(string folder)
    {
        var path = Path.Combine(folder, ManifestName);
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path)) is JsonObject manifest && manifest["language"] is JsonValue v && v.TryGetValue<string>(out var language)
                && language.Length > 0)
            {
                return language;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"{path} cannot be read: {e.Message}", e);
        }
        throw new InvalidDataException($"{path} names no \"language\"");
    }

    // the pack's .ftl files: each message of a text into its entry, the rest kept (Others), the terms as variables
    private void Read()
    {
        var files = Directory.Exists(TextFolder)
            ? Directory.EnumerateFiles(TextFolder, "*.ftl", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList()
            : [];
        foreach (var path in files)
        {
            var name = Path.GetRelativePath(TextFolder, path).Replace('\\', '/');
            var text = File.ReadAllText(path, Encoding.UTF8).TrimStart('﻿');
            foreach (var message in FtlSource.Messages(text))
            {
                if (_byId.TryGetValue(message.Id, out var entry) && entry.Translation is null)
                {
                    entry.Translation = message.Value;
                }
                else
                {
                    _others.Add((name, message));
                }
            }
            _variables.AddRange(PackVariables.Read(text).Select(v => v with { File = name }));
        }
    }

    /// <summary>The version the pack was made for (its <c>pack.json</c> "base"), or null when it names none.</summary>
    public string? Base => Manifest()?["base"] is JsonValue v && v.TryGetValue<string>(out var b) && b.Length > 0 ? b : null;

    /// <summary>The version the pack is taken as made for (<see cref="Base"/>, else the first with packs: <see cref="TextHistory.MadeFor"/>).</summary>
    public string MadeFor => TextHistory.MadeFor(Base);

    /// <summary>The texts new since the pack was made (<see cref="TextEntry.IsNew"/>), in the template's order.</summary>
    public IReadOnlyList<TextEntry> NewTexts => [.. Entries.Where(e => e.IsNew)];

    // each text added (or first shown) by a version newer than the pack's gets that version
    private void MarkNew()
    {
        var since = TextHistory.NewSince(Base).ToDictionary(k => k.Key, k => k.Version, StringComparer.Ordinal);
        foreach (var entry in Entries)
        {
            entry.NewIn = since.GetValueOrDefault(entry.Key);
        }
    }

    /// <summary>The text <paramref name="id"/> (its Fluent id; null: none).</summary>
    public TextEntry? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The text of the program's key <paramref name="key"/> (null: none).</summary>
    public TextEntry? FindKey(string key) => _byId.GetValueOrDefault(KeyMangling.ToFluentId(key));

    /// <summary>Sets a text's words (Fluent value as written; null or blank: untranslated again).</summary>
    public void Set(TextEntry entry, string? translation)
    {
        ArgumentNullException.ThrowIfNull(entry);
        translation = string.IsNullOrWhiteSpace(translation) ? null : translation;
        if (entry.Translation != translation)
        {
            entry.Translation = translation;
            entry.Problems = [];
            Dirty = true;
        }
    }

    /// <summary>How many texts are done (translated, or with nothing to translate: <see cref="TextEntry.Done"/>), of how many (of <paramref name="entries"/>, else all).</summary>
    public (int Done, int All) Progress(IEnumerable<TextEntry>? entries = null)
    {
        var list = (entries ?? Entries).ToList();
        return (list.Count(e => e.Done), list.Count);
    }

    /// <summary>How many of the translated texts (of <paramref name="entries"/>, else all) are word for word the English.</summary>
    public int SameAsEnglish(IEnumerable<TextEntry>? entries = null) => (entries ?? Entries).Count(e => e.SameAsEnglish);

    /// <summary>The texts by where they are shown (a text shown on several screens is in each), the screens in name order, "not seen" last.</summary>
    public IReadOnlyList<(string Screen, IReadOnlyList<TextEntry> Entries)> ByScreen() =>
        [.. Entries.SelectMany(e => e.Screens.Select(s => (Screen: s, Entry: e)))
            .GroupBy(p => p.Screen, StringComparer.Ordinal)
            .OrderBy(g => g.Key == NotSeen ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, (IReadOnlyList<TextEntry>)[.. g.Select(p => p.Entry)]))];

    /// <summary>
    /// Runs the program's pack check (<c>--check-language-pack</c>'s, <see cref="LanguageTools.CheckTexts"/>) on the saved pack; each text gets its
    /// findings (by the file and line the check names); every finding comes back. Unsaved words are not checked: the editor saves first.
    /// </summary>
    public IReadOnlyList<LanguageCheck.Finding> Check(Action<string>? report = null)
    {
        var result = LanguageTools.CheckTexts(Folder, Game, _english, ProductVersion.Text, report ?? (_ => { }))
            ?? throw new InvalidDataException($"{Folder} is not a language pack the program can read (--check-pack says why)");
        var idAt = result.Texts.Messages.GroupBy(m => $"{m.File}:{m.Message.Line}", StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Message.Id, StringComparer.Ordinal);
        var byId = result.Findings.Where(f => idAt.ContainsKey(f.Where)).GroupBy(f => idAt[f.Where], StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<LanguageCheck.Finding>)[.. g], StringComparer.Ordinal);
        foreach (var entry in Entries)
        {
            entry.Problems = byId.GetValueOrDefault(entry.Id) ?? [];
        }
        return result.Findings;
    }

    /// <summary>The text a finding is about (by the file and line it names), or null (a finding about the pack, or a message that is no text).</summary>
    public TextEntry? EntryOf(LanguageCheck.Finding finding) => Entries.FirstOrDefault(e => e.Problems.Contains(finding));

    // the pack's manifest as written, or null
    private JsonObject? Manifest()
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, ManifestName))) as JsonObject;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}

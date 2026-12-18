namespace WW.Localization;

/// <summary>
/// A language pack's texts: the Project Fluent files under its <c>text/&lt;language&gt;/</c> folder (<c>text/ru/strings.ftl</c>, <c>text/ru/npc/001.ftl</c> ...:
/// every <c>*.ftl</c> there, read in path order; a message defined twice keeps the first), as Darklands Restoration's packs hold them. The pack's manifest,
/// where it lies and how it is chosen are the pack loader's (WW.Host.Common's <c>Packs</c>: one loader for language packs and mods); this class reads only
/// the texts the loader hands it. Its <see cref="Localizer"/> answers the keys the pack translates; for any other key the drawing keeps the English.
/// Loading never throws for a broken pack: what is wrong is in <see cref="Problems"/> and the valid entries are kept.
/// </summary>
// new: from the Darklands Restoration's Darklands.Localization (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this game
public sealed class LanguagePack
{
    private LanguagePack(string language, string name, FluentLocalizer localizer, IReadOnlyList<LocalizationDiagnostic> problems, int files,
        IReadOnlyList<(string File, FtlSource.Message Message)> messages)
    {
        Language = language;
        Name = name;
        Localizer = localizer;
        Problems = problems;
        Files = files;
        Messages = messages;
    }

    /// <summary>The folder of a language's Fluent files, from the pack's top (with '/').</summary>
    public static string TextFolder(string language) => "text/" + language + "/";

    /// <summary>The language tag of the manifest (<c>ru</c>, <c>pt-BR</c>; <c>qps</c> the pseudo-language).</summary>
    public string Language { get; }

    /// <summary>The pack's name, as its manifest gives it.</summary>
    public string Name { get; }

    /// <summary>The pack's texts over no fallback: <see cref="ILocalizer.IsTranslated"/> says which keys it has.</summary>
    public FluentLocalizer Localizer { get; }

    /// <summary>The problems found while loading (a Fluent syntax error with its file and line, an unreadable file).</summary>
    public IReadOnlyList<LocalizationDiagnostic> Problems { get; }

    /// <summary>How many <c>.ftl</c> files were read.</summary>
    public int Files { get; }

    /// <summary>The messages the files define as written (the file from the pack's top): for the pack's checks.</summary>
    public IReadOnlyList<(string File, FtlSource.Message Message)> Messages { get; }

    /// <summary>
    /// The pack of <paramref name="language"/> named <paramref name="name"/> from its files: each a path from the pack's top and a way to read its text
    /// (UTF-8); only the <c>.ftl</c> files under <see cref="TextFolder"/> are read, in path order. <paramref name="hasTexts"/>: the pack says it has texts
    /// (its capability <c>text</c>), so none is a problem; a pack of only pictures, subtitles or movies has none.
    /// </summary>
    public static LanguagePack Load(string language, string name, IEnumerable<(string Path, Func<string> Text)> files, bool hasTexts = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        ArgumentNullException.ThrowIfNull(files);
        // the pack's texts as written (a qps pack is made already transformed)
        var localizer = new FluentLocalizer(language, OriginalTable.Empty, null, pseudoTransform: false);
        var problems = new List<LocalizationDiagnostic>();
        var folder = TextFolder(language);
        var ftl = files.Where(f => f.Path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && f.Path.EndsWith(".ftl", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
        if (ftl.Count == 0 && hasTexts)
        {
            problems.Add(new LocalizationDiagnostic("pack.json", 0, $"no .ftl file under {folder}: nothing to translate with"));
        }
        var messages = new List<(string, FtlSource.Message)>();
        foreach (var (path, read) in ftl)
        {
            try
            {
                var source = read().TrimStart('\uFEFF');      // a byte order mark (Notepad's) is no fault
                problems.AddRange(localizer.AddOverlay(path, source));
                messages.AddRange(FtlSource.Messages(source).Select(m => (path, m)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add(new LocalizationDiagnostic(path, 0, e.Message));
            }
        }
        return new LanguagePack(language, name, localizer, problems, ftl.Count, messages);
    }
}

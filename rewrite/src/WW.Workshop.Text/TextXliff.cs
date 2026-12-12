using System.Xml.Linq;

namespace WW.Workshop.Text;

/// <summary>
/// The export and import in XLIFF 2.0 (for CAT tools and DeepL): one <c>&lt;unit&gt;</c> a text (its key the unit's id, where it is
/// shown its name), its context in <c>&lt;notes&gt;</c> (the room, what it must keep, its glossary terms), the English in
/// <c>&lt;source&gt;</c> and the translation in <c>&lt;target&gt;</c>. A text's <c>{…}</c> placeables and its breaks are inline
/// codes (<c>&lt;ph disp="{ $arg0 }"/&gt;</c>) the tools keep apart from the words; reading turns them back.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextXliff (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
public static class TextXliff
{
    private static readonly XNamespace Ns = "urn:oasis:names:tc:xliff:document:2.0";

    /// <summary>The items as an XLIFF 2.0 document from English to the project's language.</summary>
    public static string Write(TextProject project, IReadOnlyList<ExportItem> items)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(items);
        var file = new XElement(Ns + "file", new XAttribute("id", "wizards-and-warriors"),
            new XElement(Ns + "notes",
                new XElement(Ns + "note", new XAttribute("category", WorkshopVersion.ManifestField), WorkshopVersion.Label),
                TextExport.Instructions(project).Select(l => new XElement(Ns + "note", new XAttribute("category", "instructions"), l))));
        foreach (var item in items)
        {
            var notes = new XElement(Ns + "notes");
            void Note(string category, string text)
            {
                if (text.Length > 0)
                {
                    notes.Add(new XElement(Ns + "note", new XAttribute("category", category), text));
                }
            }
            Note("location", item.Where);
            Note("room", item.Room);
            Note("keep", string.Join("; ", item.Keep));
            Note("glossary", string.Join("; ", item.Terms.Select(t => $"{t.Term} = {t.Translation}")));
            Note("description", item.Note);
            var segment = new XElement(Ns + "segment", new XElement(Ns + "source", Inline(item.English)));
            if (item.Translation is { Length: > 0 } translation)
            {
                segment.Add(new XElement(Ns + "target", Inline(translation)));
            }
            file.Add(new XElement(Ns + "unit", new XAttribute("id", item.Key), new XAttribute("name", item.Where),
                notes.HasElements ? notes : null, segment));
        }
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement(Ns + "xliff", new XAttribute("version", "2.0"), new XAttribute("srcLang", "en"), new XAttribute("trgLang", project.Language), file));
        using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        document.Save(writer);
        return writer.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\"", StringComparison.Ordinal) + "\n";
    }

    // a text's words and its inline codes (its placeables and breaks: TextTokens' chips)
    private static IEnumerable<object> Inline(string text)
    {
        var id = 0;
        foreach (var token in TextTokens.Split(text))
        {
            yield return token.Kind == TokenKind.Words ? token.Text
                : new XElement(Ns + "ph", new XAttribute("id", (++id).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new XAttribute("disp", token.Text), new XAttribute("equiv", token.Text));
        }
    }

    /// <summary>The translations of an XLIFF document (the units with a target): their keys and words, the inline codes turned back.</summary>
    public static IReadOnlyList<ImportedText> Read(string xliff)
    {
        ArgumentNullException.ThrowIfNull(xliff);
        var document = XDocument.Parse(xliff);
        var result = new List<ImportedText>();
        foreach (var unit in document.Descendants().Where(e => e.Name.LocalName == "unit"))
        {
            if (unit.Attribute("id")?.Value is not { Length: > 0 } key)
            {
                continue;
            }
            var target = string.Concat(unit.Descendants().Where(e => e.Name.LocalName == "target").Select(Words));
            if (target.Length > 0)
            {
                result.Add(new ImportedText(key, target));
            }
        }
        return result;
    }

    private static string Words(XElement target) => string.Concat(target.Nodes().Select(n => n switch
    {
        XText t => t.Value,
        XElement { Name.LocalName: "ph" } ph => ph.Attribute("equiv")?.Value ?? ph.Attribute("disp")?.Value ?? "",
        XElement e => Words(e),
        _ => "",
    }));
}

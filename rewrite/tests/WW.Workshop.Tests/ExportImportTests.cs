using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>The whole-file export and import: JSON, CSV and XLIFF round trips, an AI chat's answer, and the review rules (a reviewed text is kept, Undo).</summary>
// new: tests of WW.Workshop.Text.TextExport, TextImport and TextXliff
public sealed class ExportImportTests : IDisposable
{
    private static readonly (string Key, string Words)[] Words =
    [
        ("str:10", "Hallo { $arg0 }, du hast { $arg1 } Münzen, \"viele\"."),
        ("msg:3", "Die Tür geht auf.<br>Ein kalter Wind weht.<page>"),
        ("npc:5/0", "Seid gegrüßt! Fragt mich nach dem ~Turm~."),
        ("ww:menus.main.quit", "Beenden"),
        ("str:11", "{\" \"}Kriegergilde, Nord"),
    ];

    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Theory]
    [InlineData("json")]
    [InlineData("csv")]
    [InlineData("xliff")]
    public void AnExportReadBackGivesTheSameWords(string format)
    {
        var source = Translated("de");
        var items = TextExport.Items(source, source.Entries, Glossary.Load(source.Folder));
        var file = format switch
        {
            "json" => TextExport.Json(source, items),
            "csv" => TextExport.Csv(source, items),
            _ => TextXliff.Write(source, items),
        };

        var read = TextImport.Read(file, "." + format);

        Assert.Equal(Words.OrderBy(w => w.Key, StringComparer.Ordinal), read.Select(r => (r.Key, r.Translation)).OrderBy(w => w.Key, StringComparer.Ordinal));
        var target = Packs.Open(_packs.Make("fr-" + format));
        var marks = ReviewMarks.Load(target.Folder);
        var result = TextImport.Apply(target, marks, read);
        Assert.Equal(Words.Length, result.Imported.Count);
        foreach (var (key, words) in Words)
        {
            Assert.Equal(words, target.FindKey(key)!.Translation);
            Assert.True(marks.Has(key));
        }
    }

    [Fact]
    public void TheExportSaysWhatToKeepAndWhere()
    {
        var project = Translated("de");
        var glossary = Glossary.Load(project.Folder);
        glossary.Set(new GlossaryTerm("tower", "Turm", "the wizard's"));
        var item = TextExport.Items(project, [project.FindKey("npc:5/0")!], glossary).Single();
        Assert.Equal("NPCs: NPC 5 · Greetings, stranger! Ask me about …", item.Where);
        Assert.Equal("Turm", Assert.Single(item.Terms).Translation);
        var str = TextExport.Items(project, [project.FindKey("str:10")!], glossary).Single();
        Assert.Equal(["{ $arg0 }", "{ $arg1 }"], str.Keep);
        Assert.Contains("$arg1: a number", str.Note, StringComparison.Ordinal);
        Assert.Contains("Wizards & Warriors translation, English → German (de)", TextExport.Json(project, [str]), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAiAnswerIsReadFromItsFencedBlock()
    {
        var project = Translated("de");
        var request = TextExport.ForAi(project, TextExport.Items(project, [project.FindKey("str:11")!], Glossary.Load(project.Folder)));
        Assert.Contains("```json", request, StringComparison.Ordinal);
        var answer = "Sure! Here it is:\n\n```json\n{ \"texts\": [ { \"key\": \"str:11\", \"translation\": \"Guilde des guerriers\" }, ] }\n```\nEnjoy.";
        Assert.Equal(new ImportedText("str:11", "Guilde des guerriers"), Assert.Single(TextImport.Read(answer)));
    }

    [Fact]
    public void AReviewedTextIsKeptUntilUsedAndUndoPutsAllBack()
    {
        var project = Packs.Open(_packs.Make("de", ("strings.ftl", "str-11 = Kriegergilde\nstr-10 = Alt { $arg0 } { $arg1 }\n")));
        var marks = ReviewMarks.Load(project.Folder);
        marks.Set("str:10", true);   // marked for review: an import may change it
        ImportedText[] texts = [new("str:11", "Gilde"), new("str:10", "Neu { $arg0 } { $arg1 }"), new("str:999", "x"), new("ww:menus.main.quit", "Beenden")];

        var result = TextImport.Apply(project, marks, texts);

        Assert.Equal("Kriegergilde", project.FindKey("str:11")!.Translation);
        Assert.Equal(("str:11", "Gilde"), Assert.Single(result.Kept));
        Assert.Equal("str:999", Assert.Single(result.NotImported).Key);
        Assert.Equal(["str:10", "ww:menus.main.quit"], result.Imported);
        TextImport.Use(project, marks, result, "str:11");
        Assert.Equal("Gilde", project.FindKey("str:11")!.Translation);

        TextImport.Undo(project, marks, result);

        Assert.Equal("Kriegergilde", project.FindKey("str:11")!.Translation);
        Assert.Equal("Alt { $arg0 } { $arg1 }", project.FindKey("str:10")!.Translation);
        Assert.Null(project.FindKey("ww:menus.main.quit")!.Translation);
        Assert.True(marks.Has("str:10"));
        Assert.False(marks.Has("str:11"));
    }

    [Fact]
    public void TheGlossaryAndTheMarksAreKeptInThePack()
    {
        var folder = _packs.Make("de");
        var glossary = Glossary.Load(folder);
        glossary.Set(new GlossaryTerm("guild", "Gilde", "a\ttab"));
        glossary.Save(folder);
        var marks = ReviewMarks.Load(folder);
        marks.Set("str:10", true);
        marks.Save(folder);

        var again = Glossary.Load(folder);
        Assert.Equal(new GlossaryTerm("guild", "Gilde", "a tab"), Assert.Single(again.Terms));
        Assert.Equal("guild", Assert.Single(again.Missed("The Guild of Warriors", "Die Zunft")).Term);
        Assert.Empty(again.Missed("The Guild of Warriors", "Die Gilde"));
        Assert.True(ReviewMarks.Load(folder).Has("str:10"));
    }

    // a pack with the words above
    private TextProject Translated(string language)
    {
        var project = Packs.Open(_packs.Make(language));
        foreach (var (key, words) in Words)
        {
            project.Set(project.FindKey(key)!, words);
        }
        return project;
    }
}

using WW.Localization;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>The text editor's model without a window: a pack opened, edited, saved, opened again and checked by the program's own pack check.</summary>
// new: tests of WW.Workshop.Text.TextProject
public sealed class TextProjectTests : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void OpenReadsTheTranslationsAndKeepsEverythingElse()
    {
        var folder = _packs.Make("de", ("strings.ftl", "str-11 = Kriegergilde\nnot-a-text = Etwas\n"), ("variables.ftl", "-hero = Recke\n"));
        var project = Packs.Open(folder);

        Assert.Equal("de", project.Language);
        Assert.Equal("Kriegergilde", project.FindKey("str:11")!.Translation);
        Assert.Null(project.FindKey("str:10")!.Translation);
        Assert.Equal(TextState.Untranslated, project.FindKey("str:10")!.State);
        Assert.Equal("not-a-text", Assert.Single(project.Others).Message.Id);
        Assert.Equal(new PackVariable("hero", "Recke", "variables.ftl"), Assert.Single(project.Variables));
        Assert.Equal("Hello { $arg0 }, you have { $arg1 } coins.", project.FindKey("str:10")!.English);
        Assert.Equal(Packs.Game.DistinctBy(t => KeyMangling.ToFluentId(t.Key)).Count(), project.Entries.Count);
    }

    [Fact]
    public void ATextWithNothingToTranslateIsDoneWithoutWords()
    {
        var project = Packs.Open(_packs.Make("de", ("strings.ftl", "str-11 = Kriegergilde\n")));
        var only = project.FindKey("str:12")!;                   // only its arguments: { $arg0 }{ $arg1 }
        Assert.True(only.NothingToTranslate);
        Assert.Null(only.Translation);
        Assert.True(only.Done);
        Assert.Equal(TextState.Translated, only.State);
        Assert.False(project.FindKey("str:10")!.Done);           // words between its arguments
        Assert.True(project.FindKey("str:11")!.Done);
        // the progress counts it done, the translated text too; the rest are to do
        var (done, all) = project.Progress([project.FindKey("str:10")!, project.FindKey("str:11")!, only]);
        Assert.Equal((2, 3), (done, all));
        // words of the translator's own are kept as any translation
        project.Set(only, "{ $arg1 }{ $arg0 }");
        Assert.Equal("{ $arg1 }{ $arg0 }", only.Translation);
    }

    [Fact]
    public void ASavedPackOpensAgainAsItWasAndLoadsInTheProgram()
    {
        var folder = _packs.Make("de", ("strings.ftl", "not-a-text = Etwas\n"));
        var project = Packs.Open(folder);
        project.Set(project.FindKey("str:10")!, "Hallo { $arg0 }, du hast { $arg1 } Münzen.");
        project.Set(project.FindKey("msg:3")!, "Die Tür geht auf.<br>Ein kalter Wind weht.<page>");
        project.Set(project.FindKey("npc:5/0")!, "Seid gegrüßt, { -hero }! Fragt mich nach dem ~Turm~.");
        project.Set(project.FindKey("lex:4")!, "Handel\n    .typed = Kaufen, Verkaufen");
        project.Set(project.FindKey("ww:menus.main.quit")!, "Beenden");
        project.SetVariable("hero", "Recke");
        project.Style = "Du-Form, knapp.";
        Assert.True(project.Dirty);
        project.Save();
        Assert.False(project.Dirty);

        var again = Packs.Open(folder);
        foreach (var entry in project.Entries)
        {
            Assert.Equal(entry.Translation, again.Find(entry.Id)!.Translation);
        }
        Assert.Equal("Recke", Assert.Single(again.Variables).Value);
        Assert.Equal("not-a-text", Assert.Single(again.Others).Message.Id);
        Assert.Equal("Du-Form, knapp.", again.Style);
        Assert.Contains("\"workshop\": \"" + WorkshopVersion.Current + "\"", File.ReadAllText(Path.Combine(folder, "pack.json")), StringComparison.Ordinal);
        // the template's layout and comments: an NPC's lines in its own file, our own words in ww.ftl
        Assert.Contains("# npc:5/0", File.ReadAllText(Path.Combine(folder, "text", "de", "npc", "005.ftl")), StringComparison.Ordinal);
        Assert.Contains("ww-menus-main-quit = Beenden", File.ReadAllText(Path.Combine(folder, "text", "de", "ww.ftl")), StringComparison.Ordinal);

        // the program's own loader reads the saved pack: the variable is filled in, the attribute is the keyword's typed words
        var files = Directory.EnumerateFiles(folder, "*.ftl", SearchOption.AllDirectories)
            .Select(f => (Path.GetRelativePath(folder, f).Replace('\\', '/'), (Func<string>)(() => File.ReadAllText(f)))).ToList();
        var pack = LanguagePack.Load("de", "Test", files);
        Assert.Empty(pack.Problems);
        Assert.Equal("Seid gegrüßt, Recke! Fragt mich nach dem ~Turm~.", pack.Localizer.Get("npc:5/0"));
        Assert.Equal("Kaufen, Verkaufen", pack.Localizer.GetAttribute("lex:4", "typed"));
    }

    [Fact]
    public void BlankWordsMakeATextUntranslatedAgain()
    {
        var project = Packs.Open(_packs.Make("de", ("strings.ftl", "str-11 = Kriegergilde\n")));
        project.Set(project.FindKey("str:11")!, "  ");
        Assert.Null(project.FindKey("str:11")!.Translation);
        Assert.False(project.FindKey("str:11")!.Done);
        Assert.Equal((project.Entries.Count(e => e.NothingToTranslate), project.Entries.Count), project.Progress());   // done: only those with no words
    }

    [Fact]
    public void TheCheckPutsItsFindingsOnTheirTexts()
    {
        var project = Packs.Open(_packs.Make("de"));
        project.Set(project.FindKey("str:10")!, "Hallo { $arg0 }!");                     // lost { $arg1 }
        project.Set(project.FindKey("msg:3")!, "Die Tür geht auf.<page>");               // a <br> fewer
        project.Set(project.FindKey("str:11")!, "Kriegergilde");
        project.Save();

        var findings = project.Check();

        var lost = project.FindKey("str:10")!;
        Assert.Equal(TextState.Problem, lost.State);
        Assert.Contains(lost.Problems, f => f.Error && f.Text.Contains("$arg1", StringComparison.Ordinal));
        Assert.Contains(project.FindKey("msg:3")!.Problems, f => !f.Error && f.Text.Contains("<br>", StringComparison.Ordinal));
        Assert.Equal(TextState.Translated, project.FindKey("str:11")!.State);
        Assert.Same(lost, project.EntryOf(lost.Problems[0]));
        Assert.True(findings.Count >= 2);
    }

    [Fact]
    public void ATextLeftInEnglishIsCountedAsSuch()
    {
        var project = Packs.Open(_packs.Make("de"));
        project.Set(project.FindKey("str:11")!, "Guild  of\nWarriors");
        project.Set(project.FindKey("mon:2.name")!, "Riesenratte");
        Assert.True(project.FindKey("str:11")!.SameAsEnglish);
        Assert.Equal(1, project.SameAsEnglish());
        Assert.False(TextEntry.IsSameAsEnglish("{ $arg0 }", "{ $arg0 }"));    // no words of its own: the same in every language
    }

    [Fact]
    public void CreateWritesAManifestTheProgramAccepts()
    {
        var folder = _packs.Folder("pt-br");
        var project = TextProject.Create(folder, "pt-BR", "Português (Brasil)", "Ana", new Packs.NoGame());
        Assert.Equal("pt-BR", project.Language);
        Assert.True(Directory.Exists(project.TextFolder));
        project.Set(project.FindKey("ww:menus.main.quit")!, "Sair");
        project.Save();
        var pack = WW.Host.Common.Packs.Pack.Read(folder, WW.Host.Common.ProductVersion.Text);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        Assert.Equal("Português (Brasil)", pack.Manifest!.Name);
        Assert.Equal(WorkshopVersion.Current, pack.Manifest.Workshop);
    }

    [Fact]
    public void TheWorkshopsOwnFilesAreNoProblemOfThePack()
    {
        var folder = _packs.Make("de", ("ww.ftl", "ww-menus-main-quit = Beenden\n"));
        var marks = ReviewMarks.Load(folder);
        marks.Set("ww:menus.main.quit", true);
        marks.Save(folder);
        var glossary = Glossary.Load(folder);
        glossary.Set(new GlossaryTerm("guild", "Gilde", ""));
        glossary.Save(folder);
        Directory.CreateDirectory(Path.Combine(GamePlay.SavesOf(folder)));
        File.WriteAllText(Path.Combine(GamePlay.SavesOf(folder), "game01.sav"), "x");

        var pack = WW.Host.Common.Packs.Pack.Read(folder, WW.Host.Common.ProductVersion.Text);

        Assert.True(pack.Usable);
        Assert.Empty(pack.Problems);
    }
}

using WW.Host.Common.Languages;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>The rest of the editor's model: the chips, the groups, the preview, Play in game's start, the pack list and the sample shelf.</summary>
// new: tests of WW.Workshop.Text
public sealed class WorkshopModelTests : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ATextSplitsIntoWordsAndChipsAndBackExactly()
    {
        const string value = "Hallo { $arg0 },<br>du hast {\"{\"}{ $arg1 }{\"}\"} Münzen.<page>";
        var tokens = TextTokens.Split(value);
        Assert.Equal(value, TextTokens.Join(tokens));
        Assert.Equal(["{ $arg0 }", "<br>", "{\"{\"}", "{ $arg1 }", "{\"}\"}", "<page>"], tokens.Where(t => t.Kind != TokenKind.Words).Select(t => t.Text));
        var (missing, unknown) = TextTokens.Compare("A { $arg0 } b { $arg1 }<br>", "A {$arg0} { $arg2 } { -hero }");
        Assert.Equal(["{ $arg1 }", "<br>"], missing);
        Assert.Equal(["{ $arg2 }"], unknown);
    }

    [Fact]
    public void TheListGroupsNpcsAndGuildmastersByTheirScripts()
    {
        var groups = new TextGroups(Packs.Open(_packs.Make("de")));
        string[] sections = [TextGroups.GameTexts, TextGroups.Npcs, TextGroups.Guildmasters, TextGroups.Names, TextGroups.OurWords, TextGroups.Screens];
        Assert.Equal(sections, groups.Sections.Select(s => s.Name));
        var npc = Assert.Single(groups.Sections[1].Groups);
        Assert.Equal("NPC 5 · Greetings, stranger! Ask me about …", npc.Title);
        Assert.Equal(["npc:5/0", "npc:5/1", "kw:5/0"], npc.Entries.Select(e => e.Key));
        Assert.Equal("Guildmaster 3 · Thalia", Assert.Single(groups.Sections[2].Groups).Title);
        Assert.Contains(groups.Sections[3].Groups, g => g.Title == "Items" && g.Entries.Count == 2);
        Assert.Contains(groups.Sections[4].Groups, g => g.Title == "Menus");
        Assert.Contains(groups.Sections[4].Groups, g => g.Title == "Tooltips");
    }

    [Fact]
    public void ThePreviewShowsTheTextAsTheGameWould()
    {
        var project = Packs.Open(_packs.Make("de", ("variables.ftl", "-hero = Recke\n")));
        var entry = project.FindKey("str:10")!;
        Assert.Equal("Hallo Name, 99 Münzen {", TextPreview.GameText("Hallo { $arg0 }, { $arg1 } Münzen {\"{\"}", entry.Template, []));
        Assert.Equal("Tür@Wind]Recke", TextPreview.GameText("Tür<br>Wind<page>{ -hero }\n    .typed = x", entry.Template, project.Variables));

        var picture = new TextPreview(new Packs.NoGame()).Draw(project.FindKey("msg:3")!, "Die Tür geht auf.<br>Ein kalter Wind weht über das weite Land.<page>", hd: false);

        Assert.Equal(picture.Width * picture.Height * 4, picture.Rgba.Length);
        Assert.Equal(["Die Tür geht auf.", "Ein kalter Wind weht über das weite Land.", ""], picture.Lines);
        Assert.True(picture.Hd);                       // a letter past the game's fonts' 128 draws in HD, as in the game
        Assert.Equal("", picture.Lacking);
        Assert.True(picture.Measured > 0);
        Assert.Contains(picture.Rgba.Chunk(4), p => p[0] > 200);   // some ink
    }

    [Fact]
    public void PlayInGameStartsTheGameWithThePackAndItsOwnSaves()
    {
        var pack = _packs.Make("de");
        Assert.Equal("WizardsAndWarriorsEnhanced", GamePlay.ProgramName);
        var start = GamePlay.Start(Path.Combine(_packs.Folder("program"), GamePlay.ProgramFile), pack, @"C:\Games\Wizards and Warriors");
        Assert.Equal(["--language-pack", Path.GetFullPath(pack), "--saves", Path.Combine(Path.GetFullPath(pack), ".workshop", "saves"), "--no-launcher",
            "--game", @"C:\Games\Wizards and Warriors"], start.ArgumentList);
        Assert.Equal(["--language-pack", Path.GetFullPath(pack), "--saves", Path.GetFullPath(GamePlay.SavesOf(pack)), "--no-launcher"], GamePlay.Arguments(pack, null));
        Assert.Null(GamePlay.Version(Path.Combine(_packs.Folder("none"), GamePlay.ProgramFile)));
        Assert.True(WorkshopVersion.IsOlderGame("1.0.2"));
        Assert.False(WorkshopVersion.IsOlderGame("1.1.0-rc1"));
        Assert.False(WorkshopVersion.IsOlderGame("not a version"));
    }

    [Fact]
    public void TheWorkshopFindsTheGameProgramAboveItsFolder()
    {
        var game = _packs.Folder("game");
        var workshop = Path.Combine(game, GamePlay.WorkshopFolderName);
        Directory.CreateDirectory(workshop);
        Assert.Equal(Path.GetFullPath(workshop), GamePlay.ProgramFolder(workshop));
        File.WriteAllText(Path.Combine(game, GamePlay.ProgramFile), "");
        Assert.Equal(Path.GetFullPath(game), GamePlay.ProgramFolder(workshop + Path.DirectorySeparatorChar));
        Assert.Equal(Path.Combine(game, "packs", "languages"), GamePlay.LanguagesFolder(game));
    }

    [Fact]
    public void ThePackListShowsEachPackOnceAndASampleCopies()
    {
        var de = _packs.Make("de", ("ww.ftl", "ww-menus-main-quit = Beenden\nww-menus-main-load = Laden\n"));
        var fr = _packs.Make("fr");
        Directory.CreateDirectory(_packs.Folder("not-a-pack"));

        var list = PackList.Find([Path.GetDirectoryName(de)!], [fr, de]);

        Assert.Equal(2, list.Count);
        Assert.Equal(2, list.Single(p => p.Language == "de").Translated);
        Assert.Equal("Test fr", list.Single(p => p.Language == "fr").Name);
        var copy = _packs.Folder("mine");
        PackList.Copy(de, copy);
        Assert.Equal(2, PackList.Summary(copy)!.Translated);
        Assert.Throws<IOException>(() => PackList.Copy(de, copy));
    }

    [Fact]
    public void ThePackListNamesAPacksPictures()
    {
        var pack = _packs.Make("ru");
        Assert.Empty(PackList.Summary(pack)!.Pictures);
        Directory.CreateDirectory(Path.Combine(pack, "textures", "config"));
        File.WriteAllBytes(Path.Combine(pack, "textures", "config", "CFG_GFX.png"), [0]);
        File.WriteAllBytes(Path.Combine(pack, "textures", "exit_up.png"), [0]);
        File.WriteAllText(Path.Combine(pack, "textures", "notes.txt"), "");
        Assert.Equal(["config/cfg_gfx", "exit_up"], PackList.Summary(pack)!.Pictures);
    }

    [Fact]
    public void APackMadeForAnOlderVersionShowsTheTextsAddedSince()
    {
        var project = Packs.Open(_packs.MakeFor("1.1", "fr", ("ww.ftl", "ww-mp-wizard-next = Suivant\n")));
        Assert.Equal("1.1", project.MadeFor);
        var next = project.FindKey("ww:mp.wizard.next")!;
        Assert.Equal("1.2.0", next.NewIn);
        Assert.True(next.Done);
        Assert.Null(project.FindKey("ww:menus.main.quit")!.NewIn);
        Assert.Contains("ww:mp.room.chat", project.NewTexts.Select(e => e.Key));
        Assert.Contains(" · ", next.Template.Comment, StringComparison.Ordinal);
        var groups = new TextGroups(project);
        Assert.Equal("New since 1.1", groups.Sections[0].Name);
        Assert.Contains(groups.Sections[0].Groups, g => g.Title == "Multiplayer");
        Assert.Contains(groups.Sections[0].Groups, g => g.Title == "Subtitles");
        var summary = PackList.Summary(project.Folder)!;
        Assert.Equal("1.1", summary.MadeFor);
        Assert.Equal(TextHistory.NewSince("1.1").Count - 1, summary.NewToDo);
        // saved with a text new to it still to do, it stays made for 1.1; with all of them done, it is made for this version
        project.Save();
        Assert.Equal("1.1", project.Base);
        foreach (var entry in project.NewTexts.Where(e => !e.Done))
        {
            project.Set(entry, "x");
        }
        project.Save();
        Assert.Equal(TextHistory.BaseFor(WW.Host.Common.ProductVersion.Text), project.Base);
        Assert.Empty(project.NewTexts);
        // a pack made now has seen them all
        Assert.Empty(Packs.Open(_packs.Make("de")).NewTexts);
        Assert.Equal(0, PackList.Summary(_packs.Make("it"))!.NewToDo);
    }

    [Fact]
    public void APacksPicturesAndSubtitlesShowWhatItHasAndStartFromTheGame()
    {
        var folder = _packs.MakeFor("1.1", "pl");
        Directory.CreateDirectory(Path.Combine(folder, "textures"));
        File.WriteAllBytes(Path.Combine(folder, "textures", "mpc.png"), [0]);
        var pictures = PackExtras.Pictures(folder, "1.1");
        Assert.True(pictures.Single(p => p.Picture.File == "MPC.BMP") is { InPack: true, IsNew: true });
        Assert.True(pictures.Single(p => p.Picture.File == "config/cfg_gfx.bmp") is { InPack: false, IsNew: false });
        Assert.All(PackExtras.Pictures(folder, "1.2.0"), p => Assert.False(p.IsNew));
        // no game: no picture, no template; a file the pack has is kept
        Assert.False(PackExtras.StartPicture(folder, WordedPictures.All[0], new Packs.NoGame()));
        Assert.True(PackExtras.StartPicture(folder, WordedPictures.All.Single(p => p.File == "MPC.BMP"), new Packs.NoGame()));
        Assert.Contains("not in the game folder", PackExtras.StartSubtitles(folder, "intro", new Packs.NoGame()), StringComparison.Ordinal);
        Assert.Contains("not a narrated movie", PackExtras.StartSubtitles(folder, "ending3", new Packs.NoGame()), StringComparison.Ordinal);
        Assert.All(PackExtras.Subtitles(folder), s => Assert.False(s.InPack));
        // the cues saved with an empty one, read back, counted
        PackExtras.SaveCues(folder, "ending2", [(1000, 2000, []), (2500, 4000, ["Mot"])]);
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,000\n\n2\n00:00:02,500 --> 00:00:04,000\nMot\n\n", File.ReadAllText(PackExtras.SubtitleFile(folder, "ending2")));
        Assert.True(PackExtras.Subtitles(folder).Single(s => s.Movie == "ending2") is { InPack: true, Cues: 2, Written: 1 });
        Assert.Equal("the pack has subtitles/ending2.srt already", PackExtras.StartSubtitles(folder, "ending2", new Packs.NoGame()));
        Assert.Equal(["--play-movie", "ending2", "--from", "2.5", "--language-pack", Path.GetFullPath(folder), "--game", "G"], PackExtras.MovieArguments(folder, "ending2", 2500, "G"));
    }

    [Fact]
    public void EverySampleOfTheShelfLoadsAndPassesTheCheck()
    {
        var shelf = PackList.SamplesFolder(AppContext.BaseDirectory);
        var samples = PackList.Find([shelf], []);
        Assert.Equal(["de", "fr", "ru"], samples.Select(s => s.Language).Order());
        foreach (var sample in samples)
        {
            var copy = _packs.Folder("sample-" + sample.Language);
            PackList.Copy(sample.Folder, copy);
            var project = Packs.Open(copy);
            Assert.Empty(project.Others);
            Assert.Equal(sample.Translated, project.Entries.Count(e => e.Translation is not null));
            Assert.Empty(project.Check());
        }
    }

    [Fact]
    public void TheLanguagesListFindsByAnyName()
    {
        Assert.Equal("de", Languages.Find("deutsch")[0].Tag);
        Assert.Equal("ru", Languages.Find("Russian")[0].Tag);
        Assert.True(Languages.IsWellFormed("sr-Latn"));
        Assert.False(Languages.IsWellFormed("not a tag"));
        Assert.Equal(LanguagePreview.DefaultFont, "dialog");
    }
}

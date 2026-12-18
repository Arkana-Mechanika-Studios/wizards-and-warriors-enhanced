using Avalonia.Controls;
using Avalonia.Headless;
using WW.Host.Common;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// Pictures of the Workshop over a real game and a real pack, for a report: written only when <c>WW_WORKSHOP_SHOTS</c> names a folder,
/// <c>WW_WORKSHOP_SHOTS_GAME</c> a game folder and <c>WW_WORKSHOP_SHOTS_PACK</c> a pack to copy (else the test does nothing). The pack is copied into a
/// made-up program folder's packs (never changed in place); the start page with the packs and the shelf, the editor at a text with arguments and breaks,
/// and the dialogs. The pictures stay outside the repository (they show the game's text).
/// </summary>
// new: a report's before and after pictures of the Workshop's look
public sealed class WorkshopGameShots : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void TheGamePagesAreDrawnWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS") is not { Length: > 0 } folder
            || Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS_GAME") is not { Length: > 0 } game
            || Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS_PACK") is not { Length: > 0 } source)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        WorkshopWindowTests.Run(() =>
        {
            // a program folder with a stand-in program, its packs: the real pack's copy and a small French one
            var (places, settings) = _packs.Workshop();
            File.WriteAllText(places.GameProgram, "");
            var pack = Path.Combine(places.LanguagesFolder, Path.GetFileName(Path.TrimEndingDirectorySeparator(source)));
            PackList.Copy(source, pack);
            var french = _packs.Make("fr", ("ww.ftl", "ww-menus-main-quit = Quitter\n"));
            PackList.Copy(french, Path.Combine(places.LanguagesFolder, "fr"));
            settings.Opened(pack);

            Shoot(new WorkshopWindow(places, settings, ["--game", game]), Path.Combine(folder, "start.png"));

            var window = new WorkshopWindow(places, settings, ["--game", game, pack]);
            var editor = window.Editor!;
            // a text with arguments and breaks (else breaks), the English's words as its own when it has none
            bool Has(TextEntry e, string code) => e.English.Contains(code, StringComparison.Ordinal);
            var all = editor.Project.Entries;
            if ((all.FirstOrDefault(e => Has(e, "{ $") && Has(e, "<br>")) ?? all.FirstOrDefault(e => Has(e, "<br>"))) is { } chips)
            {
                if (chips.Translation is null)
                {
                    editor.Project.Set(chips, chips.English);
                }
                editor.Select(chips);
            }
            Shoot(window, Path.Combine(folder, "editor.png"));

            var project = TextProject.Open(pack, new DirectoryGameFiles(game));
            var marks = ReviewMarks.Load(pack);
            // four texts set, one with a code left out, two kept (reviewed), a key no text has
            var fresh = project.Entries.Where(e => e.Translation is null && e.English.Length > 20).Take(4).Select(e => new ImportedText(e.Key, "· " + e.English)).ToList();
            var broken = project.Entries.First(e => e.Translation is null && e.English.Contains("{ $", StringComparison.Ordinal));
            var texts = fresh.Append(new ImportedText(broken.Key, "·"))
                .Concat(project.Entries.Where(e => e.Translation is not null).Take(2).Select(e => new ImportedText(e.Key, e.Translation + " ·")))
                .Append(new ImportedText("no:such.key", "x")).ToList();
            var result = TextImport.Apply(project, marks, texts);
            Shoot(new ImportSummaryWindow(project, marks, result, "ru-texts.json", _ => { }), Path.Combine(folder, "import-summary.png"));
            Shoot(new NewPackDialog(places.LanguagesFolder, "Camille"), Path.Combine(folder, "new-pack.png"));
            Shoot(new ExportDialog("The narration"), Path.Combine(folder, "export.png"));

            // v18a: a pack made for 1.1 (the start page's count, the editor's New section), the pictures with words, the subtitles from the timing template
            var older = Path.Combine(places.LanguagesFolder, "older");
            PackList.Copy(source, older);
            var manifest = Path.Combine(older, "pack.json");
            File.WriteAllText(manifest, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(manifest), "\"base\"\\s*:\\s*\"[^\"]*\"", "\"base\": \"1.1\""));
            settings.Opened(older);
            Shoot(new WorkshopWindow(places, settings, ["--game", game]), Path.Combine(folder, "start-older-pack.png"));
            var olderWindow = new WorkshopWindow(places, settings, ["--game", game, older]);
            if (olderWindow.Editor!.Project.NewTexts.FirstOrDefault(e => e.Key.StartsWith("ww:mp.", StringComparison.Ordinal)) is { } first)
            {
                olderWindow.Editor.Select(first);
            }
            Shoot(olderWindow, Path.Combine(folder, "editor-new-since.png"));
            var olderProject = TextProject.Open(older, new DirectoryGameFiles(game));
            Shoot(new PicturesDialog(olderProject, new DirectoryGameFiles(game), true, _ => { }), Path.Combine(folder, "pictures.png"));
            PackExtras.StartPicture(older, WW.Host.Common.Languages.WordedPictures.All.Single(p => p.File == "NOTREADY.BMP"), new DirectoryGameFiles(game));
            Shoot(new PicturesDialog(olderProject, new DirectoryGameFiles(game), true, _ => { }), Path.Combine(folder, "pictures-started.png"));
            Shoot(new SubtitlesDialog(olderProject, new DirectoryGameFiles(game), true, (_, _) => null), Path.Combine(folder, "subtitles-none.png"));
            Assert.Null(PackExtras.StartSubtitles(older, "intro", new DirectoryGameFiles(game)));
            Shoot(new SubtitlesDialog(olderProject, new DirectoryGameFiles(game), true, (_, _) => null), Path.Combine(folder, "subtitles-template.png"));
            File.Copy(PackExtras.SubtitleFile(older, "intro"), Path.Combine(folder, "intro-template.srt"), overwrite: true);
        });
    }

    // the window drawn into a PNG, then closed
    private static void Shoot(Window window, string file)
    {
        window.Show();
        window.CaptureRenderedFrame()?.Save(file);
        window.Close();
    }
}

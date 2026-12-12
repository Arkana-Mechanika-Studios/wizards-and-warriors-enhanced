using System.Runtime.CompilerServices;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless;
using WW.Host.Common;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The pictures of the project's design notes: written only when <c>WW_WORKSHOP_SHOTS</c> names a folder and <c>WW_WORKSHOP_SHOTS_GAME</c> a game folder, and <c>WW_WORKSHOP_SHOTS_HOME</c> (optional) the game program's folder, whose path the pictures show (else the
/// test does nothing). The pack is a made-up French one (<c>DocShots/demo-fr.tsv</c>: keys and our own French words, none of the game's text) over the
/// game's English, kept in a made-up program folder; the pictures show the game's English, so they stay out of the repository's tests and go to the docs.
/// </summary>
// new: the Workshop's public page and its pictures
public sealed class WorkshopDocShots : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ThePagesOfTheWorkshopPageAreDrawnWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS") is not { Length: > 0 } folder
            || Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS_GAME") is not { Length: > 0 } game)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        WorkshopWindowTests.Run(() =>
        {
            var (places, settings) = Environment.GetEnvironmentVariable("WW_WORKSHOP_SHOTS_HOME") is { Length: > 0 } home ? Workshop(home) : _packs.Workshop();
            Directory.CreateDirectory(places.ProgramFolder);
            File.WriteAllText(places.GameProgram, "");
            var pack = Path.Combine(places.LanguagesFolder, "fr");
            Directory.CreateDirectory(Path.Combine(pack, "text", "fr"));
            File.WriteAllText(Path.Combine(pack, "pack.json"), "{ \"language\": \"fr\", \"name\": \"Français\", \"author\": \"Camille\" }\n", new UTF8Encoding(false));
            var project = TextProject.Open(pack, new DirectoryGameFiles(game));
            var demo = File.ReadAllLines(Path.Combine(SourceFolder(), "DocShots", "demo-fr.tsv"), Encoding.UTF8).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => p[1]);
            foreach (var entry in project.Entries.Where(e => demo.ContainsKey(e.Key)))
            {
                project.Set(entry, demo[entry.Key]);
            }
            project.Save();
            settings.Opened(pack);
            // a text of the editor's own project chosen in the shown window
            void Choose(TextEditorView editor, string key)
            {
                editor.Select(editor.Project.FindKey(key)!);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            }

            Shoot(new WorkshopWindow(places, settings, ["--game", game]), Path.Combine(folder, "start.png"));

            // the editor at a text with an argument, in the string table's group of its screen
            var window = new WorkshopWindow(places, settings, ["--game", game, pack]);
            var editor = window.Editor!;
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Choose(editor, "str:2712");
            Shoot(window, Path.Combine(folder, "editor-preview.png"), close: false);

            // the people's lines: one person's, under the first words they say (the game's texts folded so the NPCs show)
            editor.Toggle("Game texts");
            Choose(editor, "npc:5/3");
            Shoot(window, Path.Combine(folder, "editor-people.png"), close: false);

            // the pack check, after the game's own check of the pack: the texts with a problem are marked and counted on the button
            window.Check().GetAwaiter().GetResult();
            typeof(TextEditorView).GetMethod("Filter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(editor, [4]); // the filter Problems
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Choose(editor, "lex:2");
            Shoot(window, Path.Combine(folder, "check.png"));

            // an import: texts from an AI's answer or a translator's file, each set marked for review
            var reread = TextProject.Open(pack, new DirectoryGameFiles(game));
            var marks = ReviewMarks.Load(pack);
            var texts = new List<ImportedText>
            {
                new("npc:5/14", "Plouf, plouf, plouf !"),
                new("npc:5/15", "Ma pauvre ~clé~..."),
                new("npc:5/16", "Elle est tombée dans l'eau."),
                new("gm:1/4", "Voici cinquante pièces d'or et cinquante points d'expérience pour cinq crânes..."),
                new("gm:1/6", "L'Hôtel de ville offre toujours une prime pour ces morts-vivants maudits..."),
                new("str:2702", "Dégâts { $arg0 }"),
                new("talk:0/5", reread.Entries.First(e => e.Key == "talk:0/5").Translation + " !"),
                new("no:such.key", "x"),
            };
            var result = TextImport.Apply(reread, marks, texts);
            Shoot(new ImportSummaryWindow(reread, marks, result, "fr-texts.json", _ => { }), Path.Combine(folder, "import-summary.png"));
        });
    }

    // a Workshop beside a game program in a folder of the picture's choosing (so that no path of this machine shows), its settings apart
    private (WorkshopPlaces Places, WorkshopSettings Settings) Workshop(string program) =>
        (new WorkshopPlaces(AppContext.BaseDirectory, program) { FindGame = _ => null }, WorkshopSettings.Load(Path.Combine(_packs.Folder("settings"), "settings.json")));

    // this file's folder (the demo texts sit beside it, in the repository)
    private static string SourceFolder([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    // the window drawn into a PNG, then closed
    private static void Shoot(Window window, string file, bool close = true)
    {
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Save(file);
        if (close)
        {
            window.Close();
        }
    }
}

using System.Text;
using WW.Runner.Assets;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

// new: the packs the Workshop's tests edit: a folder each in the temporary folder, and a game of a few made-up texts (no game bytes)
internal sealed class Packs : IDisposable
{
    /// <summary>A made-up game: a few keys of every kind with English of our own (never the game's words), and our own words as the program has them.</summary>
    public static readonly IReadOnlyList<(string Key, string English)> Game =
    [
        ("str:10", "Hello %s, you have %d coins."),
        ("str:11", "Guild of Warriors"),
        ("str:12", "%s%s"),
        ("msg:3", "The door opens.@A cold wind blows.]"),
        ("talk:2/1", "I am $, and I am ready."),
        ("lex:4", "Trade"),
        ("npc:5/0", "Greetings, stranger! Ask me about the ~tower~."),
        ("npc:5/1", "The tower is old."),
        ("kw:5/0", "tower"),
        ("gm:3/0", "Welcome to my guild."),
        ("gmname:3", "Thalia"),
        ("item:7.name", "Long sword"),
        ("item:7.unid", "Sword"),
        ("mon:2.name", "Giant rat"),
        .. WW.Host.Common.Languages.LanguageTools.English(new NoGame()),
    ];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ww-workshop-tests", Guid.NewGuid().ToString("N"));

    /// <summary>A new folder for a pack (not made).</summary>
    public string Folder(string name = "de") => Path.Combine(_root, name);

    /// <summary>
    /// A pack of <paramref name="language"/> with these files (path from its language folder, text), made for the newest version the text history lists (no
    /// text new to it; <see cref="MakeFor"/> an older one).
    /// </summary>
    public string Make(string language, params (string File, string Text)[] files) =>
        MakeFor(WW.Host.Common.Languages.TextHistory.Versions[^1].Version, language, files);

    /// <summary>A pack of <paramref name="language"/> made for the version <paramref name="version"/> (its "base"; null: none), with these files.</summary>
    public string MakeFor(string? version, string language, params (string File, string Text)[] files)
    {
        var folder = Folder(language);
        Directory.CreateDirectory(Path.Combine(folder, "text", language));
        var made = version is null ? "" : $", \"base\": \"{version}\"";
        File.WriteAllText(Path.Combine(folder, "pack.json"), $"{{ \"language\": \"{language}\", \"name\": \"Test {language}\"{made} }}\n");
        foreach (var (file, text) in files)
        {
            var path = Path.Combine(folder, "text", language, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
        return folder;
    }

    /// <summary>
    /// A Workshop in its own folder beside the test's (its shelf the one the build copied), the game's program folder made (no program in it), no game
    /// folder found, the settings apart.
    /// </summary>
    public (WorkshopPlaces Places, WorkshopSettings Settings) Workshop()
    {
        var program = Folder("program");
        Directory.CreateDirectory(program);
        return (new WorkshopPlaces(AppContext.BaseDirectory, program) { FindGame = _ => null }, WorkshopSettings.Load(Path.Combine(Folder("settings"), "settings.json")));
    }

    /// <summary>The pack in <paramref name="folder"/> over the made-up game.</summary>
    public static TextProject Open(string folder) => TextProject.Open(folder, new NoGame(), Game);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    // new: no game folder: the preview and the check measure without the game's fonts
    internal sealed class NoGame : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}

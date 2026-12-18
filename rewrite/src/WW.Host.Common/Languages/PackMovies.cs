using System.Text;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Movies;

namespace WW.Host.Common.Languages;

/// <summary>
/// A language pack's side of the movies: its subtitles (<c>subtitles/intro.srt</c>, <c>ending1.srt</c> ...: SubRip, by
/// the movie's name) and its movies (<c>movies/intro.bik</c>, <c>movies/book.bik</c>: the game's file names), each played in place of the game's while the
/// pack is the chosen language. A run reads the subtitles whole and a movie's head when the pack is loaded; a file it cannot use is left out with a line
/// in the log, and the game's movie plays without it. The check (<see cref="Check"/>) reads every movie's frames.
/// </summary>
// new: not in the original (GitHub issue #1: subtitles and a dubbed intro in a language pack)
internal sealed class PackMovies
{
    /// <summary>The folder of a pack's subtitles.</summary>
    public const string SubtitleFolder = "subtitles/";

    /// <summary>The folder of a pack's movies.</summary>
    public const string MovieFolder = "movies/";

    private readonly IReadOnlyDictionary<string, Subtitles> _subtitles;
    private readonly IReadOnlyDictionary<string, Func<Stream>> _movies;

    private PackMovies(IReadOnlyDictionary<string, Subtitles> subtitles, IReadOnlyDictionary<string, Func<Stream>> movies)
    {
        (_subtitles, _movies) = (subtitles, movies);
    }

    /// <summary>No subtitles and no movies (the English, or a pack without them).</summary>
    public static PackMovies None { get; } = new(new Dictionary<string, Subtitles>(), new Dictionary<string, Func<Stream>>());

    /// <summary>The movies the pack has subtitles for, by name.</summary>
    public IReadOnlyCollection<string> Subtitled => [.. _subtitles.Keys];

    /// <summary>The pack's movie files (<c>intro.bik</c>, <c>book.bik</c>) that play in place of the game's.</summary>
    public IReadOnlyCollection<string> Replaced => [.. _movies.Keys];

    /// <summary>The subtitles of the movie <paramref name="name"/> (<see cref="MoviePlayer.Names"/>), or null: the pack has none for it.</summary>
    public Subtitles? SubtitlesOf(string name) => _subtitles.GetValueOrDefault(name);

    /// <summary>
    /// The movie <paramref name="name"/> (<see cref="MoviePlayer.Names"/>) to play: the pack's file when it has one that opens, else the game's from
    /// <paramref name="game"/> (the log says why the pack's was passed over); null with <paramref name="problem"/> when neither can be played.
    /// </summary>
    public MoviePlayer? Open(string name, IGameFiles game, Action<string> report, out string? problem)
    {
        var (file, track) = MoviePlayer.Of(name) ?? throw new ArgumentException($"no movie is called {name}", nameof(name));
        var key = Path.GetFileName(file);
        problem = null;
        if (_movies.TryGetValue(key, out var stream))
        {
            try
            {
                if (MoviePlayer.Open(stream(), MovieFolder + key, game, track, out var why) is { } pack)
                {
                    report($"movie: {name} plays the language pack's {MovieFolder}{key}");
                    return pack;
                }
                report($"movie: the language pack's {MovieFolder}{key} is not played ({why}): the game's {file} plays");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                report($"movie: the language pack's {MovieFolder}{key} is not played ({e.Message}): the game's {file} plays");
            }
        }
        return MoviePlayer.Open(game, file, track, out problem);
    }

    /// <summary>
    /// The pack's subtitles and movies as a run reads them (<paramref name="manifest"/>'s capabilities <c>subtitles</c> and <c>movies</c>): each subtitle file
    /// read and kept unless it has an error, each movie's head read and kept unless the reader refuses it; what is left out goes to <paramref name="report"/>.
    /// </summary>
    public static PackMovies Read(PackFiles files, PackManifest manifest, Action<string> report)
    {
        var subtitles = new Dictionary<string, Subtitles>(StringComparer.Ordinal);
        var movies = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, name) in manifest.Capabilities.Contains("subtitles") ? SubtitleFiles(files) : [])
        {
            var read = Read(files, file, name, out var why);
            if (read is { Broken: false })
            {
                subtitles[name] = read;
                continue;
            }
            report($"movie: the language pack's {file} is not used ({why ?? read!.Findings.First(f => f.Error).ToString()}): {name} plays without subtitles");
        }
        foreach (var (file, key) in manifest.Capabilities.Contains("movies") ? MovieFiles(files) : [])
        {
            try
            {
                if (MoviePlayer.Refusal(files.Read(file, 4)) is { } refused)
                {
                    report($"movie: the language pack's {file} is not played ({refused}): the game's plays");
                    continue;
                }
                movies[key] = () => files.OpenRead(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                report($"movie: the language pack's {file} is not played (it cannot be read: {e.Message}): the game's plays");
            }
        }
        return subtitles.Count == 0 && movies.Count == 0 ? None : new PackMovies(subtitles, movies);
    }

    /// <summary>
    /// The check's look at the pack's subtitles and movies (<c>--check-pack</c>, <c>--check-language-pack</c>
    /// "The check"): a file no movie plays is a warning; a subtitle file's error refuses the pack, its warnings are warnings (a cue that takes more than three
    /// lines on a 640 x 480 window in <paramref name="fonts"/> too); a movie the reader refuses, or (with the game folder <paramref name="game"/>) whose
    /// frames do not all decode, refuses the pack; a <c>book.bik</c> without the sound track an ending plays is a warning. <paramref name="notes"/> gets
    /// each movie's size, rate and length.
    /// </summary>
    public static List<PackProblem> Check(PackFiles files, PackManifest manifest, FontSet fonts, IGameFiles? game, List<string> notes)
    {
        var problems = new List<PackProblem>();
        foreach (var file in manifest.Capabilities.Contains("subtitles") ? files.Files.Where(IsSubtitles) : [])
        {
            var name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            if (MoviePlayer.Of(name) is null)
            {
                problems.Add(new(false, $"{file}: no movie is called {name} ({string.Join(", ", MoviePlayer.Names)}): nothing plays it"));
                continue;
            }
            if (Read(files, file, name, out var why) is not { } read)
            {
                problems.Add(new(true, why!));
                continue;
            }
            problems.AddRange(read.Findings.Select(f => new PackProblem(f.Error, $"{f.Where}: {f.Text}")));
            problems.AddRange(read.Cues.Where(c => c.Lines.Count <= Subtitles.MostLines)
                .Select(c => (Cue: c, Lines: SubtitleLayout.LineCount(fonts, c.Lines, CheckWidth, CheckHeight)))
                .Where(c => c.Lines > Subtitles.MostLines)
                .Select(c => new PackProblem(false, $"{file}:{c.Cue.Line}: the cue takes {c.Lines} lines on a 640 x 480 window: more than {Subtitles.MostLines} cover the picture")));
        }
        var decoding = Decoding(game, manifest, notes);
        foreach (var file in manifest.Capabilities.Contains("movies") ? files.Files.Where(IsMovie) : [])
        {
            var key = Path.GetFileName(file).ToLowerInvariant();
            if (key is not ("intro.bik" or "book.bik"))
            {
                problems.Add(new(false, $"{file}: the game has no movie of that name (intro.bik, book.bik): nothing plays it"));
                continue;
            }
            (string? Facts, IReadOnlyList<uint> Tracks, string? Problem) result;
            try
            {
                result = MoviePlayer.Check(files.OpenRead(file), file, decoding);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add(new(true, $"{file} cannot be read ({e.Message})"));
                continue;
            }
            if (result.Facts is { } facts)
            {
                notes.Add($"{file}: {facts}{(decoding is null ? "" : ", every frame decoded")}");
            }
            if (result.Problem is { } problem)
            {
                problems.Add(new(true, $"{file} cannot be played: {problem}"));
                continue;
            }
            if (decoding is null)
            {
                problems.Add(new(false, $"{file}: its frames were not checked (no game folder: give one with --game DIR)"));
            }
            problems.AddRange(Silent(file, key, result.Tracks));
        }
        return problems;
    }

    // the check's window for the lines a cue takes: the smallest the game has
    private const int CheckWidth = 640, CheckHeight = 480;

    // a book.bik's endings without their sound track (the third has none in the game's either: no warning)
    private static IEnumerable<PackProblem> Silent(string file, string key, IReadOnlyList<uint> tracks) => key != "book.bik" ? []
        : new[] { 1, 2 }.Where(ending => !tracks.Contains((uint)MoviePlayer.Of(MoviePlayer.EndingName(ending))!.Value.Track))
            .Select(ending => new PackProblem(false, $"{file} has no sound track {ending - 1}: ending {ending} will be silent"));

    // the game folder whose player decodes the movies' frames, or null (with a note) when there is no game folder or no player in it
    private static IGameFiles? Decoding(IGameFiles? game, PackManifest manifest, List<string> notes)
    {
        if (game is null || !manifest.Capabilities.Contains("movies"))
        {
            return null;
        }
        if (MoviePlayer.PlayerProblem(game) is { } problem)
        {
            notes.Add($"the movies' frames are not checked: {problem}");
            return null;
        }
        return game;
    }

    // a subtitle file read, or null with why (it cannot be read)
    private static Subtitles? Read(PackFiles files, string file, string name, out string? why)
    {
        why = null;
        try
        {
            return Subtitles.Read(name, file, Encoding.UTF8.GetString(files.Read(file)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            why = $"{file} cannot be read ({e.Message})";
            return null;
        }
    }

    // the pack's subtitle files of a movie the game plays, with the movie's name
    private static IEnumerable<(string File, string Name)> SubtitleFiles(PackFiles files) => files.Files.Where(IsSubtitles)
        .Select(f => (f, Path.GetFileNameWithoutExtension(f).ToLowerInvariant())).Where(f => MoviePlayer.Of(f.Item2) is not null);

    // the pack's movie files of a name the game plays, with the name
    private static IEnumerable<(string File, string Key)> MovieFiles(PackFiles files) => files.Files.Where(IsMovie)
        .Select(f => (f, Path.GetFileName(f).ToLowerInvariant())).Where(f => f.Item2 is "intro.bik" or "book.bik");

    private static bool IsSubtitles(string file) => PackCapabilities.Find("subtitles")!.Holds(file) && file.LastIndexOf('/') == SubtitleFolder.Length - 1;

    private static bool IsMovie(string file) => PackCapabilities.Find("movies")!.Holds(file) && file.LastIndexOf('/') == MovieFolder.Length - 1;
}

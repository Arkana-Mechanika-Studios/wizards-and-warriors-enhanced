using System.Diagnostics;
using System.Globalization;
using WW.Host.Common.Languages;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Movies;

namespace WW.Host.Common;

/// <summary>
/// The tool run <c>--play-movie intro|ending1|ending2|ending3 [--from TIME] [--shot-at TIME FILE]...</c>: one
/// movie played with the chosen language pack (<c>--language-pack</c>, else the setting) and its subtitles (unless the setting turns them off), then the
/// program ends. With <c>--shot-at</c> no window opens and no sound plays: the movie is decoded to each time and its picture, subtitle included, written
/// to the PNG file (the settings' window size and renderer; <c>--renderer cpu</c> the software canvas). Without it the movie plays in a window with its sound
/// from <c>--from</c> until it ends or a key or a click leaves it. A tool run, not a recording: it may read a pack. Times: seconds, <c>M:SS.fff</c> or
/// <c>H:MM:SS.fff</c>.
/// </summary>
// new: not in the original; a translator's and the tests' way to see a movie's subtitles and a pack's movie
internal static class MovieRun
{
    /// <summary>The exit code of a movie played (or its pictures written).</summary>
    public const int Played = 0;

    /// <summary>The exit code of a run that played nothing (no such movie, no game, a time that cannot be read).</summary>
    public const int NotPlayed = 2;

    private const uint TurnMs = 2;                      // the window's rest between turns that bring no new frame

    /// <summary>Plays the movie the command line names (<paramref name="option"/>, <paramref name="arguments"/>) with the host's <paramref name="backend"/>; the exit code.</summary>
    public static int Run(IHostBackend backend, Func<string, string?> option, string[] arguments)
    {
        var name = option("--play-movie") ?? "";
        if (MoviePlayer.Of(name) is null)
        {
            Console.WriteLine($"--play-movie: no movie is called \"{name}\" ({string.Join(", ", MoviePlayer.Names)})");
            return NotPlayed;
        }
        var shots = Shots(arguments);
        var from = option("--from") is { } text ? Ms(text) : 0;
        if (shots is null || from is null)
        {
            Console.WriteLine("--play-movie: a time is not seconds, M:SS.fff or H:MM:SS.fff (--from TIME, --shot-at TIME FILE)");
            return NotPlayed;
        }
        var place = SettingsFile.PlaceOf(option);
        var settings = LauncherHost.Resolved(SettingsFile.WithFlags(SettingsFile.Read(place.Path), option, arguments), place.Path);
        var game = new DirectoryGameFiles(settings.Paths.GameFolder);
        var language = LanguageChoice.Load(option("--language-pack") ?? settings.Packs.Language, place.Path, game, Console.WriteLine);
        var pack = language?.Movies ?? PackMovies.None;
        using var movie = pack.Open(name, game, Console.WriteLine, out var problem);
        if (movie is null)
        {
            Console.WriteLine($"{name}: not played ({problem})");
            return NotPlayed;
        }
        var subtitles = settings.Packs.Subtitles ? pack.SubtitlesOf(name) : null;
        Console.WriteLine($"{name}: {movie.FrameCount} frames, " + (subtitles is null ? "no subtitles" : $"{subtitles.Cues.Count} subtitles")
            + (settings.Packs.Subtitles ? "" : " (the setting turns them off)"));
        var assets = new SceneAssets(language?.Over(game) ?? game);
        return shots.Count > 0
            ? Pictures(backend, settings.Display, assets, game, movie, subtitles, language?.Fonts, shots)
            : Window(backend, settings, assets, game, movie, subtitles, language?.Fonts, from.Value);
    }

    // each shot: the movie decoded to its time (the frame on screen then) and drawn with the subtitle of that frame's time into its PNG file
    private static int Pictures(IHostBackend backend, Runner.Menus.DisplaySettings display, SceneAssets assets, IGameFiles game, MoviePlayer movie,
        Subtitles? subtitles, FontSet? fonts, IReadOnlyList<(int Ms, string File)> shots)
    {
        using var drawing = InterfaceSkin.Attach(backend.PictureDrawing(display, assets, display.Width, display.Height), game, null, display);
        var clock = 0;
        foreach (var (ms, file) in shots.OrderBy(s => s.Ms))
        {
            movie.Turn((uint)Math.Max(0, ms - clock));
            clock = Math.Max(clock, ms);
            movie.TakeSound();
            var caption = MenuHost.Caption(subtitles, movie.ShownMs, fonts);
            drawing.Movie(movie.Picture, caption);
            var (width, height, rgba) = drawing.Picture;
            File.WriteAllBytes(file, PngWriter.Encode(width, height, rgba));
            Console.WriteLine($"shot: {Shown(ms)} -> {file} (frame {movie.Shown - 1} at {Shown((int)movie.ShownMs)}, {drawing.Name}"
                + (caption is null ? ", no subtitle" : $", subtitle \"{string.Join(" / ", caption.Lines)}\"") + ")");
        }
        return movie.Problem is { } problem ? Report(problem) : Played;
    }

    // the movie in a window with its sound, from `from`, until its end, a key or a click, or the window closed
    private static int Window(IHostBackend backend, Runner.Menus.GameSettings settings, SceneAssets assets, IGameFiles game, MoviePlayer movie,
        Subtitles? subtitles, FontSet? fonts, int from)
    {
        var display = settings.Display;
        using var window = backend.OpenWindow(ProductVersion.Name, display, forGpu: display.Renderer != "cpu");
        if (display.Renderer != "cpu" && backend.StartGpu(window, display) is { } why)
        {
            Console.WriteLine($"no GPU renderer: {why}; the software renderer draws");
        }
        using var drawing = InterfaceSkin.Attach(backend.WindowDrawing(window, assets, [], [], (display.Width, display.Height), display.Gamma, null), game, null, display);
        using var sound = backend.OpenSound(game, settings.Sound, Environment.GetCommandLineArgs().Contains("--no-sound"));
        movie.Turn((uint)from);
        movie.TakeSound();                                            // the sound before --from is not heard
        var streamed = movie.Channels > 0 ? new Audio.StreamedSound(movie.SampleRate, movie.Channels) : null;
        sound.Stream(streamed);
        drawing.Movie(movie.Picture, MenuHost.Caption(subtitles, movie.ShownMs, fonts));
        var clock = Stopwatch.StartNew();
        while (window.PollEvents() && !movie.Ended && !MenuHost.LeavesMovie(window.TakeTyped(), window.TakeKeyName(), window.TakeClick()))
        {
            var changed = movie.Turn((uint)clock.ElapsedMilliseconds);
            clock.Restart();
            streamed?.Add(movie.TakeSound());
            sound.Play(default);
            if (changed)
            {
                drawing.Movie(movie.Picture, MenuHost.Caption(subtitles, movie.ShownMs, fonts));
            }
            else
            {
                backend.Pause(TurnMs);
            }
        }
        sound.Stream(null);
        Console.WriteLine($"{movie.Shown} of {movie.FrameCount} frames shown");
        return movie.Problem is { } problem ? Report(problem) : Played;
    }

    // a movie that broke on its way: said, and still played as far as it went
    private static int Report(string problem)
    {
        Console.WriteLine($"the movie ended early: {problem}");
        return Played;
    }

    // the --shot-at TIME FILE pairs, or null when a time cannot be read
    private static List<(int Ms, string File)>? Shots(string[] arguments)
    {
        var shots = new List<(int, string)>();
        for (var i = 0; i + 2 < arguments.Length; i++)
        {
            if (arguments[i] != "--shot-at")
            {
                continue;
            }
            if (Ms(arguments[i + 1]) is not { } ms)
            {
                return null;
            }
            shots.Add((ms, arguments[i + 2]));
        }
        return shots;
    }

    /// <summary>A time of the command line in milliseconds: seconds (<c>2.5</c>), <c>M:SS.fff</c> or <c>H:MM:SS.fff</c>; null when it is none of them.</summary>
    internal static int? Ms(string text)
    {
        var parts = text.Split(':');
        if (parts.Length > 3 || !double.TryParse(parts[^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds))
        {
            return null;
        }
        var whole = 0;
        foreach (var part in parts[..^1])
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                return null;
            }
            whole = (whole * 60) + n;
        }
        return (int)Math.Round((whole * 60 * 1000) + (seconds * 1000));
    }

    private static string Shown(int ms) => Subtitles.Shown(ms);
}

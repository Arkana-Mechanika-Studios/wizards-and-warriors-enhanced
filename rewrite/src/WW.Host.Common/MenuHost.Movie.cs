using WW.Host.Common.Audio;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Movies;

namespace WW.Host.Common;

// The host's movies: the intro (once at start, and from the main menu's PLAY INTRO) and an ending's movie when the party is back in the town; the picture
// drawn each turn with the language pack's subtitle of the moment, the sound queued to the mixer, any key or a click leaves the movie. A language pack's own
// movie plays in place of the game's.
// orig: PlayAMovie_, HandleIntro_, EventMovie_ (deep6.c), BinkVid_Play_ (BinkVid.c)
internal sealed partial class MenuHost
{
    private const char EscapeKey = '\u001b';
    private const int ScriptedFrames = 10;                    // a scripted run (--menu-keys, --menu-clicks) leaves a movie after this many frames
    private const uint NoFrameDelayMs = 2;
    private MoviePlayer? _movie;
    private StreamedSound? _movieSound;
    private Subtitles? _movieSubtitles;                       // the language pack's subtitles of the movie playing (none: off, or the pack has none)
    private string _movieName = "";
    private Action _afterMovie = () => { };
    private readonly bool _scripted;

    // the intro, then the main menu
    // orig: HandleIntro_ (deep6.c); PlayAMovie_ with the intro's file and sound track 0
    private void PlayIntro() => PlayMovie("intro", BackToMenu);

    // after a frame of the walk: an ending's movie the event code asked for plays once the party is back in the town, then the game goes on
    // orig: Deep6Spoke_ (d6spoke.c); after ReturnToTown_, EventMovie_ with gEventMovieFlag, which is then cleared
    private void PlayEndingIfAsked()
    {
        if (_session?.Game.TakeEndingMovie() is not (> 0 and var ending))
        {
            return;
        }
        PlayMovie(MoviePlayer.EndingName(ending), () => Enter(Mode.Playing));
    }

    // a movie starts: the music stops and every sound ends; a movie that cannot play is passed over (the original asks for its CD until the file is there)
    // orig: PlayAMovie_ (deep6.c), BinkVid_Init_ (BinkVid.c); the canvas cleared, the music stopped, the sounds unloaded, the player set up
    private void PlayMovie(string name, Action then)
    {
        var pack = _language?.Movies ?? Languages.PackMovies.None;
        var movie = pack.Open(name, GameFiles, Console.WriteLine, out var problem);       // new: the language pack's movie, else the game's
        (_movie, _movieName, _afterMovie) = (movie, name, then);
        _movieSubtitles = _settings.Packs.Subtitles ? pack.SubtitlesOf(name) : null;
        _music.Stop();
        _sound.Silence();
        if (movie is null)
        {
            Console.WriteLine($"{name}: not played ({problem})");
            EndMovie();
            return;
        }
        _movieSound = movie.Channels > 0 ? new StreamedSound(movie.SampleRate, movie.Channels) : null;
        _sound.Stream(_movieSound);
        _turnClock.Restart();
        Enter(Mode.Movie);
    }

    // DEVIATION (the user's decision of 2026-11-27, screens.md "Bink 1"): any key or a left click leaves a movie; the original leaves on Escape only
    // orig: BinkVid_Play_ (BinkVid.c); its loop reads IO_KeyDown_(1), Escape only
    internal static bool LeavesMovie(string typed, string? keyName, bool clicked) => clicked || keyName is not null || typed.Length > 0;

    // one turn of a movie: the frames its clock has reached are decoded, their sound queued, a new picture drawn; it ends after its last frame or on any key or click (a registered deviation: the original's Escape only)
    // orig: BinkVid_Play_ (BinkVid.c); its loop: until IO_KeyDown_(1) (Escape), BinkWait_ or NextBinkFrame_
    private void MovieTurn()
    {
        var movie = _movie!;
        var ms = _turnClock.Next();
        var escaped = MenuAsked() & Take(ref _scriptEscape);           // the menu key is the movie's Escape (it leaves; a script's "escape" too)
        var left = LeavesMovie(_window.TakeTyped(), _window.TakeKeyName(), _window.TakeClick()) || escaped || (_scripted && movie.Shown >= ScriptedFrames);
        var changed = !left && movie.Turn(ms, _scripted ? ScriptedFrames : int.MaxValue);   // new: Tools 1: a scripted run shows exactly its frames
        _movieSound?.Add(movie.TakeSound());
        if (changed)
        {
            ShowMovie(_session?.Drawing ?? _menuDrawing, movie.Picture, Caption(_movieSubtitles, movie.ShownMs, _language?.Fonts), "movie: " + _movieName);
        }
        if (left || movie.Ended)
        {
            Console.WriteLine($"{_movieName}: {movie.Shown} of {movie.FrameCount} frames shown{(movie.Problem is { } problem ? $" ({problem})" : left ? " (left)" : "")}");
            EndMovie();
        }
        else if (!changed)
        {
            _backend.Pause(NoFrameDelayMs);
        }
    }

    /// <summary>
    /// The subtitle over a movie whose frame on screen is at <paramref name="ms"/>: the lines of the cues showing then, the later cue's above, in the pack's HD
    /// fonts <paramref name="fonts"/> (null: the shipped set's); null when none shows (no subtitles, or none at that time).
    /// </summary>
    // new: the project's design notes ("Timing": the frame's time, not the wall clock's; two cues at once, the later on top)
    internal static MovieCaption? Caption(Subtitles? subtitles, double ms, FontSet? fonts) =>
        subtitles?.At(ms) is { Count: > 0 } cues ? new MovieCaption([.. cues.Reverse().SelectMany(c => c.Lines)], fonts ?? FontSet.Default) : null;

    // the movie is over: its sound ends with it, the music starts again, the program goes on
    // orig: BinkVid_Play_ (BinkVid.c), HandleIntro_, EventMovie_ (deep6.c); the player closed, then the music started
    private void EndMovie()
    {
        _sound.Stream(null);
        _movie?.Dispose();
        (_movie, _movieSound, _movieSubtitles) = (null, null, null);
        _music.Start();
        _turnClock.Restart();
        _afterMovie();
    }
}

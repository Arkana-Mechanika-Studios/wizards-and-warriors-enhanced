using WW.Content;
using WW.Content.Movies;
using WW.Runner.Assets;

namespace WW.Runner.Movies;

/// <summary>
/// One of the game's two movies playing (the intro, an ending): the file is read and decoded a frame at a time as the movie's clock reaches it, never
/// whole. Each turn gives the picture of the moment (320 x 240, the player's colours) and the sound decoded with the frames shown, for the host to draw
/// and to mix. The picture fills the screen as the original's 320 x 240 screen mode did; the host scales it.
/// </summary>
// orig: BinkVid_Play_, NextBinkFrame_ (BinkVid.c), PlayAMovie_, GetMovieFileName_ (deep6.c)
// C: the original plays through RAD's player: BinkWait paces the frames by the file's rate, BinkDoFrame decodes one and BinkCopyToBuffer puts it on the
// C: screen (Screen_SetForMovie_ set a 320 x 240 mode, 32 bits when the card has it); the track chosen by BinkSetSoundTrack sounds through DirectSound
public sealed partial class MoviePlayer : IDisposable
{
    /// <summary>The intro's file in the game folder (the original's <c>moviename[0]</c> in its movie path).</summary>
    public const string IntroFile = "movie/intro.bik";

    /// <summary>The endings' file (<c>moviename[1]</c> to <c>[3]</c>: one file, the ending chooses its sound track).</summary>
    public const string EndingFile = "movie/book.bik";

    private readonly BinkFile _file;
    private readonly BinkVideo _video;
    private readonly BinkAudio? _audio;
    private readonly int _track;
    private readonly List<short> _sound = [];
    private double _clockMs;

    private MoviePlayer(BinkFile file, BinkTables tables, int trackId)
    {
        _file = file;
        _video = new BinkVideo(file.Width, file.Height, tables, file.What);
        // the track whose number is the one asked for sounds; a number no track has: a silent movie (BinkOpen with BINKSNDTRACK finds none)
        _track = file.Tracks.ToList().FindIndex(t => t.Id == trackId);
        _audio = _track < 0 ? null : new BinkAudio(file.Tracks[_track], file.What);
        Picture = new TextureImage(file.Width, file.Height, new byte[file.Width * file.Height * 4]);
        for (var i = 3; i < Picture.Rgba.Length; i += 4)
        {
            Picture.Rgba[i] = 255;      // black until the first frame
        }
    }

    /// <summary>The picture of the moment: one image for the whole movie, filled again with each frame shown.</summary>
    public TextureImage Picture { get; }

    /// <summary>How many frames the movie has.</summary>
    public int FrameCount => _file.FrameCount;

    /// <summary>How many frames have been shown.</summary>
    public int Shown { get; private set; }

    /// <summary>The last frame has been shown (or the file broke: <see cref="Problem"/>).</summary>
    public bool Ended => Shown >= FrameCount || Problem is not null;

    /// <summary>Why the movie ended early (a damaged frame), or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>The sound's samples a second per channel; 0 for a movie without sound.</summary>
    public int SampleRate => _audio?.SampleRate ?? 0;

    /// <summary>The sound's channels (1, or 2 with their samples in turn); 0 without sound.</summary>
    public int Channels => _audio?.Channels ?? 0;

    /// <summary>The time of the frame on screen, milliseconds from the movie's start (its place over the file's frame rate; 0 before the first).</summary>
    // new: the subtitles' clock: the picture's time, never the wall clock's
    public double ShownMs => Shown == 0 ? 0 : TimeOf(Shown - 1, _file.RateDividend, _file.RateDivider);

    /// <summary>The time of frame <paramref name="frame"/> (from 0) of a movie of <paramref name="dividend"/> / <paramref name="divider"/> frames a second, milliseconds.</summary>
    public static double TimeOf(int frame, int dividend, int divider) => frame * 1000.0 * divider / dividend;

    /// <summary>The movies by the names a language pack gives them (its <c>subtitles/NAME.srt</c>): the intro and the three endings.</summary>
    public static IReadOnlyList<string> Names { get; } = ["intro", "ending1", "ending2", "ending3"];

    /// <summary>The game folder's file and the sound track of the movie named <paramref name="name"/> (<see cref="Names"/>), or null for another name.</summary>
    // orig: GetMovieFileName_ (deep6.c); moviename[0] the intro, [1] to [3] the endings: one file, the track the ending less 1
    public static (string File, int Track)? Of(string name) => name switch
    {
        "intro" => (IntroFile, 0),
        "ending1" => (EndingFile, 0),
        "ending2" => (EndingFile, 1),
        "ending3" => (EndingFile, 2),
        _ => null,
    };

    /// <summary>The name of ending <paramref name="ending"/>'s movie (<c>ending1</c> to <c>ending3</c>; a number outside 1 to 3 plays the first's).</summary>
    // orig: EventMovie_ (deep6.c); the track is the ending less 1, 0 when that is outside 0 to 2
    public static string EndingName(int ending) => $"ending{(ending is >= 1 and <= 3 ? ending : 1)}";

    /// <summary>The intro; null with <paramref name="problem"/> when the game folder has no such movie or it cannot be played.</summary>
    // orig: HandleIntro_ (deep6.c); PlayAMovie_ with sound track 0
    public static MoviePlayer? Intro(IGameFiles files, out string? problem) => Open(files, IntroFile, 0, out problem);

    /// <summary>The movie of ending <paramref name="ending"/> (1 to 3): the one file with sound track ending - 1 (the third ending has no track: silent).</summary>
    // orig: EventMovie_ (deep6.c); the track is the ending less 1, 0 when that is outside 0 to 2
    public static MoviePlayer? Ending(IGameFiles files, int ending, out string? problem) =>
        Open(files, EndingFile, Of(EndingName(ending))!.Value.Track, out problem);

    /// <summary>
    /// The movie <paramref name="path"/> of the game folder with the sound track numbered <paramref name="trackId"/>; null with <paramref name="problem"/>
    /// when the file is missing or not a movie of the game's kind, or the game's Bink player (whose tables decode the movie) is missing or of another
    /// version.
    /// </summary>
    public static MoviePlayer? Open(IGameFiles files, string path, int trackId, out string? problem)
    {
        problem = null;
        if (!files.Exists(path))
        {
            problem = $"{path} is not in the game folder";
            return null;
        }
        BinkFile? file = null;
        try
        {
            file = BinkFile.Open(files.Open(path), path);
            return new MoviePlayer(file, PlayerTables(files), trackId);
        }
        catch (ContentFormatException e)
        {
            file?.Dispose();
            problem = e.Message;
            return null;
        }
    }

    /// <summary>
    /// The movie in <paramref name="stream"/> (it must seek; the player owns it from here), called <paramref name="what"/> in messages, decoded with the
    /// game's player's tables (from <paramref name="game"/>), with the sound track numbered <paramref name="trackId"/> (a number no track has: silent); null with
    /// <paramref name="problem"/> when it is no movie of the game's kind or the game has no player. A language pack's movie plays through here.
    /// </summary>
    public static MoviePlayer? Open(Stream stream, string what, IGameFiles game, int trackId, out string? problem)
    {
        problem = null;
        BinkFile? file = null;
        try
        {
            var tables = PlayerTables(game);
            file = BinkFile.Open(stream, what);
            return new MoviePlayer(file, tables, trackId);
        }
        catch (ContentFormatException e)
        {
            if (file is null)
            {
                stream.Dispose();
            }
            file?.Dispose();
            problem = e.Message;
            return null;
        }
    }

    /// <summary>Why a movie file's first bytes are no movie the player reads (another kind, revision or Bink 2), or null (<see cref="BinkFile.Refusal"/>).</summary>
    public static string? Refusal(ReadOnlySpan<byte> head) => BinkFile.Refusal(head);

    /// <summary>Why the game folder's Bink player cannot decode movies (missing, another version), or null: it can.</summary>
    public static string? PlayerProblem(IGameFiles files)
    {
        try
        {
            PlayerTables(files);
            return null;
        }
        catch (ContentFormatException e)
        {
            return e.Message;
        }
    }

    /// <summary>The Bink format's tables, read from the game's player in the game folder.</summary>
    /// <exception cref="ContentFormatException">The player is missing or of another version.</exception>
    public static BinkTables PlayerTables(IGameFiles files) => files.Exists(BinkTables.PlayerFile)
        ? BinkTables.FromPlayer(files.Read(BinkTables.PlayerFile))
        : throw new ContentFormatException($"{BinkTables.PlayerFile} (RAD's Bink player, whose tables decode the movies) is not in the game folder");

    /// <summary>
    /// Moves the movie's clock on by <paramref name="ms"/> milliseconds and decodes the frames it has reached (the first at once); true if the picture
    /// changed. The sound that came with them waits in <see cref="TakeSound"/>. No frame past <paramref name="last"/> (a count of frames) is decoded: a
    /// scripted run's movie shows its frames to that count whatever a turn's time (a slow turn on a loaded machine would decode two at once).
    /// </summary>
    public bool Turn(uint ms, int last = int.MaxValue)
    {
        _clockMs += ms;
        var due = Math.Min(Math.Min(FrameCount, last), 1 + (long)(_clockMs * _file.RateDividend / (1000.0 * _file.RateDivider)));   // new: Tools 1: last
        var before = Shown;
        try
        {
            while (Shown < due && Problem is null)
            {
                var frame = _file.ReadFrame(Shown);
                _video.Decode(frame.Picture.Span);
                if (_audio is not null)
                {
                    _sound.AddRange(_audio.Decode(frame.Sound[_track].Span));
                }
                Shown++;
            }
        }
        catch (Exception e) when (e is ContentFormatException or IndexOutOfRangeException or OverflowException or ArgumentException)
        {
            // a damaged frame: the reader says so, or its numbers lead outside a table or a picture
            Problem = e is ContentFormatException ? e.Message : $"{_file.What}: frame {Shown} is damaged ({e.GetType().Name})";
        }
        if (Shown == before)
        {
            return false;
        }
        BinkColour.ToRgba(_video, Picture.Rgba);
        return true;
    }

    /// <summary>The 16-bit samples decoded since the last call, in playing order (<see cref="Channels"/> in turn).</summary>
    public short[] TakeSound()
    {
        short[] samples = [.. _sound];
        _sound.Clear();
        return samples;
    }

    /// <summary>Closes the file.</summary>
    public void Dispose() => _file.Dispose();
}

namespace WW.Core.Sound;

/// <summary>What a music cue asks for.</summary>
// new: the original's calls of its music player, as a request the rules leave for the host
public enum MusicCueAction : byte
{
    /// <summary>Nothing new.</summary>
    None = 0,
    /// <summary>Play a track once, in place of the one playing.</summary>
    Play = 1,
    /// <summary>Stop the music.</summary>
    Stop = 2,
}

/// <summary>The music request of a frame: the last the rules made in it.</summary>
/// <param name="Action">What is asked.</param>
/// <param name="Track">The track (with <see cref="MusicCueAction.Play"/>), 0 to <see cref="MusicRules.Tracks"/> - 1.</param>
// new: replaces a call of the original's music player (MP3Play_Play_, MP3Play_Stop_)
public readonly record struct MusicCue(MusicCueAction Action, int Track);

/// <summary>
/// Which music track plays when, as the original chooses it. A track plays once. When none plays, the rules wait (two minutes in the game world, five seconds
/// anywhere else: the main menu, the town) and then play the next: in the world the spoke's own track, alternating with track 0 or 1; elsewhere track 0
/// (daytime1). <see cref="Start"/> plays daytime1 (after the intro and an event's movie), <see cref="Stop"/> ends the music (a movie, the game's end).
/// Whether a track is still playing is the rules' own clock: a track plays for its file's length (<c>trackMs</c>), counted down by the frames' milliseconds,
/// so that the choice depends on the game's frames only. The frame's request is left in <see cref="Take"/>, never sent to the host.
/// </summary>
// orig: StartCDMusic_ (playsam.c), StopCDMusic_ (playsam.c), CheckMP3Music_ (playsam.c); from the original
// orig: MP3Play_Handle_ (MP3Play.c), MP3Play_Status_ (MP3Play.c); the stream's "done" (status 2) is the track's length run out here
// orig: CheckW95Msg_ (d6win95.c); MP3Play_Handle_ then CheckMP3Music_, each pump, while gMusicFlag and gMusicStarted
public sealed class MusicRules(Func<int, int> trackMs)
{
    /// <summary>The number of tracks.</summary>
    public const int Tracks = 8;

    /// <summary>The silence between two tracks in the game world, in milliseconds.</summary>
    public const int WorldSilenceMs = 120000;

    /// <summary>The silence between two tracks anywhere else (the menus, the town), in milliseconds.</summary>
    public const int ElsewhereSilenceMs = 5000;

    /// <summary>The tracks' files in the music folder, by number.</summary>
    // orig: _musicName (playsam.c)
    public static IReadOnlyList<string> TrackFiles { get; } =
        ["daytime1.mp3", "intense1.mp3", "suspense1.mp3", "suspense2.mp3", "eerie1.mp3", "caution1.mp3", "theme1.mp3", "game_new.mp3"];

    private MusicCue _cue;

    /// <summary>The music is on (<c>gMusicFlag</c>: the original's <c>-QM</c> turns it off). Off, nothing plays and nothing is asked.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>The music was started and not stopped (<c>gMusicStarted</c>).</summary>
    public bool Started { get; set; }

    /// <summary>The last track chosen by the wait (<c>gMusicTrack</c>); the spokes' alternation reads it.</summary>
    public int Track { get; set; }

    /// <summary>The silence still to wait, in milliseconds (<c>gMusicSilenceFlag</c>; 0: none begun).</summary>
    public int SilenceMs { get; set; }

    /// <summary>The play time left of the track playing, in milliseconds (0: none plays; the original's stream status 2).</summary>
    public int PlayingMs { get; set; }

    /// <summary>Plays daytime1 and starts the waits (after the intro and after an event's movie).</summary>
    // orig: StartCDMusic_ (playsam.c); gMusicTrack is left as it is
    public void Start()
    {
        if (!Enabled)
        {
            return;
        }
        SilenceMs = 0;
        Started = true;
        Play(0);
    }

    /// <summary>Stops the music and the waits (before a movie, at the game's end).</summary>
    // orig: StopCDMusic_ (playsam.c); MP3Play_Stop_ (MP3Play.c) only when started
    public void Stop()
    {
        if (!Enabled)
        {
            return;
        }
        if (Started)
        {
            PlayingMs = 0;
            _cue = new MusicCue(MusicCueAction.Stop, 0);
        }
        Started = false;
        SilenceMs = 0;
    }

    /// <summary>
    /// One pump of the frame: the track playing plays on for <paramref name="frameMs"/>; when none plays, the wait goes on or the next track is chosen.
    /// <paramref name="inWorld"/>: the game world is running (<c>gPCStatusFlag</c> not 0; 0 in the town and the menus); <paramref name="spoke"/> the level's spoke.
    /// </summary>
    public void Pump(int frameMs, bool inWorld, int spoke)
    {
        if (!Enabled || !Started)
        {
            return;
        }
        PlayingMs = PlayingMs > frameMs ? PlayingMs - frameMs : 0;     // MP3Play_Handle_: the stream plays on, closed once done
        if (PlayingMs > 0)
        {
            return;
        }
        int track;
        if (inWorld)
        {
            var wait = SilenceMs == 0 ? WorldSilenceMs : SilenceMs;
            if (wait > frameMs)
            {
                SilenceMs = wait - frameMs;
                return;
            }
            track = NextInWorld(spoke, Track);
        }
        else
        {
            var wait = SilenceMs == 0 ? ElsewhereSilenceMs : SilenceMs;
            if (wait > frameMs)
            {
                Track = 0;
                SilenceMs = wait - frameMs;
                return;
            }
            track = 0;
        }
        SilenceMs = 0;
        Track = track >= Tracks ? 0 : track;
        Play(Track);
    }

    /// <summary>The track that follows <paramref name="last"/> on a spoke: the spoke's own, or track 1 after it (track 0 and 6 by turns on spokes 0, 3 and 11); a spoke of no group keeps the last.</summary>
    // orig: CheckMP3Music_ (playsam.c); its switch on gSpokeNumber
    public static int NextInWorld(int spoke, int last) => spoke switch
    {
        0 or 3 or 11 => last != 0 ? 0 : 6,
        1 or 8 => last == 4 ? 1 : 4,
        2 or 7 => last == 2 ? 1 : 2,
        4 or 9 => last == 3 ? 1 : 3,
        5 or 10 => last == 5 ? 1 : 5,
        6 or 12 => last == 7 ? 1 : 7,
        _ => last,
    };

    /// <summary>The frame's music request (the last one made since the last call), then none until the rules make another.</summary>
    public MusicCue Take()
    {
        var cue = _cue;
        _cue = default;
        return cue;
    }

    // MP3Play_Play_: a track replaces the one playing and plays for its length
    // orig: MP3Play_Play_ (MP3Play.c), MP3Play_NewStream_ (MP3Play.c); played once (loop count 1)
    private void Play(int track)
    {
        PlayingMs = trackMs(track);
        _cue = new MusicCue(MusicCueAction.Play, track);
    }
}

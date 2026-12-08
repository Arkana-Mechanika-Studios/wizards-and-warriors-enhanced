namespace WW.HostApi;

/// <summary>What a frame asks of the music.</summary>
// new: the original's calls of its music player (MP3Play_Play_, MP3Play_Stop_, MP3Play.c) as a request
public enum MusicAction : byte
{
    /// <summary>Nothing: the music goes on as it is.</summary>
    None = 0,
    /// <summary>Play a track once, in place of the one playing.</summary>
    Play = 1,
    /// <summary>Stop the music.</summary>
    Stop = 2,
}

/// <summary>
/// The music request of a frame: at most one (the last the frame made: a start replaces the track playing, a stop ends it). A track is the game's music by number,
/// 0 to 7 (daytime1, intense1, suspense1, suspense2, eerie1, caution1, theme1, game_new); the runner's sound assets find its file. The host plays it at the
/// player's music volume.
/// </summary>
/// <param name="action">What is asked.</param>
/// <param name="track">The track to play (with <see cref="MusicAction.Play"/>).</param>
// new: replaces the original's music calls of its frame
public readonly struct MusicRequest(MusicAction action, int track)
{
    /// <summary>What is asked.</summary>
    public MusicAction Action { get; } = action;

    /// <summary>The track's number, 0 to 7.</summary>
    public int Track { get; } = track;
}

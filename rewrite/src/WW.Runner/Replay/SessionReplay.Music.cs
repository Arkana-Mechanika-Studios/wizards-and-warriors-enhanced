using WW.HostApi;

namespace WW.Runner.Replay;

// new: the replay's music, logged by line to be compared with the original's music trace
public sealed partial class SessionReplay
{
    // the oracle's run has no music stream (-QM): every track ends at once, so the replay's tracks play for 0 ms
    private MusicSession _music = new(_ => 0) { Record = [] };
    private int _musicLogged;

    /// <summary>The last world frame's output (its scene, for a picture of the replay at a frame).</summary>
    public FrameOutput LastOutput { get; private set; }

    /// <summary>
    /// Called after each line is played with its number and the product's state columns at the trace's point: a host's per-frame hash list (the headless
    /// replay's <c>--hashes</c>, which compares runs on two platforms or before and after a change); null in a test.
    /// </summary>
    // new: an observer, no work of the original's
    public Action<int, IReadOnlyList<string>>? LinePlayed { get; set; }

    /// <summary>The music requests the replay's frames made (the town's turns' too), under the line they were made in.</summary>
    public List<(int Frame, MusicRequest Request)> MusicLog { get; } = [];

    /// <summary>The music's state after each line: the last track chosen and the silence still to wait.</summary>
    public List<(int Frame, int Track, int SilenceMs)> MusicStates { get; } = [];

    /// <summary>
    /// RECORDED SEAM "music before the replay": the original's front end started the music and waited before the session's first frame (the main menu, the
    /// load), which the replay does not play; its state at the first frame is the music trace's.
    /// </summary>
    // orig: StartCDMusic_, CheckMP3Music_ (playsam.c); gMusicStarted, gMusicTrack and gMusicSilenceFlag as the front end left them
    public void ResumeMusic(int track, int silenceMs)
    {
        _music.Rules.Start();
        _music.Rules.PlayingMs = 0;
        (_music.Rules.Track, _music.Rules.SilenceMs) = (track, silenceMs);
        _music.Rules.Take();
    }

    // the line's sounds and music requests, and the music's state after it
    private void LogSoundAndMusic(int frame)
    {
        SoundLog.AddRange(_game.LastSounds.Select(c => (frame, c)));
        var record = _music.Record!;
        for (; _musicLogged < record.Count; _musicLogged++)
        {
            MusicLog.Add((frame, record[_musicLogged]));
        }
        MusicStates.Add((frame, _music.Rules.Track, _music.Rules.SilenceMs));
    }
}

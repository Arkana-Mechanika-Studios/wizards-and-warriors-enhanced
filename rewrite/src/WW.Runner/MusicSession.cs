using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Runner;

/// <summary>
/// The music of one run of the program: the original's music rules (<see cref="MusicRules"/>) over the game folder's tracks, one state carried from the menus
/// into each walk and back, as the original keeps one for its front end, its town and its world. A walk pumps it with its frames (<see cref="Walk.WalkGame.Music"/>)
/// and leaves its request in the frame's output; the host's own screens (the menus, a new game's town before the walk) pump it with <see cref="Turn"/>, as the
/// original's front end pumps its music outside the world.
/// </summary>
// new: the runner's half of the music; the original's music state is global (playsam.c)
public sealed class MusicSession
{
    /// <summary>A session whose tracks play for <paramref name="trackMs"/> (a track's number to its play time in ms); off: no track is ever asked for.</summary>
    public MusicSession(Func<int, int> trackMs, bool enabled = true)
    {
        _trackMs = trackMs;
        Rules = new MusicRules(trackMs) { Enabled = enabled };
    }

    private readonly Func<int, int> _trackMs;

    /// <summary>
    /// Another music state over the same tracks, started (a session's player: the original's machine of each player played its own music from its start;
    /// the project's design notes, R5).
    /// </summary>
    // new: one music state a machine, as the original's playsam.c globals were each machine's
    public MusicSession Another()
    {
        var other = new MusicSession(_trackMs, Rules.Enabled);
        other.Start();
        return other;
    }

    /// <summary>The session of a game folder's tracks (their files' play times).</summary>
    public static MusicSession Of(IGameFiles files, bool enabled = true) => new(new SoundAssets(files).MusicLengthMs, enabled);

    /// <summary>The rules.</summary>
    internal MusicRules Rules { get; }

    /// <summary>Plays daytime1 and starts the waits: the program's start, where the original's intro ends.</summary>
    // orig: HandleIntro_ (deep6.c); StartCDMusic_ after the intro movie, before the main menu
    public void Start() => Rules.Start();

    /// <summary>Stops the music (the program ends).</summary>
    // orig: PlayDeep6_ (deep6.c); StopCDMusic_ when its loop ends
    public void Stop() => Rules.Stop();

    /// <summary>One turn of a screen outside the world (a menu, the town before a walk) of <paramref name="ms"/> milliseconds; its request.</summary>
    // orig: CheckW95Msg_ (d6win95.c) with gPCStatusFlag 0: the front end's and the town's waits
    public MusicRequest Turn(uint ms)
    {
        Rules.Pump((int)ms, inWorld: false, spoke: 0);
        return Take();
    }

    /// <summary>Every request taken, in order, when a list is given (a replay compares them with the original's).</summary>
    public List<MusicRequest>? Record { get; init; }

    /// <summary>The request the rules made since the last one was taken.</summary>
    public MusicRequest Take()
    {
        var cue = Rules.Take();
        var request = new MusicRequest((MusicAction)(byte)cue.Action, cue.Track);
        if (request.Action != MusicAction.None)
        {
            Record?.Add(request);
        }
        return request;
    }
}

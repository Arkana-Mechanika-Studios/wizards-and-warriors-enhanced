using WW.Core.Frame;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the walk's music, the host's music session pumped as the original's pump runs it, in the world and in the town's screens
public sealed partial class WalkGame
{
    /// <summary>The music, pumped with the world's clock and by the town's frames; the host hands its own (the menus' music goes on in the walk). Not started: silent.</summary>
    public MusicSession Music { get; set; } = new(_ => 0);

    /// <summary>The music request of the last frame (a replay compares them with the original's music trace).</summary>
    public MusicRequest LastMusic { get; private set; }

    /// <summary>
    /// A turn of the host's own screen over the walk (its menu: no frame is played) of <paramref name="ms"/> milliseconds: the music waits as the walk would, in
    /// the world or outside it; its request.
    /// </summary>
    // orig: CheckW95Msg_ (d6win95.c); the options' loop pumps the music with gPCStatusFlag as the game left it
    public MusicRequest MusicTurn(uint ms)
    {
        Music.Rules.Pump((int)ms, InWorld, _start.Spoke);
        return Music.Take();
    }

    // runs `run` and pumps the music once with each turn of the world's clock it made (the world runs, gPCStatusFlag 1); with `outside`, once outside the world
    // when it turned no clock (the town's screens, gPCStatusFlag 0). A level loaded in `run` brings a new clock, whose turns count too
    // orig: CheckW95Msg_ (d6win95.c); MP3Play_Handle_ and CheckMP3Music_ while gMusicFlag and gMusicStarted, then UpdateWorldClock_
    private void WithMusic(uint ms, Action run, bool outside = false)
    {
        var clock = _world.Simulation.Clock;
        var before = clock.Pumps;
        run();
        var pumps = clock.Pumps - before + (ReferenceEquals(clock, _world.Simulation.Clock) ? 0 : _world.Simulation.Clock.Pumps);
        if (pumps == 0 && outside)
        {
            Music.Rules.Pump((int)ms, inWorld: false, spoke: 0);
        }
        for (var p = 0; p < pumps; p++)
        {
            Music.Rules.Pump((int)ms, inWorld: true, _start.Spoke);
        }
    }
}

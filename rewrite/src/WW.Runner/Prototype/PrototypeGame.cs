using WW.HostApi;

namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. The top of the game stack: a state loop standing in for PlayDeep6_'s <c>gGameState</c> switch. It plays the world, catches
/// the unwinds (load restarts play from the slot, quit ends the game) and returns when the game is over, which the runner reports as
/// <see cref="FrameOutput.Ended"/>. Nothing here is a port; it only has the original's shape.
/// </summary>
// new: original-shaped stand-in for PlayDeep6_ (deep6.c) and its gGameState loop; ports nothing
public sealed class PrototypeGame
{
    /// <summary>Seed of a new world.</summary>
    public const uint WorldSeed = 0x2545F491;

    private readonly FramePump _pump;
    private readonly StatusScreen _status;
    private StandInWorld? _saved; // the one save slot

    private PrototypeGame(FrameInput first, IFrameExchange exchange)
    {
        _pump = new FramePump(first, exchange) { World = new StandInWorld(WorldSeed) };
        _status = new StatusScreen(_pump, new Requester(_pump, Save));
    }

    /// <summary>The game's main: what a <see cref="GameRunner"/> runs.</summary>
    public static void Main(FrameInput first, IFrameExchange exchange) => new PrototypeGame(first, exchange).Run();

    // The states of the top loop (the original's gGameState values 4 spoke, 9 save/restore, 99 quit).
    // new: stands in for gGameState
    private enum TopState
    {
        Play,
        Load,
        End,
    }

    private void Run()
    {
        var state = TopState.Play;
        while (state != TopState.End)
        {
            try
            {
                switch (state)
                {
                    case TopState.Play:
                        Play();
                        break;
                    case TopState.Load:
                        // a load from a slot never saved starts a new world
                        _pump.World = _saved?.Copy() ?? new StandInWorld(WorldSeed);
                        state = TopState.Play;
                        break;
                }
            }
            catch (LoadGameException)
            {
                state = TopState.Load;
            }
            catch (QuitGameException)
            {
                state = TopState.End;
            }
        }
    }

    // The play loop: never returns by itself; it is left only by an unwind (load or quit).
    private void Play()
    {
        _pump.Screen = PrototypeScreen.Play;
        _pump.ClockRuns = true;
        while (true)
        {
            var input = _pump.Pump();
            _pump.World.Step(_pump.FrameMs);
            if (FramePump.Pressed(input, PrototypeButtons.Status))
            {
                _status.Run();
            }
        }
    }

    private void Save() => _saved = _pump.World.Copy();
}

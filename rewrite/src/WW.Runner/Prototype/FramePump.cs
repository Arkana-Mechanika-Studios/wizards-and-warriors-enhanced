using WW.Content.Scenes;
using WW.HostApi;

namespace WW.Runner.Prototype;

/// <summary>What the prototype shows; the host gets it as the cursor shape, so a host can tell the screens apart.</summary>
// new: no original counterpart; stands in for which screen function is on top of the original's stack
public enum PrototypeScreen : byte
{
    /// <summary>The world, played.</summary>
    Play = 1,

    /// <summary>The status screen (world view still running).</summary>
    Status = 2,

    /// <summary>The system requester over the status screen (world frozen).</summary>
    Requester = 3,
}

/// <summary>
/// PROTOTYPE. The one pump every screen loop calls once per turn, as the original's screens call CheckW95Msg_. <see cref="Pump"/> ends the
/// frame (publishes what was drawn since the last pump), hands the machine to the host, and on return does CheckW95Msg_'s work in its
/// order: frame time, host messages, world clock. It knows no thread: it calls an
/// <see cref="IFrameExchange"/>.
/// </summary>
// new: replaces CheckW95Msg_ (d6win95.c): time_throttle from GetFrameRate_ms_, CheckW95MsgOnly_, music, Network_Receive_, UpdateWorldClock_
public sealed class FramePump
{
    private readonly IFrameExchange _exchange;
    private readonly SceneObject[] _objects = GC.AllocateArray<SceneObject>(StandInWorld.ObjectCount, pinned: true);
    private FrameInput _input;
    private bool _frameOpen; // false only before the first pump: the input of frame 0 is already in hand

    /// <summary>A pump that starts with frame 0's input and exchanges every later frame through <paramref name="exchange"/>.</summary>
    public FramePump(FrameInput first, IFrameExchange exchange)
    {
        _input = first;
        _exchange = exchange;
    }

    /// <summary>The world the frame shows and the clock runs on (set by the top loop; replaced by a load).</summary>
    public required StandInWorld World { get; set; }

    /// <summary>The screen on top; drawn into the frame.</summary>
    public PrototypeScreen Screen { get; set; } = PrototypeScreen.Play;

    /// <summary>Whether the world clock runs (the original's <c>gPCStatusFlag == 1</c> test before UpdateWorldClock_).</summary>
    public bool ClockRuns { get; set; } = true;

    /// <summary>Milliseconds of the current frame (the original's g_frameMS), from the host.</summary>
    public uint FrameMs { get; private set; }

    /// <summary>
    /// Ends the frame and returns the next frame's input. Throws <see cref="QuitGameException"/> when the host asks to close, from
    /// whatever screen is calling.
    /// </summary>
    public FrameInput Pump()
    {
        if (_frameOpen)
        {
            _input = _exchange.Exchange(BuildFrame());
        }
        _frameOpen = true;
        FrameMs = _input.ElapsedMilliseconds;                                         // time_throttle = GetFrameRate_ms / 45.0
        if (((PrototypeButtons)_input.PressedButtons).HasFlag(PrototypeButtons.CloseWindow))
        {
            throw new QuitGameException();                                            // CheckW95MsgOnly_: WM_QUIT -> gEndDeep6 = 1
        }
        // music (MP3Play_Handle_, CheckMP3Music_) and Network_Receive_: not in the prototype
        if (ClockRuns)
        {
            World.ClockMs += FrameMs;                                                 // UpdateWorldClock_(g_frameMS)
        }
        return _input;
    }

    /// <summary>True when <paramref name="button"/> is pressed in <paramref name="input"/>.</summary>
    public static bool Pressed(in FrameInput input, PrototypeButtons button) => ((PrototypeButtons)input.PressedButtons & button) != 0;

    // The frame drawn since the last pump: the state hash covers everything the game would carry to the next frame.
    private unsafe FrameOutput BuildFrame()
    {
        var hash = new Fnv1a64();
        World.AddTo(ref hash);
        hash.Add((int)Screen);
        hash.Add(ClockRuns ? 1 : 0);
        hash.Add(FrameMs);
        World.WriteScene(_objects);
        fixed (SceneObject* objects = _objects)
        {
            // the array is pinned for the pump's life, so the address stays valid after the fixed block (until the next frame)
            var atmosphere = new SceneAtmosphere(new SceneColor(0, 0, 0), 128, (int)(World.ClockMs / 60000));
            var scene = new SceneFrame(World.ClockMs, 0, -1, default, atmosphere, objects, _objects.Length, null, 0);
            return new FrameOutput(_input.FrameNumber, hash.Value, (byte)Screen, scene);
        }
    }
}

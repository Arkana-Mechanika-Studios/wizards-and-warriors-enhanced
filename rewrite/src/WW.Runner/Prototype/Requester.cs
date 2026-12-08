namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. A modal requester with its own loop, nested inside the status screen; the world is frozen behind it (no step, no
/// clock). Save and cancel return; load and quit unwind the whole game stack.
/// </summary>
// new: original-shaped stand-in for the requesters ExecSystemOption_ opens (SaveRestore_Display_, YNReqSpoke_); ports nothing
public sealed class Requester(FramePump pump, Action save)
{
    /// <summary>Runs the requester until it is closed or something unwinds through it.</summary>
    public void Run()
    {
        var (screen, clock) = (pump.Screen, pump.ClockRuns);
        pump.Screen = PrototypeScreen.Requester;
        pump.ClockRuns = false;
        try
        {
            while (true)
            {
                var input = pump.Pump();
                if (FramePump.Pressed(input, PrototypeButtons.Save))
                {
                    save();
                    return;
                }
                if (FramePump.Pressed(input, PrototypeButtons.Load))
                {
                    throw new LoadGameException(0);
                }
                if (FramePump.Pressed(input, PrototypeButtons.Quit))
                {
                    throw new QuitGameException();
                }
                if (FramePump.Pressed(input, PrototypeButtons.Cancel))
                {
                    return;
                }
            }
        }
        finally
        {
            // what the requester changed for its lifetime is put back on every way out, unwinding included
            (pump.Screen, pump.ClockRuns) = (screen, clock);
        }
    }
}

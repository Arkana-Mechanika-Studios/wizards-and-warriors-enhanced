namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. A modal status screen with its own <c>while</c> loop calling the pump; the world keeps stepping behind it, as the
/// original's status screen keeps its world view running (ShowWorldView_ calling D6PCStatusProcessSpoke_ each turn). The menu
/// button opens a requester nested inside it.
/// </summary>
// new: original-shaped stand-in for the status screen loop (PCCRDelay_ / the graveyard screen's while (gGameState == 18) loop in pccreate.c); ports nothing
public sealed class StatusScreen(FramePump pump, Requester requester)
{
    /// <summary>Runs the screen until it is closed or something unwinds through it.</summary>
    public void Run()
    {
        var screen = pump.Screen;
        pump.Screen = PrototypeScreen.Status; // the original swaps gWorldView_* in ShowWorldView_ and puts them back after
        try
        {
            var open = true;
            while (open)
            {
                var input = pump.Pump();                       // CheckW95Msg_
                pump.World.Step(pump.FrameMs);                 // ShowWorldView_ -> D6PCStatusProcessSpoke_
                if (FramePump.Pressed(input, PrototypeButtons.Close))
                {
                    open = false;
                }
                else if (FramePump.Pressed(input, PrototypeButtons.Menu))
                {
                    requester.Run();                           // nested modal: its own loop and pumps, on this same stack
                }
            }
        }
        finally
        {
            pump.Screen = screen;
        }
    }
}

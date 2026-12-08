using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// The game's side of the frame hand-over: the pump gives the frame it has just finished and gets the input of the next one.
/// <see cref="GameRunner"/> answers on another thread (the host's); a test can answer inline, on the game's own stack, as the sister
/// projects' blocking host calls do. The game cannot tell which: that is what makes the two comparable.
/// </summary>
// new: replaces the Win32 message wait inside CheckW95Msg_ (the point where the original gives the machine back to Windows)
public interface IFrameExchange
{
    /// <summary>Publishes <paramref name="output"/> as the finished frame and returns the input of the next frame.</summary>
    FrameInput Exchange(in FrameOutput output);
}

/// <summary>A game: started with the input of its first frame, it runs its loops and calls the exchange once per frame until it returns.</summary>
/// <param name="first">The input of frame 0.</param>
/// <param name="exchange">Where each finished frame goes and the next input comes from.</param>
// new: replaces PlayDeep6_ as the entry the main program calls (WinMain -> PlayDeep6_)
public delegate void GameMain(FrameInput first, IFrameExchange exchange);

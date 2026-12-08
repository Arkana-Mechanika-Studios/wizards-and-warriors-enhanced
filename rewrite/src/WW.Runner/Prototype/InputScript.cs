using WW.HostApi;

namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. A scripted player: the input of frame <c>n</c> is a pure function of a seed and <c>n</c>, so every host (and every test)
/// can produce the same sequence without sharing anything. Buttons are pressed at random; the frame time varies from 20 to 59 ms.
/// From frame <c>quitFrom</c> on it presses status, menu, quit in turn, so the game ends through the nested screens.
/// </summary>
// new: no original counterpart; stands in for a player in front of the original
public static class InputScript
{
    /// <summary>The input of frame <paramref name="frame"/>.</summary>
    /// <param name="seed">Which sequence.</param>
    /// <param name="frame">Frame number.</param>
    /// <param name="quitFrom">First frame of the quitting phase (<see cref="uint.MaxValue"/>: never quit).</param>
    public static FrameInput For(uint seed, uint frame, uint quitFrom)
    {
        var r = Mix(((ulong)seed << 32) | frame);
        var buttons = frame >= quitFrom
            ? (frame % 3) switch { 0 => PrototypeButtons.Status, 1 => PrototypeButtons.Menu, _ => PrototypeButtons.Quit }
            : (r % 100) switch
            {
                < 5 => PrototypeButtons.Status,
                < 8 => PrototypeButtons.Close,
                < 12 => PrototypeButtons.Menu,
                < 18 => PrototypeButtons.Save,
                < 21 => PrototypeButtons.Load,
                < 27 => PrototypeButtons.Cancel,
                _ => PrototypeButtons.None,
            };
        return new FrameInput(frame, (uint)(20 + ((r >> 8) % 40)), (ushort)buttons, (short)((r >> 16) % 640), (short)((r >> 32) % 480), -1);
    }

    // SplitMix64's finaliser: a well-spread 64-bit value from any 64-bit key.
    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}

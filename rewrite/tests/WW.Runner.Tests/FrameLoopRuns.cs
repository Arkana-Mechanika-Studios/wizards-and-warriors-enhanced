using WW.HostApi;
using WW.Runner;
using WW.Runner.Prototype;

namespace WW.Runner.Tests;

/// <summary>
/// Runs of the frame-loop prototype, as lists of per-frame hashes: once through the game thread (<see cref="GameRunner"/>), once inline
/// (<see cref="InlineExchange"/>: the game calls the "host" on its own stack, as the sister projects do). Equal lists mean the thread
/// adds nothing to the game.
/// </summary>
// new: replaces nothing in the original; test driver of the project's design notes
internal static class FrameLoopRuns
{
    /// <summary>One frame as the hosts print it: number and hash, plus what the coverage checks need.</summary>
    public readonly record struct Frame(uint Number, ulong Hash, byte Screen, uint ClockMs, bool Ended);

    /// <summary>
    /// The prototype through a <see cref="GameRunner"/>. <paramref name="advance"/> makes the call (default: directly); a test passes one
    /// that delays it or makes it from another thread.
    /// </summary>
    public static List<Frame> Threaded(uint seed, uint frames, uint quitFrom, Func<GameRunner, FrameInput, FrameOutput>? advance = null)
    {
        using var runner = new GameRunner(PrototypeGame.Main, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));
        var list = new List<Frame>();
        for (uint n = 0; n < frames; n++)
        {
            var input = InputScript.For(seed, n, quitFrom);
            var output = advance is null ? runner.Advance(input) : advance(runner, input);
            list.Add(Of(output));
            if (output.Ended)
            {
                break;
            }
        }
        return list;
    }

    /// <summary>The prototype with the inline exchange: no thread at all.</summary>
    public static List<Frame> Inline(uint seed, uint frames, uint quitFrom)
    {
        var exchange = new InlineExchange(seed, frames, quitFrom);
        try
        {
            PrototypeGame.Main(InputScript.For(seed, 0, quitFrom), exchange);
            exchange.Frames.Add(Of(GameRunner.EndFrame(exchange.Current)));
        }
        catch (InlineExchange.FrameLimitException)
        {
            // the frame limit, like a host that stops calling Advance
        }
        return exchange.Frames;
    }

    /// <summary>A frame's record.</summary>
    public static Frame Of(in FrameOutput output) =>
        new(output.FrameNumber, FrameHasher.Hash(output), output.CursorShape, output.Scene.TimeMs, output.Ended);

    /// <summary>The blocking-host-call exchange: it answers on the game's own stack, from the same input script.</summary>
    // new: replaces nothing; the Darklands / Dark Sun style (the game calls the host) as the reference the game thread must equal
    private sealed class InlineExchange(uint seed, uint frames, uint quitFrom) : IFrameExchange
    {
        public List<Frame> Frames { get; } = [];

        public uint Current { get; private set; }

        public FrameInput Exchange(in FrameOutput output)
        {
            Frames.Add(Of(output));
            if (++Current >= frames)
            {
                throw new FrameLimitException();
            }
            return InputScript.For(seed, Current, quitFrom);
        }

        // new: replaces nothing; ends an inline run at the frame limit
        public sealed class FrameLimitException : Exception;
    }
}

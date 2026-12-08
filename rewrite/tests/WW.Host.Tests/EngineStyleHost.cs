using WW.HostApi;
using WW.Runner;
using WW.Runner.Prototype;

namespace WW.Host.Tests;

/// <summary>
/// A host shaped like a game engine's (Unity's <c>Update</c>, Godot's <c>_Process</c>, Unreal's <c>Tick</c>): it does not own a loop.
/// The engine (<see cref="FakeEngine"/>) calls <see cref="Update"/> once per display frame with that frame's time; the host advances the
/// game only from there, through a fixed-step accumulator (study section 6.4), so one display frame advances the game zero, one or
/// several times. The game's own frame time still comes from the input script, so the hashes stay those of the other hosts.
/// </summary>
// new: replaces nothing in the original; the engine-style host (no engine needed)
internal sealed class EngineStyleHost(uint seed, uint maxFrames, uint quitFrom) : IDisposable
{
    /// <summary>The simulation step the accumulator pays out, in display milliseconds.</summary>
    public const double StepMs = 45.0;

    private readonly GameRunner _runner = new(PrototypeGame.Main);
    private double _accumulated;
    private uint _next;

    /// <summary>"frame hash" lines, as the headless and SDL hosts write them.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>The combined hash of the frames so far (<see cref="FrameHasher.Combine"/>).</summary>
    public ulong Combined { get; private set; } = FrameHasher.CombinedStart;

    /// <summary>The game ended or the frame limit was reached: the engine may stop.</summary>
    public bool Done { get; private set; }

    /// <summary>Display frames that advanced the game 0, 1, 2 or more times (index 3 = 3 or more).</summary>
    public int[] AdvancesPerUpdate { get; } = new int[4];

    /// <summary>The engine's per-display-frame callback.</summary>
    public void Update(double deltaMs)
    {
        var advances = 0;
        _accumulated += deltaMs;
        while (!Done && _accumulated >= StepMs)
        {
            _accumulated -= StepMs;
            var output = _runner.Advance(InputScript.For(seed, _next, quitFrom));
            var hash = FrameHasher.Hash(output);
            Lines.Add($"{output.FrameNumber} {hash:X16}");
            Combined = FrameHasher.Combine(Combined, hash);
            advances++;
            Done = output.Ended || ++_next >= maxFrames;
        }
        AdvancesPerUpdate[Math.Min(advances, 3)]++;
    }

    /// <inheritdoc />
    public void Dispose() => _runner.Dispose();
}

/// <summary>
/// An engine's main loop in miniature: on a thread of its own (the engine's main thread, not the test's), it calls the update callback
/// once per display frame with a display time between 4 and 99 ms (a 250 Hz monitor down to a stall), until told to stop. No real sleeping:
/// the display times are only numbers.
/// </summary>
// new: replaces nothing; stands in for UnityEngine's player loop
internal static class FakeEngine
{
    /// <summary>Runs the loop; throws what the callback threw, or fails after <paramref name="timeLimit"/>.</summary>
    public static void Run(Action<double> update, Func<bool> stop, uint seed, TimeSpan timeLimit)
    {
        Exception? failure = null;
        var engine = new Thread(() =>
        {
            try
            {
                var state = seed | 1;
                while (!stop())
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    // mostly 60-250 Hz, now and then a long frame (a stall, a level load)
                    var deltaMs = state % 20 == 0 ? 60 + (state % 40) : 4 + (state % 13);
                    update(deltaMs);
                }
            }
            catch (Exception e)
            {
                failure = e;
            }
        }) { Name = "fake engine main thread" };
        engine.Start();
        Assert.True(engine.Join(timeLimit), $"the engine loop did not finish within {timeLimit.TotalSeconds} s");
        if (failure is not null)
        {
            throw new InvalidOperationException("the engine's update failed", failure);
        }
    }
}

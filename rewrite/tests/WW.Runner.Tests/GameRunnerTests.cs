using System.Diagnostics;
using WW.HostApi;
using WW.Runner.Prototype;

namespace WW.Runner.Tests;

/// <summary>
/// The game thread and its rendezvous: the same hashes as an inline run, under stress; failures, hangs,
/// stops and misuse reach the host as exceptions within the time limits, never as a hang.
/// </summary>
// new: replaces nothing in the original; the proof. Alone (the "timing" collection): its time limits and sleeps missed under the quick gate's load
[Collection("timing")]
public sealed class GameRunnerTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(1u)]
    [InlineData(2u)]
    [InlineData(77u)]
    public void TheGameThreadGivesTheInlineHashesFrameByFrame(uint seed)
    {
        var inline = FrameLoopRuns.Inline(seed, 4000, 3900);
        var threaded = FrameLoopRuns.Threaded(seed, 4000, 3900);
        Assert.Equal(inline, threaded);
        AssertCovers(threaded);
    }

    /// <summary>
    /// Random input (a new script seed per run), random host-side delays, and Advance from a new host thread at random: many runs,
    /// each equal to its inline run. No wait is unbounded (5 s on the host side), so a hang fails the test instead of freezing it.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void RandomInputDelaysAndHostThreadsChangeNothing()
    {
        var picker = new GameRandomForTests(0x9D2C5681);
        for (var run = 0; run < 40; run++)
        {
            var seed = picker.Next() | 1;
            var frames = 500 + (picker.Next() % 1500);
            var quitFrom = frames - 30;
            var expected = FrameLoopRuns.Inline(seed, frames, quitFrom);
            var actual = FrameLoopRuns.Threaded(seed, frames, quitFrom, (runner, input) =>
            {
                var roll = picker.Next() % 100;
                if (roll < 1)
                {
                    Thread.Sleep(1);                                       // a slow host frame
                }
                else if (roll < 8)
                {
                    Thread.SpinWait((int)(picker.Next() % 5000));          // a little host work
                }
                if (roll % 4 == 0)
                {
                    // another host thread this frame: the runner has no thread affinity on the host side
                    return OnOtherThread(() => runner.Advance(input));
                }
                return runner.Advance(input);
            });
            Assert.True(expected.SequenceEqual(actual), $"run {run} (seed {seed}, {frames} frames) differs from its inline run");
        }
    }

    [Fact]
    public void AGameFailureReachesTheHostAsAnException()
    {
        using var runner = new GameRunner((first, exchange) =>
        {
            var input = first;
            while (input.FrameNumber < 5)
            {
                input = exchange.Exchange(Frame(input));
            }
            throw new InvalidDataException("planted failure");
        }, Short);
        for (uint n = 0; n < 5; n++)
        {
            runner.Advance(Input(n));
        }
        var failure = Assert.Throws<GameThreadException>(() => runner.Advance(Input(5)));
        Assert.IsType<InvalidDataException>(failure.InnerException);
        Assert.Throws<GameThreadException>(() => runner.Advance(Input(6))); // and on every later call
        Assert.False(runner.Ended);
    }

    [Fact]
    public void AGameThatStopsPumpingGivesATimeoutNotAHang()
    {
        using var never = new ManualResetEventSlim(false);
        using var runner = new GameRunner((first, exchange) =>
        {
            exchange.Exchange(Frame(first));
            never.Wait(TimeSpan.FromSeconds(30)); // a game stuck in a loop that forgot to pump
        }, Short);
        runner.Advance(Input(0));
        var clock = Stopwatch.StartNew();
        Assert.Throws<TimeoutException>(() => runner.Advance(Input(1)));
        // a timed wait may end up to a timer tick (about 16 ms on Windows) before the stopwatch reaches it
        Assert.InRange(clock.Elapsed, Short - TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(5));
        Assert.Throws<TimeoutException>(() => runner.Advance(Input(2))); // the runner stays unusable
        never.Set();
    }

    /// <summary>A runner whose game hung is disposed at once: its thread cannot be stopped, so nothing waits for it (the launcher shows without delay).</summary>
    [Fact]
    public void DisposingAfterAHangDoesNotWaitForTheGame()
    {
        using var never = new ManualResetEventSlim(false);
        var runner = new GameRunner((first, exchange) =>
        {
            exchange.Exchange(Frame(first));
            never.Wait(TimeSpan.FromSeconds(30));
        }, Short);
        runner.Advance(Input(0));
        Assert.Throws<TimeoutException>(() => runner.Advance(Input(1)));
        var clock = Stopwatch.StartNew();
        runner.Dispose();
        Assert.True(clock.Elapsed < Short, $"Dispose waited {clock.Elapsed} for a hung game");
        never.Set();
    }

    [Fact]
    public void AHostThatStopsAdvancingFailsTheGameWhenTheGameHasATimeLimit()
    {
        using var runner = new GameRunner(PrototypeGame.Main, Short, gameTimeout: TimeSpan.FromMilliseconds(100));
        runner.Advance(Input(0));
        runner.Advance(Input(1));
        Thread.Sleep(400); // longer than the game's limit
        var failure = Assert.Throws<GameThreadException>(() => runner.Advance(Input(2)));
        Assert.IsType<TimeoutException>(failure.InnerException);
    }

    [Fact]
    public void DisposeUnwindsTheGameThroughItsFinallyBlocks()
    {
        var unwound = false;
        var runner = new GameRunner((first, exchange) =>
        {
            try
            {
                var input = first;
                while (true)
                {
                    input = exchange.Exchange(Frame(input));
                }
            }
            finally
            {
                unwound = true;
            }
        }, Short);
        for (uint n = 0; n < 3; n++)
        {
            runner.Advance(Input(n));
        }
        runner.Dispose();
        Assert.True(unwound);
        Assert.Throws<ObjectDisposedException>(() => runner.Advance(Input(3)));
    }

    [Fact]
    public void ASecondHostCallerIsRefusedAtOnce()
    {
        using var hold = new ManualResetEventSlim(false);
        using var runner = new GameRunner((first, exchange) =>
        {
            var input = exchange.Exchange(Frame(first));
            hold.Wait(TimeSpan.FromSeconds(10)); // frame 1 takes a while
            exchange.Exchange(Frame(input));
        });
        runner.Advance(Input(0));
        var first = new Thread(() => runner.Advance(Input(1)));
        first.Start();
        Thread.Sleep(100); // the first caller is now waiting inside Advance
        Assert.Throws<InvalidOperationException>(() => runner.Advance(Input(1)));
        hold.Set();
        Assert.True(first.Join(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void AnEndedGameGivesOneEndFrameAndThenRefuses()
    {
        using var runner = new GameRunner((first, exchange) => exchange.Exchange(Frame(first)), Short);
        Assert.False(runner.Advance(Input(0)).Ended);
        var last = runner.Advance(Input(1));
        Assert.True(last.Ended);
        Assert.Equal(1u, last.FrameNumber);
        Assert.True(runner.Ended);
        Assert.Throws<InvalidOperationException>(() => runner.Advance(Input(2)));
    }

    /// <summary>The runs go through what a play needs: the status screen, the requester inside it, loads, and the quit at the end.</summary>
    private static void AssertCovers(List<FrameLoopRuns.Frame> run)
    {
        Assert.True(run[^1].Ended, "the run did not end by its quit");
        Assert.Contains(run, f => f.Screen == (byte)PrototypeScreen.Status);
        Assert.Contains(run, f => f.Screen == (byte)PrototypeScreen.Requester);
        // a load sets the world clock back to the saved one (or to 0 for an empty slot)
        var loads = run.Zip(run.Skip(1)).Count(p => !p.Second.Ended && p.Second.ClockMs < p.First.ClockMs);
        Assert.True(loads >= 3, $"only {loads} loads in the run");
        // the world keeps going behind the status screen: its clock moves while that screen is on top
        Assert.Contains(run.Zip(run.Skip(1)), p => p.First.Screen == (byte)PrototypeScreen.Status && p.Second.Screen == (byte)PrototypeScreen.Status && p.Second.ClockMs > p.First.ClockMs);
    }

    // Runs the call on a new thread and waits for it, with a time limit; its exception, if any, is thrown here.
    private static T OnOtherThread<T>(Func<T> call)
    {
        T result = default!;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = call();
            }
            catch (Exception e)
            {
                failure = e;
            }
        });
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "the call on the other thread did not come back");
        return failure is null ? result : throw new InvalidOperationException("the call on the other thread failed", failure);
    }

    private static FrameInput Input(uint n) => new(n, 45, 0, 0, 0, -1);

    private static FrameOutput Frame(in FrameInput input) => new(input.FrameNumber, input.FrameNumber, 0, default);

    // A small deterministic generator for the test's own choices (System.Random would do too; this keeps runs reproducible across .NET versions).
    // new: replaces nothing; test helper
    private sealed class GameRandomForTests(uint state)
    {
        public uint Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }
}

using System.Diagnostics;
using WW.HostApi;
using WW.Runner.Prototype;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// What the two thread switches per frame cost, against the original's
/// 45 ms reference frame. Prints mean, median, 99th and 99.9th percentile and worst case; fails only if the mean or the 99th percentile
/// reaches a tenth of a frame, so a busy machine does not make it flaky (the worst case is reported, not asserted).
/// </summary>
// new: replaces nothing in the original; the measurement. Alone (no other test runs beside it): the gate's quick run, with no slow test to
// space the fast ones out, kept every core busy and made the thread switches miss their time slices
[Collection("timing")]
public sealed class GameRunnerCostTests(ITestOutputHelper output)
{
    private const int Warmup = 2_000;
    private const int Frames = 50_000;
    private const double FrameBudgetMs = 45.0;

    /// <summary>A game that does nothing but pump: each Advance is the bare rendezvous, two thread switches.</summary>
    [Fact]
    public void TheRendezvousCostsFarLessThanAFrame()
    {
        using var runner = new GameRunner((first, exchange) =>
        {
            var input = first;
            while (true)
            {
                input = exchange.Exchange(new FrameOutput(input.FrameNumber, 0, 0, default));
            }
        });
        var times = new double[Frames];
        for (uint n = 0; n < Warmup + Frames; n++)
        {
            var start = Stopwatch.GetTimestamp();
            runner.Advance(new FrameInput(n, 45, 0, 0, 0, -1));
            if (n >= Warmup)
            {
                times[n - Warmup] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }
        var report = Report("bare rendezvous, per Advance", times);
        // the same loop with no thread at all: its worst case is this machine's own noise (preemption, GC, the other jobs running)
        var game = new NoThreadGame();
        for (uint n = 0; n < Warmup + Frames; n++)
        {
            var start = Stopwatch.GetTimestamp();
            game.Advance(new FrameInput(n, 45, 0, 0, 0, -1));
            if (n >= Warmup)
            {
                times[n - Warmup] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }
        Report("baseline, a plain call", times);
        Assert.True(report.Mean < FrameBudgetMs / 10 && report.P99 < FrameBudgetMs / 10, report.Text);
    }

    /// <summary>The whole prototype, threaded against inline: the difference per frame is the frame loop's own cost.</summary>
    [Fact]
    public void ThePrototypeThreadedAgainstInline()
    {
        const uint frames = 20_000;
        FrameLoopRuns.Inline(3, 2_000, uint.MaxValue);   // warm both paths up
        FrameLoopRuns.Threaded(3, 2_000, uint.MaxValue);
        var clock = Stopwatch.StartNew();
        var inline = FrameLoopRuns.Inline(3, frames, uint.MaxValue);
        var inlineMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var threaded = FrameLoopRuns.Threaded(3, frames, uint.MaxValue);
        var threadedMs = clock.Elapsed.TotalMilliseconds;
        Assert.Equal(inline, threaded);
        var text = $"prototype {frames} frames: inline {inlineMs / frames * 1000:F1} us/frame, threaded {threadedMs / frames * 1000:F1} us/frame, "
            + $"difference {(threadedMs - inlineMs) / frames * 1000:F1} us/frame ({(threadedMs - inlineMs) / frames / FrameBudgetMs * 100:F3} % of a 45 ms frame)";
        output.WriteLine(text);
        Console.WriteLine(text);
        Assert.True((threadedMs - inlineMs) / frames < FrameBudgetMs / 10, text);
    }

    private (double Mean, double P99, string Text) Report(string what, double[] ms)
    {
        var sorted = ms.Order().ToArray();
        double At(double q) => sorted[Math.Min(sorted.Length - 1, (int)(q * sorted.Length))];
        var mean = ms.Average();
        var text = $"{what}, {ms.Length} frames: mean {mean * 1000:F1} us, median {At(0.5) * 1000:F1} us, p99 {At(0.99) * 1000:F1} us, "
            + $"p99.9 {At(0.999) * 1000:F1} us, worst {sorted[^1] * 1000:F1} us; mean = {mean / FrameBudgetMs * 100:F3} % of a 45 ms frame";
        output.WriteLine(text);
        Console.WriteLine(text);
        return (mean, At(0.99), text);
    }

    // The baseline's "game": a call that returns a frame, as the rendezvous' game does, without a thread.
    // new: replaces nothing; test helper
    private sealed class NoThreadGame
    {
        public FrameOutput Advance(FrameInput input) => new(input.FrameNumber, 0, 0, default);
    }
}

/// <summary>The tests that measure time: run with no other test beside them.</summary>
[CollectionDefinition("timing", DisableParallelization = true)]
public sealed class TimingCollection;

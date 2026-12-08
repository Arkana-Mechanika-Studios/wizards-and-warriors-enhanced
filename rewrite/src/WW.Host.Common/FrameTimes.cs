using System.Diagnostics;
using System.Globalization;

namespace WW.Host.Common;

/// <summary>
/// Where a window's frame time goes and how evenly frames come: the wall time of each phase of every frame (read the input, simulate, draw, wait for the GPU and the
/// display), the game time each frame passed, the collections and allocations, the bytes copied to the GPU, how far the view moved, and the delay from a walking key
/// going down to the first presented frame whose view has moved. Printed at the end of a <c>--profile</c> run (
/// the project's design notes, frame pacing); <c>--profile-csv FILE</c> writes every frame.
/// </summary>
// new: no original counterpart; the host's own measurement of its window
public sealed class FrameTimes
{
    /// <summary>The phases of one frame, in the order the loop runs them.</summary>
    // new: no original counterpart
    public enum Phase
    {
        /// <summary>Reading the window's events and the held keys.</summary>
        Input,

        /// <summary>The runner's frame: the game's turn and the scene.</summary>
        Simulate,

        /// <summary>The drawing's own work on the CPU (the painters, the draw lists, the commands).</summary>
        Draw,

        /// <summary>Waiting for a swapchain picture (the display's refresh when vsync is on).</summary>
        Present,

        /// <summary>Waiting for the GPU to finish the frame.</summary>
        Gpu,
    }

    /// <summary>One frame's record.</summary>
    /// <param name="Phases">Milliseconds a phase, by <see cref="Phase"/>.</param>
    /// <param name="GameMs">The milliseconds of game time the frame was given.</param>
    /// <param name="Collections">Garbage collections during the frame, generations 0, 1 and 2.</param>
    /// <param name="PauseMs">Milliseconds the garbage collector paused the program during the frame.</param>
    /// <param name="AllocatedBy">Bytes allocated by every thread during the frame, by <see cref="Phase"/> (the game's thread's in Simulate).</param>
    /// <param name="Uploaded">Bytes copied to the GPU.</param>
    /// <param name="TextureBytes">Bytes of new textures made.</param>
    /// <param name="What">What the frame showed (the world, or a screen's kind).</param>
    /// <param name="Moved">How far the view's eye moved since the frame before (world units).</param>
    // new: no original counterpart
    public readonly record struct Frame(double[] Phases, uint GameMs, (int Gen0, int Gen1, int Gen2) Collections, double PauseMs, long[] AllocatedBy, int Uploaded,
        long TextureBytes, string What, float Moved)
    {
        /// <summary>The frame's wall time.</summary>
        public double Total => Phases.Sum();

        /// <summary>Bytes allocated during the frame.</summary>
        public long Allocated => AllocatedBy.Sum();
    }

    private static readonly int PhaseCount = Enum.GetValues<Phase>().Length;
    private readonly List<Frame> _frames = [];
    private readonly List<double> _keyToMotion = [];
    private readonly List<int> _keyToMotionFrames = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double[] _current = new double[PhaseCount];
    private long[] _currentAllocated = new long[PhaseCount];
    private (int, int, int) _collections;
    private long _allocated;
    private TimeSpan _paused;
    private long _phaseStart;
    private long _keyDownAt = -1;
    private int _framesSinceKey;

    /// <summary>The frames recorded.</summary>
    public IReadOnlyList<Frame> Frames => _frames;

    /// <summary>Starts a frame.</summary>
    public void BeginFrame()
    {
        _current = new double[PhaseCount];
        _currentAllocated = new long[PhaseCount];
        _collections = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        _allocated = GC.GetTotalAllocatedBytes(false);
        _paused = GC.GetTotalPauseDuration();
        _phaseStart = _clock.ElapsedTicks;
    }

    /// <summary>Ends the running phase: its time since the last mark is added to the frame.</summary>
    public void Mark(Phase phase)
    {
        var now = _clock.ElapsedTicks;
        _current[(int)phase] += (now - _phaseStart) * 1000.0 / Stopwatch.Frequency;
        _phaseStart = now;
        var allocated = GC.GetTotalAllocatedBytes(false);
        _currentAllocated[(int)phase] += allocated - _allocated;
        _allocated = allocated;
    }

    /// <summary>Moves <paramref name="ms"/> of a phase already marked to another (the waits measured inside the drawing go from Draw to Present and Gpu).</summary>
    public void Move(Phase from, Phase to, double ms)
    {
        ms = Math.Min(ms, _current[(int)from]);
        _current[(int)from] -= ms;
        _current[(int)to] += ms;
    }

    /// <summary>Ends the frame with what it was given and showed.</summary>
    public void EndFrame(uint gameMs = 0, string what = "", int uploaded = 0, long textureBytes = 0, float moved = 0)
    {
        var collections = (GC.CollectionCount(0) - _collections.Item1, GC.CollectionCount(1) - _collections.Item2, GC.CollectionCount(2) - _collections.Item3);
        _frames.Add(new Frame(_current, gameMs, collections, (GC.GetTotalPauseDuration() - _paused).TotalMilliseconds, _currentAllocated, uploaded, textureBytes, what, moved));
    }

    /// <summary>A walking key went down at <paramref name="ticksAgo"/> stopwatch ticks before now (0 = now); the delay runs until <see cref="Presented"/> sees the view move.</summary>
    public void KeyDown(long ticksAgo = 0)
    {
        if (_keyDownAt < 0)
        {
            _keyDownAt = _clock.ElapsedTicks - ticksAgo;
            _framesSinceKey = 0;
        }
    }

    /// <summary>After a present: whether the presented view differs from the frame before. Closes a pending key's delay when it does.</summary>
    public void Presented(bool viewMoved)
    {
        if (_keyDownAt < 0)
        {
            return;
        }
        _framesSinceKey++;
        if (viewMoved)
        {
            _keyToMotion.Add((_clock.ElapsedTicks - _keyDownAt) * 1000.0 / Stopwatch.Frequency);
            _keyToMotionFrames.Add(_framesSinceKey);
            _keyDownAt = -1;
        }
    }

    /// <summary>
    /// The report: per phase the mean, median, 95th and 99th percentiles and the longest in milliseconds; frames per second; the frames much longer than the median
    /// (hitches) and the five longest with what they did; collections and allocation; the game time against the wall's; how evenly the view moved; the key delays.
    /// </summary>
    public string Report()
    {
        if (_frames.Count == 0)
        {
            return "frame times: no frame";
        }
        var lines = new List<string> { $"frame times over {_frames.Count} frames (ms): phase mean median p95 p99 max" };
        foreach (var phase in Enum.GetValues<Phase>())
        {
            lines.Add(Line(phase.ToString(), [.. _frames.Select(f => f.Phases[(int)phase])]));
        }
        double[] totals = [.. _frames.Select(f => f.Total)];
        lines.Add(Line("total", totals));
        lines.Add(F($"  frames per second {1000.0 / totals.Average():F1}"));
        var median = Percentile(totals, 0.5);
        lines.Add(F($"  hitches: {totals.Count(t => t > 2 * median)} frames over twice the median, {totals.Count(t => t > 50)} over 50 ms"));
        lines.Add("  longest: " + string.Join("; ", _frames.Select((f, i) => (f, i)).OrderByDescending(t => t.f.Total).Take(5).Select(t => Describe(t.f, t.i))));
        lines.Add(F($"  collections: gen0 {_frames.Sum(f => f.Collections.Gen0)}, gen1 {_frames.Sum(f => f.Collections.Gen1)}, gen2 {_frames.Sum(f => f.Collections.Gen2)}, ")
            + F($"paused {_frames.Skip(1).Sum(f => f.PauseMs):F1} ms after the first frame (longest {_frames.Skip(1).Select(f => f.PauseMs).DefaultIfEmpty().Max():F1}); ")
            + F($"allocated {_frames.Average(f => f.Allocated) / 1024.0:F0} KB a frame (median {Percentile([.. _frames.Select(f => (double)f.Allocated)], 0.5) / 1024.0:F0} KB: ")
            + string.Join(", ", Enum.GetValues<Phase>().Select(p => F($"{p} {Percentile([.. _frames.Select(f => (double)f.AllocatedBy[(int)p])], 0.5) / 1024.0:F0}"))) + "); "
            + F($"uploaded {_frames.Average(f => f.Uploaded) / 1024.0:F1} KB a frame, new textures {_frames.Sum(f => f.TextureBytes) / 1048576.0:F1} MB"));
        lines.Add(F($"  game time {_frames.Sum(f => (double)f.GameMs):F0} ms against {totals.Sum():F0} ms of wall time ({_frames.Sum(f => (double)f.GameMs) / totals.Sum():P1})"));
        lines.Add("  " + Evenness());
        lines.Add(_keyToMotion.Count == 0
            ? "  key to motion: no key went down"
            : F($"  key to motion: {_keyToMotion.Count} presses, mean {_keyToMotion.Average():F1} ms, max {_keyToMotion.Max():F1} ms, frames {string.Join(",", _keyToMotionFrames)}"));
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The header of <see cref="Summary"/>'s lines.</summary>
    public const string SummaryHeader =
        "screen: frames; first frame ms; later frames median p95 max ms; allocated KB a frame (median); uploaded KB a frame (median); new textures KB after the first frame";

    /// <summary>A line about some frames of one screen (<see cref="SummaryHeader"/>): its first frame, its later frames' times, allocation, copies and new textures.</summary>
    public static string Summary(string name, IReadOnlyList<Frame> frames)
    {
        if (frames.Count < 2)
        {
            return $"{name}: {frames.Count} frame";
        }
        var later = frames.Skip(1).ToArray();
        double[] totals = [.. later.Select(f => f.Total)];
        return F($"{name}: {frames.Count}; {frames[0].Total:F1}; {Percentile(totals, 0.5):F2} {Percentile(totals, 0.95):F2} {totals.Max():F1}; ")
            + F($"{Percentile([.. later.Select(f => (double)f.Allocated)], 0.5) / 1024:F0}; {Percentile([.. later.Select(f => (double)f.Uploaded)], 0.5) / 1024:F1}; ")
            + F($"{later.Sum(f => f.TextureBytes) / 1024.0:F0}");
    }

    /// <summary>Every frame as a line of comma-separated values, a header first.</summary>
    public void WriteCsv(string path)
    {
        var lines = new List<string> { "frame,input,simulate,draw,present,gpu,total,game_ms,gen0,gen1,gen2,pause_ms,allocated,uploaded,texture_bytes,moved,what,allocated_simulate,allocated_draw" };
        lines.AddRange(_frames.Select((f, i) => F($"{i},{f.Phases[0]:F3},{f.Phases[1]:F3},{f.Phases[2]:F3},{f.Phases[3]:F3},{f.Phases[4]:F3},{f.Total:F3},{f.GameMs},")
            + F($"{f.Collections.Gen0},{f.Collections.Gen1},{f.Collections.Gen2},{f.PauseMs:F2},{f.Allocated},{f.Uploaded},{f.TextureBytes},{f.Moved:F2},{f.What},")
            + F($"{f.AllocatedBy[(int)Phase.Simulate]},{f.AllocatedBy[(int)Phase.Draw]}")));
        File.WriteAllLines(path, lines);
    }

    // how evenly the view moved while it moved on consecutive frames: a frame's step against the step before (at a steady refresh a smooth motion moves the same each
    // frame; the script's changes of motion are a few frames among hundreds), and the game milliseconds the moving frames were given
    private string Evenness()
    {
        var moving = _frames.Where((f, i) => f.Moved > 0 && i > 0 && _frames[i - 1].Moved > 0).ToList();
        if (moving.Count < 10)
        {
            return "evenness: the view moved on fewer than 10 consecutive frames";
        }
        double[] steps = [.. moving.Select(f => (double)f.Moved)];
        double[] changes = [.. steps.Skip(1).Select((s, i) => Math.Abs(s - steps[i]) / ((s + steps[i]) / 2))];
        return F($"evenness over {moving.Count} moving frames: step {steps.Average():F1} units, a step differs from the one before by {changes.Average():P1} (median ")
            + F($"{Percentile(changes, 0.5):P1}, p95 {Percentile(changes, 0.95):P1}); game ms a frame ")
            + string.Join(" ", moving.GroupBy(f => f.GameMs).OrderBy(g => g.Key).Select(g => F($"{g.Key}:{g.Count()}")));
    }

    private static string Describe(Frame f, int index) =>
        F($"#{index} {f.Total:F1} ms ({f.What}; in {f.Phases[0]:F1} sim {f.Phases[1]:F1} draw {f.Phases[2]:F1} present {f.Phases[3]:F1} gpu {f.Phases[4]:F1}")
        + (f.Collections != (0, 0, 0) ? F($", gc {f.Collections.Gen0}/{f.Collections.Gen1}/{f.Collections.Gen2} paused {f.PauseMs:F1}") : "")
        + (f.Uploaded > 0 ? F($", up {f.Uploaded / 1024.0:F0} KB") : "")
        + (f.TextureBytes > 0 ? F($", new textures {f.TextureBytes / 1024.0:F0} KB") : "") + ")";

    private static string Line(string name, double[] values) =>
        F($"  {name,-9} {values.Average(),7:F2} {Percentile(values, 0.5),7:F2} {Percentile(values, 0.95),7:F2} {Percentile(values, 0.99),7:F2} {values.Max(),7:F2}");

    private static double Percentile(double[] values, double p)
    {
        var sorted = values.Order().ToArray();
        return sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * p))];
    }

    private static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}

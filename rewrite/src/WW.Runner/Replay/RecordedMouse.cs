using System.Globalization;

namespace WW.Runner.Replay;

/// <summary>
/// The original's mouse motion in the user's session: every answer of <c>GetMouseDelta_</c>, by the state trace's line it came after,
/// in order. The mouse's motion is the platform's input (the mouse timer fills it from the cursor), so a replay feeds it to the ported <c>ProcessMouseIO_</c> as a
/// recorded seam. Written by trace.c's <c>D6PLAT_TRACE_MOUSE</c> (frame, caller, x, y, cursor x, cursor y), kept beside the session's baselines.
/// </summary>
// orig: GetMouseDelta_ (mousetim.c), _gMouseDelta (mousetim.c); trace.c D6PLAT_TRACE_MOUSE
public sealed class RecordedMouse
{
    /// <summary>The file beside the session's baselines.</summary>
    public const string File = "baseline-mouse.tsv";

    private readonly Dictionary<int, List<(int X, int Y)>> _byLine = [];

    /// <summary>The motions read after a line, in order (none: an empty list).</summary>
    public IReadOnlyList<(int X, int Y)> After(int line) => _byLine.TryGetValue(line, out var m) ? m : [];

    /// <summary>The recording's lines (the caller's reader: the runner reads no file), or null where the session has none.</summary>
    public static RecordedMouse? Parse(string[]? lines)
    {
        if (lines is null)
        {
            return null;
        }
        var mouse = new RecordedMouse();
        foreach (var line in lines)
        {
            var f = line.Split('\t');
            if (f.Length < 4)
            {
                continue;
            }
            var frame = int.Parse(f[0], CultureInfo.InvariantCulture);
            if (!mouse._byLine.TryGetValue(frame, out var list))
            {
                mouse._byLine[frame] = list = [];
            }
            list.Add((int.Parse(f[2], CultureInfo.InvariantCulture), int.Parse(f[3], CultureInfo.InvariantCulture)));
        }
        return mouse;
    }
}

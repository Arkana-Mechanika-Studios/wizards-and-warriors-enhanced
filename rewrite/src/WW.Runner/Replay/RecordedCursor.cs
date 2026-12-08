using System.Globalization;

namespace WW.Runner.Replay;

/// <summary>
/// The original's cursor where a loop the world loop entered reads it itself: the tilt slider's (<c>ScrollCamUD_</c>) and the name bar's drag
/// (<c>DragPC_</c>). These loops call no <c>GetMouseDelta_</c>, so the mouse trace has no line for their frames, and the script's rows are not where the
/// game's cursor lands (GOG's mouse code). Written by trace.c's <c>D6PLAT_TRACE_MOUSE</c> (frame, reading instruction, x, y), kept beside the session's
/// baselines. The last read of a frame stands for it.
/// </summary>
// orig: ScrollCamUD_ (d6spoke.c), DragPC_ (d6spoke.c); _gMousepos (mousetim.c)
public sealed class RecordedCursor
{
    /// <summary>The file beside the session's baselines.</summary>
    public const string File = "baseline-cursor.tsv";

    private readonly Dictionary<int, (short X, short Y)> _byFrame = [];

    /// <summary>The cursor a loop read in the frame (the state trace's line), or null where none read it.</summary>
    public (short X, short Y)? At(int frame) => _byFrame.TryGetValue(frame, out var c) ? c : null;

    /// <summary>The recording's lines (the caller's reader), or null where the session has none.</summary>
    public static RecordedCursor? Parse(string[]? lines)
    {
        if (lines is null)
        {
            return null;
        }
        var cursor = new RecordedCursor();
        foreach (var line in lines)
        {
            var f = line.Split('\t');
            if (f.Length < 4 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var frame))
            {
                continue;
            }
            cursor._byFrame[frame] = (short.Parse(f[2], CultureInfo.InvariantCulture), short.Parse(f[3], CultureInfo.InvariantCulture));
        }
        return cursor;
    }
}

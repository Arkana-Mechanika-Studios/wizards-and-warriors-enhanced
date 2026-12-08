using WW.HostApi;

namespace WW.Runner.Replay;

// new: the replay's cursor in the loops the world loop entered
public sealed partial class SessionReplay
{
    /// <summary>The original's cursor where the tilt slider's and the name bar's loops read it (no world turn of their own); null: the script's rows.</summary>
    public RecordedCursor? Cursor { get; set; }

    // RECORDED SEAM "cursor": in a loop the world loop entered, the game's own cursor where the loop read it, not the script's row
    private FrameInput WithRecordedCursor(FrameInput input, int frame) =>
        Cursor?.At(frame) is { } cursor && !_worldTurns.ContainsKey(frame) ? input with { MouseX = cursor.X, MouseY = cursor.Y } : input;
}

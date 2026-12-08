using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// Plays a <see cref="SceneRecording"/> back as frames, with no game core: frame <c>n</c> of the host is recorded frame <c>n</c>.
/// This is what lets hosts be built and compared on real data before any simulation exists (study section 4.2).
/// </summary>
// new: no original counterpart; the scene viewer's frame source
public sealed class SceneReplay(SceneRecording recording) : IFrameSource
{
    /// <summary>The recording being played (hosts read the model and BSP names from it).</summary>
    public SceneRecording Recording { get; } = recording;

    /// <inheritdoc />
    public int FrameCount => Recording.Frames.Count;

    /// <inheritdoc />
    public FrameOutput Advance(FrameInput input)
    {
        var index = (int)Math.Min(input.FrameNumber, (uint)(Recording.Frames.Count - 1));
        var frame = Recording.Frames[index];
        return new FrameOutput(frame.FrameNumber, StateHash: 0, CursorShape: 0, frame.Scene);
    }
}

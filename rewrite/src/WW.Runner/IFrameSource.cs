using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// Whatever produces frames for a host: the game runner, or a replay of recorded scenes. A host sees only this shape,
/// so it cannot tell which one it drives.
/// </summary>
// new: no original counterpart; the door of section 2.1 made explicit so a scene replay can stand in for the game
public interface IFrameSource
{
    /// <summary>Number of frames available, or -1 when the source is open ended (the game).</summary>
    int FrameCount { get; }

    /// <summary>Produces the frame for <paramref name="input"/>; a replay answers with the recorded frame number <see cref="FrameInput.FrameNumber"/>.</summary>
    FrameOutput Advance(FrameInput input);
}

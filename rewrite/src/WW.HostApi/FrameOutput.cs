namespace WW.HostApi;

/// <summary>
/// Everything the game hands back to the host after one frame. The core never calls the host: the host reads this.
/// The 3D scene, the 2D screen, the frame's sound requests and its music request are here; picking is not part of it yet.
/// </summary>
/// <param name="FrameNumber">Number of the frame.</param>
/// <param name="StateHash">Hash of the game state after the frame (0 for a scene replay: it has no game state).</param>
/// <param name="CursorShape">Mouse cursor to show.</param>
/// <param name="Scene">The 3D scene of the frame.</param>
// new: replaces the direct drawing, sound calls and cursor changes of the original
public readonly record struct FrameOutput(uint FrameNumber, ulong StateHash, byte CursorShape, SceneFrame Scene)
{
    /// <summary>True on the last frame of a game that has ended (the player quit): the host closes; nothing follows.</summary>
    public bool Ended { get; init; }

    /// <summary>The 2D screen of the frame; its kind is <see cref="ScreenKind.None"/> while the world is shown.</summary>
    public ScreenFrame Screen { get; init; }

    /// <summary>The party a town screen shows at the right (read only, no rule reads it); empty while the world is shown.</summary>
    public ScreenParty Party { get; init; }

    /// <summary>The sound requests of the frame (empty when it asks for none). Presentation only: not in the frame's hash, no rule reads it.</summary>
    public SoundFrame Sounds { get; init; }

    /// <summary>The frame's music request (none when the music goes on as it is). Presentation only, as <see cref="Sounds"/>.</summary>
    public MusicRequest Music { get; init; }
}

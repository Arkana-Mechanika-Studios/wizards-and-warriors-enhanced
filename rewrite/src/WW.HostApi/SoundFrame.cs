namespace WW.HostApi;

/// <summary>What a sound request asks of the host.</summary>
// new: the original's calls of its sound driver (Audio__WavePlay_, Audio__WavePlay_Ex_, Audio__WaveSetVolPan_, Audio__WaveStopDup_, audioc.c) as requests
public enum SoundAction : byte
{
    /// <summary>Start a sound file.</summary>
    Play = 0,
    /// <summary>Stop the sound playing on a voice.</summary>
    Stop = 1,
    /// <summary>Change the volume and pan of the sound playing on a voice.</summary>
    Level = 2,
    /// <summary>Stop every sound (a change of level or screen).</summary>
    StopAll = 3,
}

/// <summary>Which of the player's volumes a sound is played at.</summary>
// new: the original's volume sliders (SoundOptions_Update_, config.c) scale its sound effects, its speech and its ambient sounds apart, under a master volume
public enum SoundKind : byte
{
    /// <summary>A sound effect of the world: creatures, fights, spells, objects.</summary>
    Effect = 0,
    /// <summary>Speech: a member's or a character's spoken line, the narrator.</summary>
    Speech = 1,
    /// <summary>An ambient sound: the land's and the dungeons' background, a building's.</summary>
    Ambient = 2,
    /// <summary>An interface sound (a click, a refusal, a building's welcome): only the master volume applies.</summary>
    Interface = 3,
}

/// <summary>
/// One sound request of a frame. The volume and the pan are the game's own, in hundredths of a decibel: volume up to 0 (as recorded), -10,000 or below silent, pan from
/// -10,000 (left only) to 10,000 (right only); the host applies the player's volumes over them. A request that names a voice (not 0) can later be stopped or
/// changed through it; voice 0 is a sound played to its end.
/// </summary>
/// <param name="action">What is asked.</param>
/// <param name="voice">The voice the request is about (0: none; with <see cref="SoundAction.Play"/>, a sound that is never stopped or changed).</param>
/// <param name="sound">The sound's number in the game's sound list (the effects'), -1 for a file that has none (speech).</param>
/// <param name="kind">Which of the player's volumes applies.</param>
/// <param name="volume">The volume, 0 and below (-10,000 or below: silent).</param>
/// <param name="pan">The pan, -10,000 to 10,000.</param>
/// <param name="looping">The sound starts again at its end until it is stopped.</param>
/// <param name="pathStart">Where a speech file's path (relative to the game's folder, '/' between folders) starts in <see cref="SoundFrame.Paths"/>.</param>
/// <param name="pathLength">The path's length; 0 for a sound of the sound list (its <paramref name="sound"/> number names it) and for a request that plays no file.</param>
// new: replaces the original's direct calls of its sound driver
public readonly struct SoundRequest(SoundAction action, int voice, int sound, SoundKind kind, int volume, int pan, bool looping, int pathStart, int pathLength)
{
    /// <summary>What is asked.</summary>
    public SoundAction Action { get; } = action;

    /// <summary>The voice the request is about; 0 for none.</summary>
    public int Voice { get; } = voice;

    /// <summary>The sound's number in the game's sound list (the runner's sound assets find its file); -1 for none.</summary>
    public int Sound { get; } = sound;

    /// <summary>Which of the player's volumes applies.</summary>
    public SoundKind Kind { get; } = kind;

    /// <summary>The volume in hundredths of a decibel, 0 and below (-10,000 or below: silent).</summary>
    public int Volume { get; } = volume;

    /// <summary>The pan in hundredths of a decibel, -10,000 (left only) to 10,000 (right only).</summary>
    public int Pan { get; } = pan;

    /// <summary>The sound starts again at its end until it is stopped.</summary>
    public bool Looping { get; } = looping;

    /// <summary>Where the file's path starts in <see cref="SoundFrame.Paths"/>.</summary>
    public int PathStart { get; } = pathStart;

    /// <summary>The path's length.</summary>
    public int PathLength { get; } = pathLength;
}

/// <summary>
/// The sound requests of one frame, in the order the game made them, and the pool of their files' paths. Both arrays are owned by the runner and valid until the next
/// frame is produced; a pointer and a count each, so that the struct stays blittable. Empty in a frame that asks for no sound.
/// </summary>
// new: replaces the sound calls of the original's frame
public readonly unsafe struct SoundFrame(SoundRequest* requests, int requestCount, char* paths, int pathsLength)
{
    /// <summary>First of <see cref="RequestCount"/> requests.</summary>
    public SoundRequest* Requests { get; } = requests;

    /// <summary>Number of requests.</summary>
    public int RequestCount { get; } = requestCount;

    /// <summary>The paths' characters.</summary>
    public char* Paths { get; } = paths;

    /// <summary>Number of the paths' characters.</summary>
    public int PathsLength { get; } = pathsLength;

    /// <summary>The requests as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SoundRequest> RequestSpan => Requests == null ? default : new ReadOnlySpan<SoundRequest>(Requests, RequestCount);

    /// <summary>The path of a request's file (empty for none).</summary>
    public ReadOnlySpan<char> PathOf(in SoundRequest request) =>
        Paths == null || request.PathLength == 0 ? default : new ReadOnlySpan<char>(Paths + request.PathStart, request.PathLength);
}

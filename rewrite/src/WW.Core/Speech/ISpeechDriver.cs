namespace WW.Core.Speech;

/// <summary>
/// The sound driver as the speech queue asks it: whether a speech file is there and loads, its play started, and whether it has stopped. Only the answers are
/// game state (the talk bits and the dialog's timing wait on them); the sound itself is the platform's.
/// </summary>
// new: the boundary of the speech queue (CheckSFXQueue_, soundefx.c) towards audioc.c and the C library
public interface ISpeechDriver
{
    /// <summary>The file at <paramref name="path"/> (relative to the game's folder) is looked for and loaded: its handle, or -1 when it is missing or does not load.</summary>
    // orig: CheckSFXQueue_ (soundefx.c); its _access_ test, then Audio__WaveInit_ (audioc.c)
    int Open(string path);

    /// <summary>
    /// The loaded file starts playing: the instance playing it, or a negative value when none started. <paramref name="kind"/> and <paramref name="speaker"/> tell
    /// where it is heard (an NPC's or a member's line from the speaker's head, a guildmaster's or the narrator's from nowhere).
    /// </summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c) seam: sound output; CheckSFXQueue_ (soundefx.c) plays kinds 'C' and 'P' as type 7, 'K' and 'N' as type 8
    int Play(int handle, short kind, int speaker);

    /// <summary>Whether the instance has stopped: its buffer stopped or lost, or its status could not be read (an instance below 0 has none).</summary>
    // orig: Audio__WaveStatus_ (audioc.c) seam; CheckSFXQueue_ (soundefx.c) takes the tags POST and TSOL or a failed call as stopped
    bool Stopped(int handle, int instance);

    /// <summary>The loaded file is let go.</summary>
    // orig: Audio__WaveFini_ (audioc.c) seam
    void Close(int handle);
}

namespace WW.Core.Composition;

/// <summary>The speech files as the game's folder has them: the folders, whether a file is there, its play time in ms.</summary>
// new: the start's view of the speech files
public sealed record SpeechFileFacts(Speech.SpeechFolders Folders, Func<string, bool> Exists, Func<string, int> PlayMs)
{
    /// <summary>No speech files.</summary>
    public static SpeechFileFacts None { get; } = new(Speech.SpeechFolders.Default, _ => false, _ => 0);
}

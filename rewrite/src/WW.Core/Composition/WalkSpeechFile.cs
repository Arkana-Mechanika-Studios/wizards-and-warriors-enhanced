namespace WW.Core.Composition;

// a loaded speech file: its path, its play time once started, the time played
// new: the walk's driver's own record
internal sealed class LoadedSpeech(string path)
{
    public string Path { get; } = path;
    public int Length;
    public int Played;
    public bool Started;
}

namespace WW.Runner.Assets;

/// <summary>
/// Read access to the player's game folder, implemented by the host (the runner and the content readers do no I/O).
/// Paths are relative to the game folder with forward slashes, in the case the original uses; the lookup ignores case, as Windows does.
/// </summary>
// new: no original counterpart; the original opens files by relative path with fopen
public interface IGameFiles
{
    /// <summary>True if the file exists.</summary>
    bool Exists(string path);

    /// <summary>The whole file.</summary>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    byte[] Read(string path);

    /// <summary>
    /// The file as a stream that seeks, for a file read a piece at a time (a movie); the caller closes it. A host with the folder on disk opens the file;
    /// the default holds it whole.
    /// </summary>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    Stream Open(string path) => new MemoryStream(Read(path), writable: false);
}

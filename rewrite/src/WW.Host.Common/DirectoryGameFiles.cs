using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>
/// The game folder on disk, as <see cref="IGameFiles"/> (a game copy, never the install). Names are found whatever their case
/// (<see cref="CaseInsensitivePaths"/>; <paramref name="paths"/> is the disk's unless a test gives another).
/// </summary>
// new: no original counterpart; hosts do the file access the runner must not
public sealed class DirectoryGameFiles(string root, CaseInsensitivePaths? paths = null) : IGameFiles
{
    private readonly CaseInsensitivePaths _paths = paths ?? CaseInsensitivePaths.Disk;

    /// <inheritdoc />
    public bool Exists(string path) => _paths.FindFile(Path.Combine(root, path)) is not null;

    /// <inheritdoc />
    public byte[] Read(string path) => File.ReadAllBytes(OnDisk(path));

    /// <inheritdoc />
    public Stream Open(string path) => File.OpenRead(OnDisk(path));

    // the file as it is on the disk; a missing file keeps its given name, so the exception names what was asked for
    private string OnDisk(string path) => _paths.FindFile(Path.Combine(root, path)) ?? Path.Combine(root, path);
}

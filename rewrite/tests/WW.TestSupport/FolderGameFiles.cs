using WW.Runner.Assets;

namespace WW.TestSupport;

/// <summary>The player's game files read from a folder (a copy of the game, never the install).</summary>
// new: replaces nothing in the original; test support. The adapter the tests wrote once each, now written once
public sealed class FolderGameFiles(string root) : IGameFiles
{
    /// <summary>True when <paramref name="path"/> (relative to the folder) is a file.</summary>
    public bool Exists(string path) => File.Exists(Path.Combine(root, path));

    /// <summary>The bytes of the file <paramref name="path"/> (relative to the folder).</summary>
    public byte[] Read(string path) => File.ReadAllBytes(Path.Combine(root, path));

    /// <summary>The file <paramref name="path"/> (relative to the folder) opened for reading.</summary>
    public Stream Open(string path) => File.OpenRead(Path.Combine(root, path));
}

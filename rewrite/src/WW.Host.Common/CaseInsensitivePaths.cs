using System.Collections.Concurrent;

namespace WW.Host.Common;

/// <summary>
/// Finds a file or a folder whatever the case of its name, as Windows does: the path as given when it is there, else each part of it as the original behaves against its
/// folder's listing with case ignored (<c>Data/d6item.dat</c> finds <c>DATA/D6ITEM.DAT</c>). The original's files are named in mixed case and the original
/// opens them by names of its own case (fopen on Windows), so on a file system that tells case apart (Linux) a plain open misses them. Where the file
/// system ignores case (Windows, macOS's default) the path is used as given and no folder is listed: nothing changes there.
/// Every opening of the player's game folder, of the saves folder and of the work folder goes through <see cref="Disk"/>.
/// When two names differ only in case (possible on Linux), the exact one wins, else the first in ordinal order.
/// </summary>
// new: no original counterpart; the original runs on Windows only, whose file system ignores case
public sealed class CaseInsensitivePaths
{
    private readonly Func<string, bool> _fileExists;
    private readonly Func<string, bool> _folderExists;
    private readonly Func<string, IEnumerable<string>> _entries;
    private readonly Func<string, DateTime> _written;
    private readonly bool _systemIgnoresCase;

    // each folder's names by their case-folded form, kept while the folder's write time is the same (a file made, removed or renamed in it changes
    // that time): the game folder is asked thousands of times at a level's start, for files that are there and files that are not
    private readonly ConcurrentDictionary<string, (DateTime Written, ILookup<string, string> Names)> _listings = new(StringComparer.Ordinal);

    /// <summary>The lookup over the given file system.</summary>
    /// <param name="fileExists">Whether a file is there under exactly this name (case told apart where the file system does).</param>
    /// <param name="folderExists">Whether a folder is there under exactly this name.</param>
    /// <param name="entries">The full paths of a folder's files and folders.</param>
    /// <param name="written">A folder's last write time (its listing is read again when it changes).</param>
    /// <param name="systemIgnoresCase">The file system ignores case itself: the path is only ever used as given.</param>
    public CaseInsensitivePaths(Func<string, bool> fileExists, Func<string, bool> folderExists, Func<string, IEnumerable<string>> entries,
        Func<string, DateTime> written, bool systemIgnoresCase)
    {
        (_fileExists, _folderExists, _entries, _written, _systemIgnoresCase) = (fileExists, folderExists, entries, written, systemIgnoresCase);
    }

    /// <summary>The real file system: Windows and macOS ignore case, Linux and the other systems tell it apart.</summary>
    public static CaseInsensitivePaths Disk { get; } =
        new(File.Exists, Directory.Exists, Directory.EnumerateFileSystemEntries, Directory.GetLastWriteTimeUtc, OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());

    /// <summary>The file's path as it is on the disk, or null when there is no such file in any case.</summary>
    public string? FindFile(string path) => Find(path, wantFile: true);

    /// <summary>The folder's path as it is on the disk, or null when there is no such folder in any case.</summary>
    public string? FindFolder(string path) => Find(path, wantFile: false);

    /// <summary>
    /// The path to write a file to: the file's own when it is there in another case (it is replaced, not doubled), else the name as given in its folder as
    /// it is on the disk (the folder in any case; the name as given when the folder is not there yet: it is made).
    /// </summary>
    public string ForWriting(string path)
    {
        if (FindFile(path) is { } existing)
        {
            return existing;
        }
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        var folder = Path.GetDirectoryName(trimmed);
        return string.IsNullOrEmpty(folder) ? path : Path.Combine(FindFolder(folder) ?? folder, Path.GetFileName(trimmed));
    }

    private string? Find(string path, bool wantFile)
    {
        if (Exists(path, wantFile))
        {
            return path;
        }
        if (_systemIgnoresCase || path.Length == 0)
        {
            return null;
        }
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        var name = Path.GetFileName(trimmed);
        var parent = Path.GetDirectoryName(trimmed);
        if (name.Length == 0 || name is "." or ".." || parent is null)
        {
            return null; // a root, or a part that names no entry
        }
        var folder = parent.Length == 0 ? "." : _folderExists(parent) ? parent : FindFolder(parent);
        if (folder is null)
        {
            return null;
        }
        foreach (var onDisk in Names(folder)[name].Order(StringComparer.Ordinal))
        {
            var candidate = parent.Length == 0 ? onDisk : Path.Combine(folder, onDisk);
            if (Exists(candidate, wantFile))
            {
                return candidate;
            }
        }
        return null;
    }

    private bool Exists(string path, bool wantFile) => wantFile ? _fileExists(path) : _folderExists(path);

    // the folder's entry names by case-folded name, read again when the folder was written since; a folder that cannot be read has none
    private ILookup<string, string> Names(string folder)
    {
        try
        {
            var written = _written(folder);
            if (_listings.TryGetValue(folder, out var known) && known.Written == written)
            {
                return known.Names;
            }
            var names = _entries(folder).Select(e => Path.GetFileName(e)).ToLookup(n => n, StringComparer.OrdinalIgnoreCase);
            _listings[folder] = (written, names);
            return names;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>().ToLookup(n => n, StringComparer.OrdinalIgnoreCase);
        }
    }
}

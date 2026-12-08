namespace WW.Host.Common;

/// <summary>
/// A file written so that a crash or a kill during the write never leaves it torn: the bytes go to a temporary file beside it (<c>NAME.tmp</c>), flushed to
/// the disk, which then takes the file's place in one move; with a backup, the file it replaces is copied to <c>NAME.bak</c> first. The bytes are the
/// caller's, unchanged: only how they reach the disk differs from a plain write.
/// </summary>
// new: no original counterpart; the original writes its files in place (fopen and fwrite: SaveCurrentGame_, ConfigOptions_Write_), so a kill mid-write tears
// them (original-register.md 8.22)
internal static class SafeFile
{
    /// <summary>The temporary file's suffix.</summary>
    public const string TempSuffix = ".tmp";

    /// <summary>The backup's suffix.</summary>
    public const string BackupSuffix = ".bak";

    /// <summary>Writes the bytes to the file (its folder made if needed) through a temporary file and a move.</summary>
    /// <param name="path">The file.</param>
    /// <param name="bytes">Its new contents.</param>
    /// <param name="backup">The file it replaces is first copied to <c>NAME.bak</c> (not when there is none, or when <paramref name="keepOld"/> says it is unfit).</param>
    /// <param name="keepOld">Whether the file now there is fit to be the backup (a torn file is not: the older backup is kept); null: always.</param>
    public static void Write(string path, ReadOnlySpan<byte> bytes, bool backup = false, Func<string, bool>? keepOld = null)
    {
        var full = Path.GetFullPath(path);
        if (Path.GetDirectoryName(full) is { } folder)
        {
            Directory.CreateDirectory(folder);
        }
        var temp = full + TempSuffix;
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        if (backup && File.Exists(full) && (keepOld?.Invoke(full) ?? true))
        {
            File.Copy(full, full + BackupSuffix, overwrite: true);
        }
        File.Move(temp, full, overwrite: true);
    }
}

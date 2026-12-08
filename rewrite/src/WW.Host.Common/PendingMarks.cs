using System.Globalization;
using System.Text.Json;
using WW.Recording.Marks;

namespace WW.Host.Common;

/// <summary>The marks waiting on disk for a report, as one book (numbered from 1, oldest first) and the folders they were read from.</summary>
/// <param name="Book">The marks and their pictures, as a report packs them (the newest <see cref="MarkBook.Limit"/>).</param>
/// <param name="Folders">Every folder read, removed once a report holds the marks.</param>
// new: not in the original; the pending marks read for a report
internal sealed record PendingSet(MarkBook Book, IReadOnlyList<string> Folders)
{
    /// <summary>The folders are deleted: the marks are in a report now.</summary>
    public void Remove()
    {
        foreach (var folder in Folders)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a folder in use stays; its mark joins the next report
            }
        }
    }
}

/// <summary>
/// The glitch marks not yet in a report, each kept on disk as it is made: <c>reports\marks-pending\RUN-NNN\</c> holds the mark's <c>mark.json</c> and its pictures. A
/// report (Ctrl-F12, the launcher's link, after a crash) picks them all up, whichever run made them, and removes them once its zip is written.
/// </summary>
// new: not in the original; marks that survive the end of the program (rewrite/public/the project's design notes)
internal static class PendingMarks
{
    /// <summary>The folder the pending marks are in, under the reports' folder.</summary>
    public const string FolderName = "marks-pending";

    /// <summary>The name of a mark's data in its folder.</summary>
    public const string MarkFile = "mark.json";

    /// <summary>What a mark of an earlier run is told by in a report (its frame is not in that report's recording).</summary>
    public const string EarlierRun = "[from an earlier run: this report's recording is not of it] ";

    /// <summary>A run's name for its marks' folders: its start time.</summary>
    public static string NewRun() => DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>The pending marks' folder beside a settings file.</summary>
    public static string FolderBeside(string settingsPath) => Path.Combine(ReportPacker.FolderBeside(settingsPath), FolderName);

    /// <summary>Writes a mark (its data and pictures) to its own folder; returns the folder. The folder appears whole (written aside, then renamed).</summary>
    public static string Save(string settingsPath, string run, GlitchMark mark, IReadOnlyDictionary<string, byte[]> pictures)
    {
        var folder = Path.Combine(FolderBeside(settingsPath), $"{run}-{mark.Number:D3}");
        var aside = folder + ".part";
        if (Directory.Exists(aside))
        {
            Directory.Delete(aside, recursive: true);
        }
        Directory.CreateDirectory(aside);
        File.WriteAllBytes(Path.Combine(aside, MarkFile), GlitchMark.ToJson([mark]));
        foreach (var (name, bytes) in pictures)
        {
            File.WriteAllBytes(Path.Combine(aside, name), bytes);
        }
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
        Directory.Move(aside, folder);
        return folder;
    }

    /// <summary>The marks waiting.</summary>
    public static int Count(string settingsPath) => Folders(settingsPath).Count;

    /// <summary>
    /// Reads every pending mark into one book, renumbered from 1 in the order they were made. A mark of a run other than <paramref name="currentRun"/> says so in its
    /// note (null: all are of the run the report's recording holds). A folder that cannot be read is left where it is.
    /// </summary>
    public static PendingSet Collect(string settingsPath, string? currentRun)
    {
        var book = new MarkBook();
        var read = new List<string>();
        foreach (var folder in Folders(settingsPath))
        {
            try
            {
                if (Read(folder, currentRun is not null && !Path.GetFileName(folder).StartsWith(currentRun + "-", StringComparison.Ordinal), book.NextNumber) is { } found)
                {
                    book.Add(found.Mark, found.Pictures);
                    read.Add(folder);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Console.Error.WriteLine($"report: the pending mark {Path.GetFileName(folder)} could not be read: {e.Message}");
            }
        }
        return new PendingSet(book, read);
    }

    // the mark folders (a half-written one, ".part", is not one), oldest first
    private static List<string> Folders(string settingsPath)
    {
        var root = FolderBeside(settingsPath);
        return Directory.Exists(root)
            ? [.. Directory.EnumerateDirectories(root).Where(d => !d.EndsWith(".part", StringComparison.Ordinal) && File.Exists(Path.Combine(d, MarkFile))).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal)]
            : [];
    }

    // a mark and its pictures from its folder, numbered and its pictures named for its place in the book
    private static (GlitchMark Mark, Dictionary<string, byte[]> Pictures)? Read(string folder, bool earlier, int number)
    {
        if (GlitchMark.FromJson(File.ReadAllBytes(Path.Combine(folder, MarkFile))) is not [var mark])
        {
            return null;
        }
        var pictures = new Dictionary<string, byte[]>();
        string Moved(string old, string name)
        {
            var path = Path.Combine(folder, old);
            if (old.Length == 0 || Path.GetFileName(old) != old || !File.Exists(path))
            {
                return "";
            }
            pictures[name] = File.ReadAllBytes(path);
            return name;
        }
        var picture = Moved(mark.Picture, MarkBook.PictureName(number));
        var spots = mark.Spots.Select((s, i) => s with { Crop = Moved(s.Crop, MarkBook.CropName(number, i + 1)) }).ToList();
        return (mark with { Number = number, Note = (earlier ? EarlierRun : "") + mark.Note, Picture = picture, Spots = spots }, pictures);
    }
}

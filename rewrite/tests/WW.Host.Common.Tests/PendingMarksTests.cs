using System.IO.Compression;
using System.Text;
using WW.Recording.Marks;

namespace WW.Host.Common.Tests;

/// <summary>Glitch marks kept on disk as they are made, picked up by a later report, said on exit and included in a crash report (rewrite/public/the project's design notes).</summary>
// new: tests of the pending marks
[Collection("console")]
public sealed class PendingMarksTests
{
    private static string Settings()
    {
        var home = Directory.CreateTempSubdirectory("ww-pending-").FullName;
        var settings = Path.Combine(home, "settings.json");
        File.WriteAllText(settings, "{}");
        return settings;
    }

    private static GlitchMark Mark(int number, string note) => new(number, 1, 100 + number, "00000000DEADBEEF", note, "software renderer", 640, 480, "world", "camera",
        MarkBook.PictureName(number), [new MarkSpot(10, 20, 10, 20, MarkBook.CropName(number, 1), PointFacts.Nothing)]);

    private static Dictionary<string, byte[]> Pictures(int number, byte tag) =>
        new() { [MarkBook.PictureName(number)] = [tag, 1], [MarkBook.CropName(number, 1)] = [tag, 2] };

    /// <summary>A mark is on disk the moment it is saved (its data and its pictures), and a half-written one is not counted.</summary>
    [Fact]
    public void AMarkIsOnDiskAsSoonAsItIsMade()
    {
        var settings = Settings();
        var folder = PendingMarks.Save(settings, "20261202-100000", Mark(1, "first"), Pictures(1, 9));
        Assert.StartsWith(Path.Combine(Path.GetDirectoryName(settings)!, "reports", "marks-pending"), folder);
        Assert.True(File.Exists(Path.Combine(folder, "mark.json")));
        Assert.Equal([9, 1], File.ReadAllBytes(Path.Combine(folder, MarkBook.PictureName(1))));
        Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(folder)!, "20261202-100000-002.part"));
        Assert.Equal(1, PendingMarks.Count(settings));
    }

    /// <summary>The marks of two runs come back as one book numbered from 1 in the order made, pictures renamed with them; those of another run say so.</summary>
    [Fact]
    public void ALaterReportPicksUpTheMarksOfEveryRun()
    {
        var settings = Settings();
        PendingMarks.Save(settings, "20261201-090000", Mark(1, "yesterday"), Pictures(1, 11));
        PendingMarks.Save(settings, "20261202-100000", Mark(1, "today one"), Pictures(1, 21));
        PendingMarks.Save(settings, "20261202-100000", Mark(2, "today two"), Pictures(2, 22));
        var set = PendingMarks.Collect(settings, "20261202-100000");
        Assert.Equal([1, 2, 3], set.Book.Marks.Select(m => m.Number));
        Assert.Equal([PendingMarks.EarlierRun + "yesterday", "today one", "today two"], set.Book.Marks.Select(m => m.Note));
        Assert.Equal([MarkBook.PictureName(1), MarkBook.PictureName(2), MarkBook.PictureName(3)], set.Book.Marks.Select(m => m.Picture));
        Assert.Equal(MarkBook.CropName(3, 1), set.Book.Marks[2].Spots[0].Crop);
        Assert.Equal([22, 2], set.Book.Files[MarkBook.CropName(3, 1)]);
        Assert.Equal([11, 1], set.Book.Files[MarkBook.PictureName(1)]);
        Assert.Equal(3, set.Folders.Count);
        set.Remove();
        Assert.Equal(0, PendingMarks.Count(settings));
        // a report of a recording that holds every run's marks takes them as they are
        PendingMarks.Save(settings, "20261201-090000", Mark(1, "again"), Pictures(1, 1));
        Assert.Equal(["again"], PendingMarks.Collect(settings, null).Book.Marks.Select(m => m.Note));
    }

    /// <summary>A report makes a zip that holds the pending marks (note, pictures) and removes them; the next report holds none.</summary>
    [Fact]
    public void AReportHoldsThePendingMarksAndTakesThemOffTheDisk()
    {
        var settings = Settings();
        Environment.SetEnvironmentVariable("WW_NO_OPEN", "1");
        PendingMarks.Save(settings, "20261202-100000", Mark(1, "Qué pasó: ÉÑ ß 日本"), Pictures(1, 5));
        var line = ReportMaker.Make(new ReportInput(settings, "a test", null, null, "none"), "20261202-100000");
        Assert.Contains("1 glitch mark(s)", line);
        var zip = Directory.EnumerateFiles(Path.Combine(Path.GetDirectoryName(settings)!, "reports"), "ww-report-*.zip").Single();
        using (var archive = ZipFile.OpenRead(zip))
        {
            Assert.Contains(archive.Entries, e => e.FullName == "marks/" + MarkBook.PictureName(1));
            using var reader = new StreamReader(archive.GetEntry("marks.json")!.Open(), Encoding.UTF8);
            Assert.Contains("Qué pasó: ÉÑ ß 日本", reader.ReadToEnd(), StringComparison.Ordinal);
        }
        Assert.Equal(0, PendingMarks.Count(settings));
    }

    /// <summary>After a crash the launcher's report holds the marks the run had kept on disk.</summary>
    [Fact]
    public void ACrashReportHoldsTheMarks()
    {
        var settings = Settings();
        Environment.SetEnvironmentVariable("WW_NO_OPEN", "1");
        PendingMarks.Save(settings, "20261202-100000", Mark(1, "before the crash"), Pictures(1, 5));
        Assert.Contains("1 glitch mark(s)", ReportMaker.MakeFromLauncher(settings));
        Assert.Equal(0, PendingMarks.Count(settings));
    }
}

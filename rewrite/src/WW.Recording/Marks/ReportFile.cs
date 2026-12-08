using System.IO.Compression;

namespace WW.Recording.Marks;

/// <summary>What a report file holds that a replay needs: the input recording and the glitch marks.</summary>
/// <param name="Recording">The input recording.</param>
/// <param name="Marks">The marks of the report (none for a bare recording).</param>
// new: not in the original; reads a problem report's zip (rewrite/public/the project's design notes)
public sealed record ReportFile(SessionRecording Recording, IReadOnlyList<GlitchMark> Marks)
{
    /// <summary>Reads a report zip, or a bare <c>recording.wwrec</c> (with the <c>marks.json</c> beside it, if there is one).</summary>
    public static ReportFile Read(string file)
    {
        if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var marksFile = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".", GlitchMark.FileName);
            return new ReportFile(SessionRecording.Read(File.ReadAllBytes(file)), File.Exists(marksFile) ? GlitchMark.FromJson(File.ReadAllBytes(marksFile)) : []);
        }
        using var zip = ZipFile.OpenRead(file);
        var recording = Bytes(zip, "recording/" + SessionRecording.FileName) ?? throw new InvalidDataException("the report holds no recording");
        return new ReportFile(SessionRecording.Read(recording), Bytes(zip, GlitchMark.FileName) is { } marks ? GlitchMark.FromJson(marks) : []);
    }

    private static byte[]? Bytes(ZipArchive zip, string name)
    {
        if (zip.GetEntry(name) is not { } entry)
        {
            return null;
        }
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

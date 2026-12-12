using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Recording;

/// <summary>What a recording says about itself (<c>recording.json</c>): the build that made it, how much it holds, and whether it was cut.</summary>
// new: not in the original; the header of the input recording; after Darklands Restoration's RecordingHeader
public sealed record RecordingHeader
{
    /// <summary>The format this program reads.</summary>
    public const int CurrentFormat = 1;

    /// <summary>The recording's format.</summary>
    [JsonPropertyName("format")] public int Format { get; init; } = CurrentFormat;

    /// <summary>The program's version: a replay is played by the build that made it.</summary>
    [JsonPropertyName("program")] public string Program { get; init; } = "";

    /// <summary>The commit the build was made from, or "unknown".</summary>
    [JsonPropertyName("commit")] public string Commit { get; init; } = "";

    /// <summary>The frames played since the program started, over every walk.</summary>
    [JsonPropertyName("frames")] public long Frames { get; init; }

    /// <summary>The walks the session began (each is one run of frames from a start).</summary>
    [JsonPropertyName("walks")] public int Walks { get; init; }

    /// <summary>True when the tape reached its limit, or a file was left out: the replay cannot be whole.</summary>
    [JsonPropertyName("cut")] public bool Cut { get; init; }

    /// <summary>Why the recording cannot be replayed from its start (a walk begun from new-game screens), or empty.</summary>
    [JsonPropertyName("notReplayable")] public string NotReplayable { get; init; } = "";

    /// <summary>
    /// The packs the session played: the mods its walks played and the language pack it drew in (each its id, version and content hash), so that a replay plays
    /// the same mods. None in a recording made before 1.1.1, or of a session without packs.
    /// </summary>
    [JsonPropertyName("packs")] public IReadOnlyList<RecordedPack> Packs { get; init; } = [];
}

/// <summary>A pack a recorded session played: what a replay must find among its packs to play the same game.</summary>
/// <param name="Kind">"mod" or "language".</param>
/// <param name="Id">The pack's id (its manifest's).</param>
/// <param name="Version">The pack's version.</param>
/// <param name="Sha256">The SHA-256 of the pack's content (its files' paths and bytes, in order), lower-case hex: the same pack as a folder or a zip.</param>
/// <param name="Rules">The rule parameters a mod sets, each "key=value" ("skillPicks=IntelligenceAndLevel"); none for a language pack.</param>
// new: not in the original; the packs of a recording
public sealed record RecordedPack(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("rules")] IReadOnlyList<string> Rules)
{
    /// <summary>The kind of a mod pack.</summary>
    public const string ModKind = "mod";

    /// <summary>The kind of a language pack.</summary>
    public const string LanguageKind = "language";

    /// <summary>The kind of a look mod (pictures only, played over every game and named by no save): like a language pack, it changes only what is drawn.</summary>
    public const string LookKind = "look";

    /// <summary>The pack in a line: "ludmeister 1.1 (SHA-256 1234abcd...)".</summary>
    public override string ToString() => Id + (Version.Length > 0 ? " " + Version : "") + (Sha256.Length > 0 ? $" (SHA-256 {Sha256[..Math.Min(16, Sha256.Length)]}...)" : "");
}

/// <summary>
/// An input recording: from the program's start, what the host gave the game (<see cref="TapeWriter"/>'s entries, read by <see cref="TapeReader"/>) and
/// what is needed to start the same way: the saves the game read, the walks' start saves, the settings. One zip, <c>recording.wwrec</c>, made and read
/// in memory (the host does the file).
/// </summary>
// new: not in the original; a problem report's input recording; after Darklands Restoration's InputRecording
public sealed class SessionRecording
{
    /// <summary>The recording's file name in a report.</summary>
    public const string FileName = "recording.wwrec";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The header.</summary>
    public required RecordingHeader Header { get; init; }

    /// <summary>The tape's snapshot (<see cref="TapeWriter.Snapshot"/>).</summary>
    public required byte[] Tape { get; init; }

    /// <summary>The files the game read or started from, by name (<c>slot/03</c>, <c>file/ROSTER.DAT</c>, <c>walk/1.sav</c>, <c>settings/1.json</c> ...).</summary>
    public required IReadOnlyDictionary<string, byte[]> Files { get; init; }

    /// <summary>The recording as zip bytes.</summary>
    public byte[] ToBytes()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var stream = zip.CreateEntry("recording.json").Open())
            {
                JsonSerializer.Serialize(stream, Header, Json);
            }
            using (var stream = zip.CreateEntry("tape.bin", CompressionLevel.NoCompression).Open())
            {
                stream.Write(Tape);
            }
            foreach (var (name, content) in Files)
            {
                using var stream = zip.CreateEntry("files/" + name).Open();
                stream.Write(content);
            }
        }
        return memory.ToArray();
    }

    /// <summary>Reads what <see cref="ToBytes"/> made.</summary>
    /// <exception cref="InvalidDataException">The bytes are not a recording of this format.</exception>
    public static SessionRecording Read(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var header = JsonSerializer.Deserialize<RecordingHeader>(Entry(zip, "recording.json")) ?? throw new InvalidDataException("no recording.json");
        if (header.Format != RecordingHeader.CurrentFormat)
        {
            throw new InvalidDataException($"recording format {header.Format}: this program reads format {RecordingHeader.CurrentFormat}");
        }
        var files = zip.Entries.Where(e => e.FullName.StartsWith("files/", StringComparison.Ordinal) && e.Name.Length > 0)
            .ToDictionary(e => e.FullName["files/".Length..], e => Entry(zip, e.FullName), StringComparer.Ordinal);
        return new SessionRecording { Header = header, Tape = Entry(zip, "tape.bin"), Files = files };
    }

    private static byte[] Entry(ZipArchive zip, string name)
    {
        using var stream = (zip.GetEntry(name) ?? throw new InvalidDataException("no " + name)).Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

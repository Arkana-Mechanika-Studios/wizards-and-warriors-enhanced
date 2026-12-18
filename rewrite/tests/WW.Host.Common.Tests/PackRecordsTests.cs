using System.IO.Compression;
using System.Text;
using WW.Host.Common.Packs;
using WW.Recording;
using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>
/// The packs of a recording: a pack's content hash (the same for a folder and its zip); the recorder's
/// note of the packs played (kept once, hashed when a snapshot needs it); a recording made before 1.1.1 (no packs) still reads; a replay finds the recorded mod
/// in its packs folder, or refuses with why (not found, another version or content), plays anyway with --any-packs, takes --mods for an old recording, and
/// plays without a language pack or a look mod, saying so.
/// </summary>
// new: tests PackFiles.Sha256, SessionRecorder.PackPlayed, RecordingHeader.Packs and PackRecords
public sealed class PackRecordsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ww-packrecords-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Packs => Path.Combine(_root, PackCatalog.FolderName);

    // a mod pack in packs/mods/ID: its manifest of the version, a name change of item 164 and a rule parameter
    private string Mod(string id, string version = "1.0", string name = "Topaz Gem")
    {
        var folder = Path.Combine(Packs, "mods", id);
        Directory.CreateDirectory(Path.Combine(folder, "data"));
        File.WriteAllText(Path.Combine(folder, "mod.json"),
            $$"""{ "format": 1, "id": "{{id}}", "name": "{{id}} mod", "author": "Tester", "version": "{{version}}", "game": "1.1", "capabilities": ["data", "rules"] }""");
        File.WriteAllText(Path.Combine(folder, "data", "items.json"), $$"""{ "items": { "164": { "name": "{{name}}" } } }""");
        File.WriteAllText(Path.Combine(folder, "rules.json"), """{ "quickLearnerBonus": 15 }""");
        return folder;
    }

    private RecordedPack Recorded(string folder) =>
        PackRecords.Describe(Pack.Read(folder, ProductVersion.Text), ModPacks.Read(Pack.Read(folder, ProductVersion.Text), [])!);

    private static RecordingHeader HeaderOf(params RecordedPack[] packs) => new() { Program = "1.1.1", Commit = "unknown", Packs = packs };

    private ReplayFiles Replay(RecordingHeader header, bool withPacks = true, string[]? mods = null, bool anyPacks = false) =>
        PackRecords.ForReplay(header, new NoFiles(), withPacks ? [Packs] : [], mods ?? [], anyPacks);

    [Fact]
    public void APacksHashIsItsContentsTheSameForItsFolderAndItsZip()
    {
        var folder = Mod("gems");
        var hash = PackFiles.Open(folder, out _)!.Sha256();
        Assert.Matches("^[0-9a-f]{64}$", hash);
        foreach (var withFolder in new[] { true, false })
        {
            var zip = Path.Combine(_root, $"gems-{withFolder}.zip");
            ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Fastest, includeBaseDirectory: withFolder);
            Assert.Equal(hash, PackFiles.Open(zip, out _)!.Sha256());
        }
        File.WriteAllText(Path.Combine(folder, "rules.json"), """{ "quickLearnerBonus": 16 }""");
        Assert.NotEqual(hash, PackFiles.Open(folder, out _)!.Sha256());
    }

    [Fact]
    public void AModIsRecordedWithItsIdVersionHashAndRules()
    {
        var recorded = Recorded(Mod("gems"));
        Assert.Equal((RecordedPack.ModKind, "gems", "1.0"), (recorded.Kind, recorded.Id, recorded.Version));
        Assert.Equal(["quickLearnerBonus=15"], recorded.Rules);
        Assert.Equal(PackFiles.Open(Path.Combine(Packs, "mods", "gems"), out _)!.Sha256(), recorded.Sha256);
    }

    /// <summary>The recorder keeps a pack noted twice once, and describes it (hashes it) only when a snapshot is made, once.</summary>
    [Fact]
    public void TheRecorderNotesEachPackOnceAndDescribesItAtTheSnapshot()
    {
        var recorder = new SessionRecorder("1.1.1", "unknown");
        var described = 0;
        var pack = new RecordedPack(RecordedPack.ModKind, "gems", "1.0", "ab", ["quickLearnerBonus=15"]);
        recorder.PackPlayed(RecordedPack.ModKind, "gems", () => { described++; return pack; });
        recorder.PackPlayed(RecordedPack.ModKind, "gems", () => throw new InvalidOperationException("noted twice"));
        recorder.PackPlayed(RecordedPack.LanguageKind, "russian", () => new RecordedPack(RecordedPack.LanguageKind, "russian", "0.1", "cd", []));
        Assert.Equal(0, described);
        var read = SessionRecording.Read(recorder.Snapshot().ToBytes()).Header.Packs;
        _ = recorder.Snapshot();
        Assert.Equal(1, described);
        Assert.Equal(["mod gems 1.0", "language russian 0.1"], read.Select(p => $"{p.Kind} {p.Id} {p.Version}"));
        Assert.Equal(["quickLearnerBonus=15"], read[0].Rules);
    }

    /// <summary>A recording made before 1.1.1 has no "packs" in its header: it reads, naming none.</summary>
    [Fact]
    public void ARecordingMadeBeforeThePacksNoteReads()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var stream = zip.CreateEntry("recording.json").Open())
            {
                stream.Write(Encoding.UTF8.GetBytes("""{ "format": 1, "program": "1.0.2", "commit": "unknown", "frames": 5, "walks": 1, "cut": false, "notReplayable": "" }"""));
            }
            zip.CreateEntry("tape.bin").Open().Dispose();
        }
        var header = SessionRecording.Read(memory.ToArray()).Header;
        Assert.Equal(("1.0.2", 5L), (header.Program, header.Frames));
        Assert.Empty(header.Packs);
    }

    [Fact]
    public void AReplayPlaysTheRecordedModFoundInItsPacksFolder()
    {
        var recorded = Recorded(Mod("gems"));
        var replay = Replay(HeaderOf(recorded));
        Assert.Null(replay.Refusal);
        Assert.Contains(replay.Lines, l => l.StartsWith("packs: the mod gems 1.0", StringComparison.Ordinal) && l.EndsWith(", the recorded one", StringComparison.Ordinal));
        Assert.NotNull(replay.Files.Shelf.Find("gems"));
    }

    [Fact]
    public void AReplayWithoutTheRecordedModOrWithAnotherIsRefusedUnlessAnyPacks()
    {
        var recorded = Recorded(Mod("gems"));
        var missing = Replay(HeaderOf(recorded), withPacks: false);
        Assert.Equal($"replay refused: the recording played the mod {recorded}, which is not found: no packs folder was given (--packs DIR); --any-packs plays it anyway",
            missing.Refusal);
        Mod("gems", name: "Yellow Gem");
        Assert.Contains("has other content (SHA-256 ", Replay(HeaderOf(recorded)).Refusal);
        Mod("gems", version: "1.1");
        Assert.Contains("is version 1.1", Replay(HeaderOf(recorded)).Refusal);
        var anyway = Replay(HeaderOf(recorded), anyPacks: true);
        Assert.Null(anyway.Refusal);
        Assert.Contains(anyway.Lines, l => l.Contains("is version 1.1", StringComparison.Ordinal) && l.EndsWith("(--any-packs: it plays anyway)", StringComparison.Ordinal));
    }

    [Fact]
    public void AnOldRecordingsModsAreNamedByHand()
    {
        Mod("gems");
        var named = Replay(HeaderOf(), mods: ["gems"]);
        Assert.Null(named.Refusal);
        Assert.Contains(named.Lines, l => l.EndsWith(", named by --mods", StringComparison.Ordinal));
        Assert.Contains("the recording played the mod absent, which is not in ", Replay(HeaderOf(), mods: ["absent"]).Refusal);
        Assert.Null(Replay(HeaderOf()).Refusal);
    }

    [Fact]
    public void ALanguagePackIsSaidAndNotNeeded()
    {
        var replay = Replay(HeaderOf(new RecordedPack(RecordedPack.LanguageKind, "russian", "0.1", "cd", [])), withPacks: false);
        Assert.Null(replay.Refusal);
        Assert.Contains(replay.Lines, l => l.Contains("the language pack russian 0.1", StringComparison.Ordinal) && l.Contains("plays without it", StringComparison.Ordinal));
    }

    /// <summary>A look mod (pictures only) is recorded as one and, like a language pack, said and not needed: a replay plays the same without it.</summary>
    [Fact]
    public void ALookModIsRecordedAsOneAndNotNeeded()
    {
        var folder = Path.Combine(Packs, "mods", "portraits");
        Directory.CreateDirectory(Path.Combine(folder, "textures", "portrait"));
        File.WriteAllText(Path.Combine(folder, "mod.json"),
            """{ "format": 1, "id": "portraits", "name": "Portraits", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["textures"] }""");
        File.WriteAllBytes(Path.Combine(folder, "textures", "portrait", "PCHEAD00.BMP"), WW.TestSupport.TestBmp.Rgb(1, 1, [1, 2, 3]));
        var recorded = Recorded(folder);
        Assert.Equal((RecordedPack.LookKind, "portraits", "1.0"), (recorded.Kind, recorded.Id, recorded.Version));
        var replay = Replay(HeaderOf(recorded), withPacks: false);
        Assert.Null(replay.Refusal);
        Assert.Contains(replay.Lines, l => l.Contains("the look mod portraits 1.0", StringComparison.Ordinal) && l.Contains("plays without it", StringComparison.Ordinal));
    }

    /// <summary>
    /// The tools' files (ModPacks.LookFiles: the picture tour, the replays' pictures) play the look mods the settings tick among the packs of --packs DIR and
    /// no rule mod, whose rule and pictures wait for a game that plays it; nothing ticked, nothing plays.
    /// </summary>
    // new: v14c (issue #1)
    [Fact]
    public void TheToolsFilesPlayOnlyTheTickedLookMods()
    {
        Mod("gems");
        var look = Path.Combine(Packs, "mods", "portraits");
        Directory.CreateDirectory(Path.Combine(look, "textures", "portrait"));
        File.WriteAllText(Path.Combine(look, "mod.json"),
            """{ "format": 1, "id": "portraits", "name": "Portraits", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["textures"] }""");
        File.WriteAllBytes(Path.Combine(look, "textures", "portrait", "PCHEAD00.BMP"), WW.TestSupport.TestBmp.Rgb(1, 1, [1, 2, 3]));
        var settings = Path.Combine(_root, "settings.json");
        var files = ModPacks.LookFiles(new NoFiles(), new WW.Runner.Menus.PackSettings { Mods = ["gems", "portraits"] }, settings, Packs, gameExists: false);
        Assert.Equal(["portraits"], files.Played.Select(m => m.Id));
        Assert.NotNull(files.Picture(WW.Content.Mods.ModAssets.FileName("portrait/PCHEAD00.BMP")));
        Assert.Empty(ModPacks.LookFiles(new NoFiles(), new WW.Runner.Menus.PackSettings(), settings, Packs, gameExists: false).Played);
        Assert.Empty(ModPacks.Looks(new WW.Runner.Menus.PackSettings { Mods = ["gems"] }, settings, Packs, null));
    }

    // a game folder of no file (the mods' checks read no file when a mod brings no model)
    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}

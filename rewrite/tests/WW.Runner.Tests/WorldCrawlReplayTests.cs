using WW.Content.Saves;
using WW.Runner.Replay;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The world crawl's recording: the world's screens crawled by an input script generated from the product's own walk
/// (<c>WW.Host.Headless --crawl World</c>), played in the original from the fixture save100-game00 with the state and screen traces on, then replayed through the
/// product: every state column on every frame, every world, talk, sheet (with the journal and the map book) and save-screen turn, the product's own load of the
/// game it saved, and the save the product wrote against the original's, byte for byte.
/// </summary>
public sealed class WorldCrawlReplayTests
{
    private const string Folder = "crawl-world-20261130", HoldsFolder = "crawl-worldholds-20261130", ArrowsFolder = "crawl-worldarrows-20261130",
        Fixture = "save100-game00";
    private static readonly string[] Columns = ["seed", "nmon", "pc", "clk", "gs", "rdy", "tgt", "efx", "cam"];
    // the talk's turns whose panel flag the dialog window's drawing set in the original (RequestsReplayTests: 4 of 355 in the requests tour)
    private const int PanelTurnsDrawn = 1;
    // the clock of the recording run when it saved (the save's date: "November 30, 2026   3:13 PM")
    private static readonly DateTime SavedAt = new(2026, 11, 30, 15, 13, 0, DateTimeKind.Local);

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWorldCrawlHoldsEveryFrameAndTurnAndSavesAsTheOriginal()
    {
        if (Play(Folder) is not { } played)
        {
            return;
        }
        var (replay, saves, folder) = played;
        Assert.True(replay.SheetTurns > 0 && replay.RequestComparison.Turns > 0, "the crawl's sheet or save screen was not compared");
        Assert.Equal(1, replay.ProductLoads);

        // the game the crawl saved in the second slot, byte for byte but the view's picture (pixels) and the bytes after a new marker's text (the original's
        // editing buffer: stack bytes left from other calls, which no state holds)
        var original = File.ReadAllBytes(Path.Combine(folder, "saved", "game01.sav"));
        Assert.True(saves.Written.TryGetValue(1, out var mine), "the product saved nothing in the second slot");
        if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllBytes(dump, mine!);
        }
        var differences = SaveDifferences(SaveFile.Parse(original), SaveFile.Parse(mine!));
        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
    }

    /// <summary>
    /// The world crawl's second part (<c>WW.Host.Headless --crawl WorldHolds</c>): the mode hot keys, the
    /// fight clock on and off, the pass, the centre view, a word said in the talk, each member's name bar dragged onto the next and back and the dialog's
    /// skull dragged, from save100-game00: every state column on every frame and every world and talk turn.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWorldCrawlsKeysAndDragsHoldEveryFrameAndTurn()
    {
        if (Play(HoldsFolder) is not { } played)
        {
            return;
        }
        Assert.True(played.Replay.WorldTurns > 0 && played.Replay.TalkComparison.Turns > 0, "the crawl's world or talk turns were not compared");
    }

    /// <summary>
    /// The world crawl's third part (<c>--building WorldArrows</c>): each move arrow held and the tilt slider dragged up and down (its loop's cursor from
    /// <see cref="RecordedCursor"/>), the original's run
    /// with the options file movearrows-gameopt (the original's defaults with the move arrows on): every state column on every frame and every world turn.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWorldCrawlsMoveArrowsAndTiltSliderHoldEveryFrameAndTurn()
    {
        if (Play(ArrowsFolder, moveArrows: true) is not { } played)
        {
            return;
        }
        Assert.True(played.Replay.WorldTurns > 0, "the crawl's world turns were not compared");
    }

    // a world crawl replayed through the product from save100-game00 in the first slot: every column on every frame, the world, talk, request and sheet
    // turns (Assert), then the replay, the product's saves and the recording's folder; null when the recording is not here
    private static (SessionReplay Replay, MemorySaveFolder Saves, string Folder)? Play(string name, bool moveArrows = false)
    {
        if (SessionReplayTests.Load(name, Fixture) is not { } loaded || SessionReplayTests.ScreenTurns(name) is not { } turns
            || WalkGameTests.GameFolder() is not { } game)
        {
            return null;
        }
        var folder = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", name));
        var bytes = File.ReadAllBytes(Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", Fixture + ".sav")));
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = bytes }, SavedAt);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start with { SaveBytes = bytes }, null, turns)
        {
            SaveFolder = saves, Mouse = SessionReplayTests.Mouse(name),
            Cursor = RecordedCursor.Parse(File.Exists(Path.Combine(folder, RecordedCursor.File)) ? File.ReadAllLines(Path.Combine(folder, RecordedCursor.File)) : null),
        };
        // the options' move arrows (gMoveArrowFlag), which the run's options file set; the crawl loads no other world
        replay.Game.World.MoveArrows.Shown = moveArrows;
        var frames = loaded.Session.Frames.Count;
        var results = replay.Run(frames, stopWhenAllDiffer: false);
        Console.WriteLine(replay.Summary());
        var failures = results.Where(r => Columns.Contains(r.Column) && r.Held < frames)
            .Select(r => $"{r.Column}: held {r.Held} of {frames}; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        foreach (var (part, parts, count) in new[]
        {
            ("world", replay.WorldResults, replay.WorldTurns), ("talk", replay.TalkComparison.Results, replay.TalkComparison.Turns),
            ("request", replay.RequestComparison.Results, replay.RequestComparison.Turns), ("sheet", replay.SheetResults, replay.SheetTurns),
        })
        {
            // the talk's panel flags: the dialog window's own drawing (not ported: the host draws) sets gLexiClear on a turn, as in the requests tour
            failures.AddRange(parts.Where(p => p.Equal != count && !(part == "talk" && p.Part == "panel" && p.Equal >= count - PanelTurnsDrawn))
                .Select(p => $"{part} {p.Part}: {p.Equal} of {count} equal; first difference {p.FirstDifference}"));
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        return (replay, saves, folder);
    }

    // the save's blocks compared: the summary's description, date and member texts, the state block, each member's block, the adventure's archive and each
    // file of the game's archive; the picture is left out, and in a markers file each marker's text after its zero
    internal static List<string> SaveDifferences(SaveFile theirs, SaveFile mine)
    {
        var differences = new List<string>();
        void Same(string block, ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
        {
            if (!a.SequenceEqual(b))
            {
                var n = Math.Min(a.Length, b.Length);
                var at = 0;
                while (at < n && a[at] == b[at])
                {
                    at++;
                }
                differences.Add($"{block}: lengths {a.Length} and {b.Length}, first difference at byte {at}");
            }
        }
        Same("description", theirs.Description, mine.Description);
        Same("date", theirs.Date, mine.Date);
        Same("member texts", SavedTexts(theirs), SavedTexts(mine));
        Same("state", theirs.State, mine.State);
        for (var m = 0; m < theirs.MemberBlocks.Length; m++)
        {
            Same($"member {m}", theirs.MemberBlocks[m] ?? [], mine.MemberBlocks[m] ?? []);
        }
        Same("adventure archive", theirs.AdventureArchive ?? [], mine.AdventureArchive ?? []);
        var (a, b) = (GameArchive.Parse(theirs.Archive!), GameArchive.Parse(mine.Archive!));
        foreach (var name in new[] { GameArchive.RosterFile, GameArchive.WorldFile }.Concat(Enumerable.Range(0, GameArchive.Segments).Select(GameArchive.SegmentFile))
            .Concat(Enumerable.Range(0, GameArchive.Journals).Select(GameArchive.JournalFile)).Concat(GameArchive.ShopFiles))
        {
            Same(name, TextTailsCut(name, a.File(name) ?? []), TextTailsCut(name, b.File(name) ?? []));
        }
        var (fogA, markersA) = GameArchive.AutomapFiles(a.Automap);
        var (fogB, markersB) = GameArchive.AutomapFiles(b.Automap);
        Same("fog masks", [.. fogA.SelectMany(f => f.NameField.Concat(f.Bytes))], [.. fogB.SelectMany(f => f.NameField.Concat(f.Bytes))]);
        Same("markers", [.. markersA.SelectMany(f => f.NameField.Concat(TextsCut(f.Bytes)))], [.. markersB.SelectMany(f => f.NameField.Concat(TextsCut(f.Bytes)))]);
        return differences;
    }

    // the summary's member texts as the save's own copies wrote them: each text is copied over the one before in one 16-byte buffer (zStr), so a byte past
    // every zero so far is what the buffer held before the save, the last of the scratch texts the original's drawing and messages left there (register
    // 1.5.7): such bytes are left out (0)
    internal static byte[] SavedTexts(SaveFile save)
    {
        var kept = new List<byte>();
        var reach = -1;
        foreach (var text in save.MemberTexts.SelectMany(t => new[] { t.Name, t.State }))
        {
            var zero = Array.IndexOf(text, (byte)0);
            reach = Math.Max(reach, zero < 0 ? text.Length - 1 : zero);
            kept.AddRange(text.Select((b, i) => i <= reach ? b : (byte)0));
        }
        return [.. kept];
    }

    // a level's segment with the byte after each queued message's zero left out (0): the original's block of strlen + 2 bytes never sets it (register 1.5.12,
    // the project's design notes); other files as they are
    private static byte[] TextTailsCut(string name, byte[] file)
    {
        const int QueueWord = 24, Ids = sizeof(int) + 2048, Tables = 7 * 516;
        if (!name.StartsWith("D6SEG", StringComparison.OrdinalIgnoreCase) || file.Length < (QueueWord + 1) * sizeof(int))
        {
            return file;
        }
        var cut = file.ToArray();
        var at = BitConverter.ToInt32(cut, QueueWord * sizeof(int)) + Ids;
        var queued = BitConverter.ToInt32(cut, at);
        at += sizeof(int);
        for (var i = 0; i < queued; i++)
        {
            var length = BitConverter.ToInt32(cut, at);
            cut[at + sizeof(int) + length - 1] = 0;
            at += sizeof(int) + length + Tables;
        }
        return cut;
    }

    // a markers file with each marker's 256-byte text cut at its zero (each level part: the count, then per marker x, y, colour and the text)
    private static List<byte> TextsCut(byte[] file)
    {
        const int Fields = 12, TextBytes = 256;
        var kept = new List<byte>();
        for (var at = 0; at + sizeof(int) <= file.Length;)
        {
            var count = BitConverter.ToInt32(file, at);
            kept.AddRange(file.AsSpan(at, sizeof(int)).ToArray());
            at += sizeof(int);
            for (var m = 0; m < count && at + Fields + TextBytes <= file.Length; m++, at += Fields + TextBytes)
            {
                kept.AddRange(file.AsSpan(at, Fields).ToArray());
                kept.AddRange(file.AsSpan(at + Fields, TextBytes).ToArray().TakeWhile(c => c != 0).Append((byte)0));
            }
        }
        return kept;
    }
}

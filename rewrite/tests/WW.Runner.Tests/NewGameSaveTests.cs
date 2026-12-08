using WW.TestSupport;
using System.Buffers.Binary;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Xunit;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// A new game's save against the original's. The original made a new game in the game copy (<c>the project's study files</c>: one member
/// made, taken into the party, the inn left, the guide's greeting, the village's gate), stood in level 0 and saved: after 65 world frames
/// and after 276 (<c>newgame-save-20261115</c>; the save and the state trace each). The product takes
/// the same folder and the same member (creation is proved turn by turn in NewGameTests: the record is the original's roster's), goes through the same
/// gate, plays the same world frames from the recorded seed (a recorded seam) and writes its save from nothing. The adventure's archive written at the gate
/// and the save are compared block by block; each block that differs is named with its reason.
/// </summary>
public sealed class NewGameSaveTests(ITestOutputHelper output)
{
    private const string Early = "newgame-save-early-20261115", Late = "newgame-save-20261115";
    private const int Village = 0, Gate = 0, StatusHook = 1;

    // the save, and each world frame's seed and length up to the save screen's status frame (the trace's first line of hook 1)
    private sealed record Original(byte[] Save, IReadOnlyList<(uint Seed, uint Ms)> Frames);

    private static Original? Load(string recording)
    {
        var game = WalkGameTests.GameFolder();
        var folder = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", recording));
        if (folder is null || !File.Exists(Path.Combine(folder, "game00.sav")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", $"NOT RUN: no {recording} recording");
            Console.WriteLine($"NOT RUN: no {recording} recording");
            return null;
        }
        var lines = File.ReadAllLines(Path.Combine(folder, "state.tsv"));
        var head = lines[0].TrimStart('#').Split('\t');
        int hook = Array.IndexOf(head, "hook"), seed = Array.IndexOf(head, "seed"), ms = Array.IndexOf(head, "ms");
        var rows = lines.Skip(1).Select(l => l.Split('\t')).ToList();
        var status = rows.FindIndex(v => int.Parse(v[hook]) == StatusHook);
        var frames = rows.Take(status + 1).Select(v => (Convert.ToUInt32(v[seed], 16), uint.Parse(v[ms]))).ToList();
        return new Original(File.ReadAllBytes(Path.Combine(folder, "game00.sav")), frames);
    }

    // the town with the original's member in the party, the guide's greeting done, through the village's first gate: the walk at the gate's entry
    private static (TownGame Town, WalkGame Walk)? Enter(Original original)
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            return null;
        }
        var files = new FolderGameFiles(folder);
        var roster = GameArchive.Parse(SaveFile.Parse(original.Save).AdventureArchive!).Roster!;
        var town = TownGame.Open(files, roster, _ => { }, original.Frames[0].Seed);
        RosterRules.ResetToInn(town.Roster);
        town.Party.Add(town.Roster.Read(0));
        town.Roster.Values[0] = Inn.InTheParty;
        town.Folder.GarethGreets(NewGameWorld.StartSeconds());
        var start = NewGameWorld.Start(files, town.Party, town.Roster, 0, town.Folder.WorldClock, town.Random.Seed,
            town.Folder.Segment(0) is { } bytes ? SegmentReader.Parse(bytes) : null, town.Folder.WorldStates, town.Folder.MindBits);
        town.Leave();
        return (town, new WalkGame(start, TownGates.Place(0, TownGates.Leads(Village, Gate, 0).Entry, default), town));
    }

    /// <summary>The adventure's archive the gate writes equals the original's file by file but the first member's journal (the journal is not ported).</summary>
    [Theory]
    [InlineData(Early)]
    [InlineData(Late)]
    public void TheGateWritesTheOriginalsAdventureArchive(string recording)
    {
        if (Load(recording) is not { } original || Enter(original) is not { } game)
        {
            return;
        }
        var theirs = GameArchive.Parse(SaveFile.Parse(original.Save).AdventureArchive!);
        var ours = GameArchive.Parse(game.Town.Folder.Adventure!);
        var differing = Differences(theirs, ours);
        output.WriteLine($"the adventure's archive: {string.Join(", ", differing.DefaultIfEmpty("all files equal"))}");
        Assert.Equal(["JOURNAL.000"], differing);
    }

    /// <summary>
    /// The save at the moment the original saved: every block compared and reported. Asserted: the description, the date, the member texts' texts, each
    /// member block's size, the state block but the clock (the save screen's own time is not replayed), the adventure's archive but the journal; where the
    /// world held (the early save: the seed on all its frames) the member's block but the two words of its man record the walk does not model.
    /// </summary>
    [Theory]
    [InlineData(Early)]
    [InlineData(Late)]
    public void ANewGamesSaveAgainstTheOriginals(string recording)
    {
        if (Load(recording) is not { } original || Enter(original) is not { } game)
        {
            return;
        }
        var walk = game.Walk;
        var worldFrames = original.Frames.Count - 1;
        walk.World.ReseedFromRecording(original.Frames[0].Seed);
        var held = 0;
        for (var f = 0; f < worldFrames; f++)
        {
            if (walk.World.RandomSeed == original.Frames[f].Seed && held == f)
            {
                held++;
            }
            walk.Frame(new FrameInput { FrameNumber = (uint)f + 1, ElapsedMilliseconds = original.Frames[f].Ms });
        }
        output.WriteLine($"the seed held {held} of {worldFrames} world frames");
        walk.ScreenWorldFrame(new FrameInput { FrameNumber = (uint)worldFrames + 1, ElapsedMilliseconds = original.Frames[worldFrames].Ms });

        var theirs = SaveFile.Parse(original.Save);
        var bytes = walk.SaveFileNow(Text(theirs.Description), Text(theirs.Date));
        if (Environment.GetEnvironmentVariable("WW_NEWGAME_SAVE_OUT") is { Length: > 0 } dump)
        {
            File.WriteAllBytes(dump, bytes);
        }
        var ours = SaveFile.Parse(bytes);
        foreach (var line in Compare(theirs, ours))
        {
            output.WriteLine(line);
        }
        Assert.Equal(theirs.Description, ours.Description);
        Assert.Equal(theirs.Date, ours.Date);
        Assert.Equal(theirs.MemberTexts.Select(t => Text(t.Name) + "/" + Text(t.State)), ours.MemberTexts.Select(t => Text(t.Name) + "/" + Text(t.State)));
        Assert.Equal(theirs.MemberBlocks.Select(b => b?.Length), ours.MemberBlocks.Select(b => b?.Length));
        Assert.Empty(Differing(theirs.State, ours.State).Except(ClockAt(theirs.State)));
        Assert.Equal(["JOURNAL.000"], Differences(GameArchive.Parse(theirs.AdventureArchive!), GameArchive.Parse(ours.AdventureArchive!)));
        if (held == worldFrames)
        {
            // the world held: the member's block is the original's, the lungs' words (man +286 and +288, gMonster +0x280 and +0x282) with it since
            // faith 4; the level's segment (written by the same writer the fixtures' round trip proves) differs only where the walk's world does
            // (reported: the project's design notes)
            Assert.Empty(Differing(theirs.MemberBlocks[0]!, ours.MemberBlocks[0]!));
        }
    }

    /// <summary>
    /// The round trip: the product's save of a new game (fixture <c>product-newgame-game00</c>, made by the test above) loaded by the original under
    /// <c>run_port.py</c>, played and saved again by it as "rt"; the
    /// product loads the original's file with its town and plays on: the member and the roster as the original wrote them, the adventure's archive the
    /// product's own carried through the original.
    /// </summary>
    [Fact]
    public void TheOriginalsSaveOfTheProductsSaveLoadsInTheProduct()
    {
        var game = WalkGameTests.GameFolder();
        var file = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "roundtrip-20261115", "game01.sav"));
        var ours = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "product-newgame-game00.sav"));
        if (file is null || !File.Exists(file) || ours is null || !File.Exists(ours))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: no roundtrip-20261115 recording");
            Console.WriteLine("NOT RUN: no roundtrip-20261115 recording");
            return;
        }
        var theirs = File.ReadAllBytes(file);
        var slot = SaveSlotReader.Read(theirs)!;
        Assert.Equal(("rt", "Aldo"), (slot.Description, slot.Members.Single().Name));
        foreach (var line in Compare(SaveFile.Parse(File.ReadAllBytes(ours)), SaveFile.Parse(theirs)))
        {
            output.WriteLine("product's save -> the original's save of it: " + line);
        }
        Assert.Equal(SaveFile.Parse(File.ReadAllBytes(ours)).AdventureArchive, SaveFile.Parse(theirs).AdventureArchive);

        var files = new FolderGameFiles(game!);
        var walk = new WalkGame(LevelLoader.LoadSave(theirs, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        for (uint f = 1; f <= 60; f++)
        {
            walk.Frame(new FrameInput { FrameNumber = f, ElapsedMilliseconds = 45 });
        }
        var record = SaveGameReader.Parse(theirs).Members.Single();
        Assert.Equal(record.Character.HitPoints, walk.World.Creatures[walk.World.World.Party.Single()].HitPoints);
        Assert.Equal(GameArchive.OfSave(theirs).Roster, walk.Home!.Roster.Bytes());
        Assert.True(walk.Home.AdventureArchived);
    }

    // the state block's clock (gWorldClockTime: after the spoke, the count, thirteen arrays of six, gPCidx, gPCaop, gCamMan, PCCamRotation, gPCCamFlag, the
    // two glows and seven arrays of six), as bytes that may differ
    private static IEnumerable<int> ClockAt(byte[] state)
    {
        const int Clock = 4 + 4 + 13 * 24 + 3 * 4 + 72 + 4 + 2 * 18 + 7 * 24;
        return Enumerable.Range(Clock, sizeof(int)).Where(i => i < state.Length);
    }


    private static List<int> Differing(byte[] a, byte[] b) => [.. Enumerable.Range(0, Math.Min(a.Length, b.Length)).Where(i => a[i] != b[i])];

    // the files of two archives that differ (or that one has and the other not), and the automap's part
    internal static List<string> Differences(GameArchive a, GameArchive b)
    {
        var names = new List<string> { GameArchive.WorldFile, GameArchive.RosterFile };
        names.AddRange(Enumerable.Range(0, GameArchive.Segments).Select(GameArchive.SegmentFile));
        names.AddRange(Enumerable.Range(0, GameArchive.Journals).Select(GameArchive.JournalFile));
        names.AddRange(GameArchive.ShopFiles);
        var differing = names.Where(n => !Same(a.File(n), b.File(n))).ToList();
        if (!a.Automap.AsSpan().SequenceEqual(b.Automap))
        {
            differing.Add("automap");
        }
        if ((a.Warship, a.UniqueBits) != (b.Warship, b.UniqueBits))
        {
            differing.Add("header");
        }
        return differing;
    }

    private static bool Same(byte[]? a, byte[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);

    // every block: equal, or its size and its differing bytes (the first few offsets)
    internal static List<string> Compare(SaveFile theirs, SaveFile ours)
    {
        var lines = new List<string>
        {
            Line("description", theirs.Description, ours.Description),
            Line("date", theirs.Date, ours.Date),
            Line("member texts", [.. theirs.MemberTexts.SelectMany(t => t.Name.Concat(t.State))], [.. ours.MemberTexts.SelectMany(t => t.Name.Concat(t.State))]),
            Line("picture", theirs.Picture, ours.Picture),
            Line("adventure archive", theirs.AdventureArchive ?? [], ours.AdventureArchive ?? []),
            $"adventure archive's files differing: {string.Join(", ", Differences(GameArchive.Parse(theirs.AdventureArchive!), GameArchive.Parse(ours.AdventureArchive!)))}",
            Line("archive", theirs.Archive ?? [], ours.Archive ?? []),
            $"archive's files differing: {string.Join(", ", Differences(GameArchive.Parse(theirs.Archive!), GameArchive.Parse(ours.Archive!)))}",
            Line("state block", theirs.State, ours.State),
        };
        for (var m = 0; m < SaveFile.Members; m++)
        {
            if (theirs.MemberBlocks[m] is { } t && ours.MemberBlocks[m] is { } o)
            {
                lines.Add(Line($"member {m}", t, o));
            }
        }
        var world = (GameArchive.Parse(theirs.Archive!).File(GameArchive.SegmentFile(0)), GameArchive.Parse(ours.Archive!).File(GameArchive.SegmentFile(0)));
        lines.Add(Line("archive's D6SEG00.GAM", world.Item1 ?? [], world.Item2 ?? []));
        return lines;
    }

    private static string Line(string name, byte[] theirs, byte[] ours)
    {
        if (theirs.AsSpan().SequenceEqual(ours))
        {
            return $"{name}: equal ({theirs.Length} bytes)";
        }
        var n = Math.Min(theirs.Length, ours.Length);
        var at = Enumerable.Range(0, n).Where(i => theirs[i] != ours[i]).ToList();
        return $"{name}: {theirs.Length} and {ours.Length} bytes, {at.Count} differ, first at {string.Join(" ", at.Take(12).Select(i => $"{i}({theirs[i]:X2}/{ours[i]:X2})"))}";
    }

    private static string Text(byte[] field) => System.Text.Encoding.Latin1.GetString(field).Split('\0')[0];
}

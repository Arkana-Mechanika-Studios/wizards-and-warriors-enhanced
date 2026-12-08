using WW.Content.Saves;
using WW.Core.Screens;
using WW.Runner.Assets;
using WW.Runner.Replay;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// The playthrough played in the original: the input script written from the product's own run of it
/// (<c>WW.Host.Headless --crawl FILE --building Playthrough</c>), played on the oracle build with the state, screen and mouse traces and the function log, then
/// replayed through the product in its parts: the town (the inn's six creations, the party, the armory's buy and sell and its guild) turn by turn, with the
/// roster and the stock the party left the town with; the world from the gate (the walk across level 0, the crypt's doors and stair, the crypt built fresh
/// and left by its lever) to the save and the quit, frame by frame with every state column, the save screen's and the requests' turns, the hub after the quit,
/// and the save byte for byte; the load and the way back.
/// </summary>
public sealed class PlaythroughRecordingTests(ITestOutputHelper output)
{
    /// <summary>The recording of the whole path.</summary>
    public const string Folder = "playthrough-20261202";

    // WW_PLAYTHROUGH_RECORDING: another recording of the same script's steps (an earlier run of it while the script was made)
    private static string Chosen => Environment.GetEnvironmentVariable("WW_PLAYTHROUGH_RECORDING") is { Length: > 0 } other ? other : Folder;

    private const int InnHook = 20;

    // the recording's folder, or null (NOT RUN) when it is not here
    internal static string? Recording(string folder)
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folder));
        if (path is null || !Directory.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: no {folder} recording");
            return null;
        }
        return path;
    }

    /// <summary>
    /// The town: the inn's turns from the main menu's new game (six members made, the party, the inn left) through the product's inn and creations, then the
    /// hub's visit (the guide's scene, the armory's buy and sell and its guild) through the product's town; every turn's parts equal the original's, and the
    /// roster and the armory's stock the party took through the gate equal the original's (its save's adventure archive), byte for byte.
    /// </summary>
    [Fact]
    public void TheTownHoldsEveryTurnAndThePartyLeavesWithTheOriginalsRoster() => Town(Chosen);

    // the town part replayed and compared; the town as it ends (null: NOT RUN)
    internal TownGame? Town(string folder)
    {
        if (Recording(folder) is not { } recording || WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(folder) is not { } all)
        {
            return null;
        }
        var files = new FolderGameFiles(game);
        var turns = all.Where(t => t.AfterFrame == 0).ToList();
        var inn = InnReplay.Run(turns, CreationContent.Load(files));
        Report(inn.Screens);
        Assert.Equal((6, 6, true), (inn.Creations, inn.Created, inn.Left));
        Assert.All(inn.Screens, s => Assert.True(s.AllHeld, $"{s.Screen}: " + string.Join("; ", s.Parts.Where(p => p.Part != "seed" && p.Equal != s.Turns).Select(p => $"{p.Part} {p.FirstDifference}"))));

        // the hub after the inn: the town over the inn's roster, its party the inn's (their records as the inn's joins made them) in its order
        var town = TownGame.Open(files, inn.Roster.Bytes(), _ => { }, 1);
        foreach (var record in inn.Party.Members)
        {
            town.Party.Add(record);
        }
        town.SpeechOff = true;
        town.OpenHub(Village);
        town.OpenGuide();
        var afterInn = turns.FindLastIndex(t => t.Hook == InnHook) + 1;
        var visit = TownReplay.RunFromHub(turns.Skip(afterInn).ToList(), town);
        Report(visit.Screens);
        output.WriteLine($"town: reseeded {visit.Reseeded}, hub turns skipped {visit.HubSkipped}, asked {string.Join(", ", visit.Asked)}");
        Assert.Contains(visit.Screens, s => s.Screen == "armory");
        Assert.All(visit.Screens, s => Assert.True(s.AllHeld, $"{s.Screen}: " + string.Join("; ", s.Parts.Where(p => p.Part != "seed" && p.Equal != s.Turns).Select(p => $"{p.Part} {p.FirstDifference}"))));

        // what the party left the town with: the adventure's archive the gate writes (the save carries the original's), file by file
        town.Leave();
        var theirs = GameArchive.Parse(SaveFile.Parse(File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav"))).AdventureArchive!);
        var ours = GameArchive.Parse(town.Folder.Adventure!);
        var differing = NewGameSaveTests.Differences(theirs, ours);
        output.WriteLine($"the adventure's archive: {string.Join(", ", differing.DefaultIfEmpty("all files equal"))}");
        foreach (var name in differing.Where(n => n.StartsWith("JOURNAL", StringComparison.Ordinal)))
        {
            foreach (var (who, file) in new[] { ("theirs", theirs.File(name)!), ("ours", ours.File(name)!) })
            {
                var j = JournalFile.Parse(file);
                output.WriteLine($"{name} {who}: " + string.Join(" | ", Enumerable.Range(0, JournalFile.Keys).Where(j.Has).Select(k => $"key {k}: " + string.Join(", ", j.Records(k).Select(r => $"{r.Message}:{r.Text}")))));
            }
        }
        Assert.Empty(differing);
        return town;
    }

    private static readonly string[] Columns = ["seed", "nmon", "mon", "obj", "pc", "clk", "gs", "rdy", "tgt", "efx", "cam"];
    private const int Village = 0, Gate = 0;
    // the talk's turns whose panel flag the dialog window's drawing set in the original (as in the world crawl)
    private const int PanelTurnsDrawn = 1;

    /// <summary>
    /// The world from the gate: the party the original took through it (its adventure archive's roster, in its party's order) set down at the gate's entry of
    /// level 0, the first line's seed set before the first frame, then every frame of the recording up to the reload played on its input: every state column on
    /// every frame, the world's, the requests' and the save screen's turns and the hub's after the quit equal the original's; the game the save screen wrote
    /// equals the original's save byte for byte but the view's picture.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWorldToTheSaveAndTheQuitHoldsEveryFrameAndSavesAsTheOriginal() => World(Chosen);

    // the save's differences left open: none. The member texts' bytes the buffer held before the save are left out by
    // WorldCrawlReplayTests.SaveDifferences itself (register 1.5.7)
    private static readonly string[] OpenSaveDifferences = [];

    private SessionReplay? LastReplay { get; set; }

    internal SessionReplay? World(string folder, int? lastFrame = null, WW.Core.Scripts.MessageTables? messages = null)
    {
        if (Recording(folder) is not { } recording || WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(folder) is not { } turns)
        {
            return null;
        }
        var (replay, saves, frames) = PlayTheWorld(folder, recording, game, turns, lastFrame, messages);
        var saved = File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav"));
        var results = replay.Results;
        output.WriteLine(replay.Summary());
        LastReplay = replay;
        var failures = results.Where(r => Columns.Contains(r.Column) && r.Held < frames)
            .Select(r => $"{r.Column}: held {r.Held} of {frames}; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        failures.AddRange(replay.DumpDifferences.SelectMany(d => d.Value.Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).Take(40));
        failures.AddRange(replay.ObjectDumpDifferences.SelectMany(d => d.Value.Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).Take(40));
        foreach (var (part, parts, count) in new[]
        {
            ("world", replay.WorldResults, replay.WorldTurns), ("talk", replay.TalkComparison.Results, replay.TalkComparison.Turns),
            ("request", replay.RequestComparison.Results, replay.RequestComparison.Turns), ("sheet", replay.SheetResults, replay.SheetTurns),
        })
        {
            failures.AddRange(parts.Where(p => p.Equal != count && !(part == "talk" && p.Part == "panel" && p.Equal >= count - PanelTurnsDrawn))
                .Select(p => $"{part} {p.Part}: {p.Equal} of {count} equal; first difference {p.FirstDifference}"));
        }
        if (saves.Written.TryGetValue(0, out var mine))
        {
            if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } dump)
            {
                File.WriteAllBytes(dump, mine);
            }
            var open = WorldCrawlReplayTests.SaveDifferences(SaveFile.Parse(saved), SaveFile.Parse(mine)).Where(d => OpenSaveDifferences.Any(d.StartsWith)).ToList();
            output.WriteLine("open (replay.md \"Faith 4\"): " + string.Join("; ", open.DefaultIfEmpty("none")));
            failures.AddRange(WorldCrawlReplayTests.SaveDifferences(SaveFile.Parse(saved), SaveFile.Parse(mine)).Where(d => !OpenSaveDifferences.Any(d.StartsWith)).Select(d => "the save: " + d));
        }
        else
        {
            failures.Add("the product saved nothing in the first slot");
        }
        output.WriteLine(string.Join(Environment.NewLine, failures));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        return replay;
    }

    // the world part played (from the gate to the frame before the reload, or to lastFrame): the replay, the save folder its save screen wrote to, the frames
    // messages: the program's message globals as the town part left them (null: the gate's own town's)
    private static (SessionReplay Replay, MemorySaveFolder Saves, int Frames) PlayTheWorld(string folder, string recording, string game, IReadOnlyList<RecordedScreenTurn> turns,
        int? lastFrame = null, WW.Core.Scripts.MessageTables? messages = null)
    {
        string[] Lines(string name) => File.ReadAllLines(Path.Combine(recording, name));
        var session = RecordedSession.Parse(Lines(RecordedSession.TraceFileWithDrawCounts), Lines(RecordedSession.ScriptFile), Lines(RecordedScreens.LogFile3));
        var saved = File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav"));
        var files = new FolderGameFiles(game);
        var (start, town) = AtTheGate(files, saved);
        town.Messages = messages ?? town.Messages;
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]>(), SavedAt(saved));
        var replay = new SessionReplay(session, start.Save!, start, null, turns, town, TownGates.Place(0, TownGates.Leads(Village, Gate, 0).Entry, default))
        {
            SaveFolder = saves, Mouse = SessionReplayTests.Mouse(folder),
            CreatureDumps = SessionReplayTests.Dumps("mon", folder), ObjectDumps = SessionReplayTests.Dumps("obj", folder),
        };
        // the frames up to the reload (the load of the saved game from the main menu: the next part)
        var frames = lastFrame ?? ReloadLine(session) - 1;
        replay.Run(frames, stopWhenAllDiffer: false);
        return (replay, saves, frames);
    }

    /// <summary>The recording of the playthrough cut at world frame 1,041 and saved there.</summary>
    public const string NpcSaveFolder = "npcsave-20261203";

    /// <summary>
    /// A save made while an NPC's message waits in the queue: the playthrough's town, then its world to frame 1,041 (the Traveler's question waits for its
    /// answer), saved from the save screen. The town part's message globals go on into the world (the guide's and the armory's guildmaster's lines in the
    /// queue's places past the Traveler's), and the save equals the original's byte for byte, its segment's message queue with them.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ASaveWithAnNpcsQuestionWaitingEqualsTheOriginals()
    {
        if (Town(NpcSaveFolder) is not { } town || Recording(NpcSaveFolder) is not { } recording)
        {
            return;
        }
        string[] Lines(string name) => File.ReadAllLines(Path.Combine(recording, name));
        var frames = RecordedSession.Parse(Lines(RecordedSession.TraceFileWithDrawCounts), Lines(RecordedSession.ScriptFile), Lines(RecordedScreens.LogFile3)).Frames.Count;
        var queued = SaveGameReader.Parse(File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav"))).Segment!.MessageIds!.Queued;
        Assert.True(queued > 0, "the original saved no message waiting");
        World(NpcSaveFolder, frames, town.Messages);
    }

    /// <summary>The recording's part from the load of the saved game on (the cut of <see cref="Folder"/> at its reload: the project's design notes).</summary>
    public const string BackFolder = Folder + "-back";

    /// <summary>
    /// The load of the saved game from the main menu and the way back from the crypt's chamber (level 0) up its stair, where the level's graveyard skeletons
    /// that followed the party hold it, from the original's own save, going on from the world the program played before it (the world part to the quit: the
    /// generator and the globals no load sets): every state column on every frame, every creature and object field at every dump, the world's turns and, when
    /// the party comes home (the gate, or the temple's graveyard after a wipe), the hub's; the roster then equals the one the original's run left in its
    /// folder, byte for byte.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheLoadAndTheWayBackAreReplayed() => Back(Environment.GetEnvironmentVariable("WW_PLAYTHROUGH_BACK") is { Length: > 0 } other ? other : BackFolder);

    internal SessionReplay? Back(string folder)
    {
        if (Recording(folder) is not { } recording || WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(folder) is not { } turns
            || Recording(Chosen) is not { } whole || SessionReplayTests.ScreenTurns(Chosen) is not { } wholeTurns)
        {
            return null;
        }
        string[] Lines(string name) => File.ReadAllLines(Path.Combine(recording, name));
        var session = RecordedSession.Parse(Lines(RecordedSession.TraceFileWithDrawCounts), Lines(RecordedSession.ScriptFile), Lines(RecordedScreens.LogFile3));
        var bytes = File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav"));
        var files = new FolderGameFiles(game);
        var parsed = SaveGameReader.Parse(bytes);
        var start = LevelLoader.Load(parsed, files) with { SaveBytes = bytes };
        var home = TownGame.Open(files, null, _ => { }, 1);
        // the load from the hub after the quit to the main menu goes on from the world the program played before it (the world part, to the quit): its
        // generator, which no load seeds again, and the globals no load sets (body.c's bob, the view's catch-up, the waves' phase)
        var before = PlayTheWorld(Chosen, whole, game, wholeTurns).Replay.Game.World;
        var replay = new SessionReplay(session, parsed, start, null, turns, home, worldBefore: before)
        {
            SaveFolder = new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = bytes }, SavedAt(bytes)), Mouse = SessionReplayTests.Mouse(folder),
            CreatureDumps = SessionReplayTests.Dumps("mon", folder), ObjectDumps = SessionReplayTests.Dumps("obj", folder),
        };
        var frames = session.Frames.Count;
        var results = replay.Run(frames, stopWhenAllDiffer: false);
        output.WriteLine(replay.Summary());
        LastReplay = replay;
        var failures = results.Where(r => Columns.Contains(r.Column) && r.Held < frames)
            .Select(r => $"{r.Column}: held {r.Held} of {frames}; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        failures.AddRange(replay.DumpDifferences.SelectMany(d => d.Value.Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).Take(40));
        failures.AddRange(replay.ObjectDumpDifferences.SelectMany(d => d.Value.Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).Take(40));
        failures.AddRange(replay.WorldResults.Where(p => p.Equal != replay.WorldTurns).Select(p => $"world {p.Part}: {p.Equal} of {replay.WorldTurns}; first {p.FirstDifference}"));
        failures.AddRange(replay.TownResults.Where(p => p.Equal != replay.TownTurns.Turns).Select(p => $"hub {p.Part}: {p.Equal} of {replay.TownTurns.Turns}; first {p.FirstDifference}"));
        // the roster once the party is home (the hub's turns): the one the original's run left in its folder
        if (replay.TownTurns.Turns > 0 && File.Exists(Path.Combine(recording, "files", GameArchive.RosterFile)) && !File.ReadAllBytes(Path.Combine(recording, "files", GameArchive.RosterFile)).AsSpan().SequenceEqual(home.Roster.Bytes()))
        {
            failures.Add("the roster differs from the one the original's run left");
        }
        output.WriteLine(string.Join(Environment.NewLine, failures));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        return replay;
    }

    // the walk at the gate's entry with the party the original took through it: its adventure archive's roster and journals, the members in the save's party
    // order, the guide's greeting given (NewGameSaveTests' way through the gate)
    private static (WW.Runner.Walk.WalkStart Start, TownGame Town) AtTheGate(FolderGameFiles files, byte[] saved)
    {
        var archive = GameArchive.Parse(SaveFile.Parse(saved).AdventureArchive!);
        var town = TownGame.Open(files, archive.Roster!, _ => { }, 1);
        RosterRules.ResetToInn(town.Roster);
        var game = SaveGameReader.Parse(saved);
        foreach (var slot in game.PartySlots)
        {
            var name = game.Members.First(m => m.Slot == slot).Character.Name;
            var place = RosterRules.Listed(town.Roster).First(s => town.Roster.Read(s).NameText == name);
            town.Party.Add(town.Roster.Read(place));
            town.Roster.Values[place] = Inn.InTheParty;
        }
        town.Folder.GarethGreets(WW.Runner.Walk.NewGameWorld.StartSeconds());
        // the members' journals as the town left them (the guide's scene wrote Gareth's lines and his dream: the town's part replays it)
        for (var n = 0; n < GameArchive.Journals; n++)
        {
            if (archive.File(GameArchive.JournalFile(n)) is { } journal)
            {
                town.Folder.Files.Set(GameArchive.JournalFile(n), journal);
            }
        }
        var start = WW.Runner.Walk.NewGameWorld.Start(files, town.Party, town.Roster, 0, town.Folder.WorldClock, town.Random.Seed,
            town.Folder.Segment(0) is { } bytes ? WW.Content.Saves.SegmentReader.Parse(bytes) : null, town.Folder.WorldStates, town.Folder.MindBits);
        town.Leave();
        return (start, town);
    }

    // the line where the saved game is loaded again from the main menu: the one after the longest pause between two lines (the save screen, the quit, the
    // hub, the main menu and the load screen); the first of the next part
    internal static int ReloadLine(RecordedSession session) =>
        Enumerable.Range(1, session.Frames.Count - 1).MaxBy(n => session.Frames[n].TimeMs - session.Frames[n - 1].TimeMs) + 1;

    // the date the original's run wrote into its save ("December 2, 2026   3:13 PM"): the product's save folder's clock
    private static DateTime SavedAt(byte[] saved)
    {
        var text = System.Text.Encoding.Latin1.GetString(SaveFile.Parse(saved).Date).Split('\0')[0];
        return DateTime.ParseExact(string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)), "MMMM d, yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Report(IEnumerable<InnReplayPart> screens)
    {
        foreach (var s in screens)
        {
            output.WriteLine($"{s.Screen}: {s.Turns} turns; " + string.Join("; ", s.Parts.Select(p => $"{p.Part} {p.Held}/{p.Equal} {p.FirstDifference}")));
        }
    }
}

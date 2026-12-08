using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Content.Replay;
using WW.Runner.Replay;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The product's replay of the user's session: the walk from the session's save, fed the recorded input, compared per frame with the
/// original's state trace. A prefix of the session, so a merge that loses a frame the product held fails here. The floors are what the product
/// reached on the baseline the folder has (the second, with the frame length column, where it is there; else the first); a product that holds more raises them.
/// Without the game folder, the fixture save or the session folder the test reports NOT RUN.
/// </summary>
public sealed class SessionReplayTests
{
    private const int Prefix = 450;
    internal const string SessionFolder = "session-20261104-162948";

    // the frames each column holds from the start, at least (replay.md section 0), on the first baseline; mon and obj are not proved at frame 1 and are not asserted
    private static readonly Dictionary<string, int> Floors = new()
    {
        ["seed"] = 121, ["nmon"] = Prefix, ["pc"] = Prefix, ["clk"] = 387, ["gs"] = Prefix, ["rdy"] = Prefix, ["tgt"] = Prefix, ["efx"] = Prefix, ["cam"] = 447,
    };

    // on the second baseline (the frame length column: no seam for a frame's length)
    private static readonly Dictionary<string, int> FloorsWithFrameMs = new(Floors)
    {
        ["seed"] = 447, ["clk"] = 447,
    };

    // the session beside the game copy, as the save is, or WW_SESSION_DIR
    // another recording of the recordings folder (the sheet tour) by its folder's name
    // the third session starts from its own fixture
    // the fourth's start keeps the save's bytes (its archive's segments are the working files a segment change reads, as the host's replay keeps them)
    internal static (SaveGame Save, WalkStart Start, RecordedSession Session)? Load(string folder = SessionFolder, string? fixture = null, bool keepBytes = false)
    {
        var game = WalkGameTests.GameFolder();
        var save = fixture is null ? TestSettings.SaveFile(game) : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", fixture + ".sav"));
        var session = folder == SessionFolder && Environment.GetEnvironmentVariable("WW_SESSION_DIR") is { Length: > 0 } dir ? dir
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folder));
        if (game is null || save is null || !File.Exists(save) || session is null || !Directory.Exists(session))
        {
            TestSettings.NotRun("NOT RUN: the replay needs WW_GAME_DIR, the fixture save and the session folder (WW_SESSION_DIR)");
            return null;
        }
        var parsed = SaveGameReader.Parse(File.ReadAllBytes(save));
        string[] Lines(string name) => File.ReadAllLines(Path.Combine(session, name));
        // the latest baseline the folder has, as the host prefers it
        var trace = RecordedSession.TraceFileIn(name => File.Exists(Path.Combine(session, name)));
        var start = LevelLoader.Load(parsed, new FolderGameFiles(game));
        return (parsed, keepBytes ? start with { SaveBytes = File.ReadAllBytes(save) } : start, RecordedSession.Parse(Lines(trace), Lines(RecordedSession.ScriptFile),
            Lines(RecordedSession.LogFileIn(name => File.Exists(Path.Combine(session, name))))));
    }

    /// <summary>The prefix holds each column for at least the frames the product reached, and the summary names the seams and the dropped input.</summary>
    [Fact]
    public void TheProductHoldsTheSessionsFirstFrames()
    {
        if (Load() is not { } loaded)
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null);
        var results = replay.Run(Prefix, stopWhenAllDiffer: false);
        var floors = loaded.Session.ColumnIndex(RecordedSession.FrameMsColumn) >= 0 ? FloorsWithFrameMs : Floors;
        var failures = results.Where(r => floors.TryGetValue(r.Column, out var floor) && r.Held < floor)
            .Select(r => $"{r.Column}: held {r.Held}, at least {floors[r.Column]} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        Assert.Equal(1, replay.Seams.GetValueOrDefault("reload (the save loaded again from the menus)"));
        // the encounter rolls of the prefix (frames 1 and 224) and the rest's minutes ran in the C#; the encounters' timer is the port's
        Assert.True(replay.Game.World.EncounterState.Time > 0, "the encounter roll's timer never ran");
    }

    // The town hub: with the session's screen trace the product plays the town's hub and comes back to the world (frame 448), so the clock and the
    // random sequence hold past it. The level is written and read back across the town and the party placed at the entry
    // (PCPartyGroup_, AssignPartyCamera_), body.c's timers and the level's fauna kept. The fauna's spawn and a made creature's set-up
    // (MonsterEntry_), the mouse's look (ProcessMouseIO_, fed by the original's mouse motion): the random sequence holds to 1,073 (1,074: an NPC's talking
    // gesture, which waits on the speech's state: sound), the creature count to 1,077, the view to 2,177 (2,178: the party stopped by a creature the sequence
    // placed). The speech queue (the talk bits, sound off as the reference was recorded) and the NPCs' talking gestures, the NPC
    // message check at the frame's end, the encounters held while an NPC talks, the members' lexicons: the sequence to 1,266 (1,267: a flier's walk animation,
    // which the model's animation sets decide, not ported), the creature count to 1,335, the members' records to 1,607 (both after the sequence parted).
    // The models' animation sets, the level load's draws in the original's order (the trees' kinds), the fight mode's tests before a
    // blow (safe mode), the members' NPC registers in the pc column: the sequence to 1,745 (1,746: an NPC's talking gesture the original does not make), the
    // creature count past the prefix, the members' records to 1,751, the view to 2,585 (the prefix is 2,600 frames for it).
    // A member's answer through DisplayResponse_, the experience paid, the steered body's gait, the options' view distance, a made
    // creature's reach and NPC record, the members' cries, the frame's game time and the fight ramp, a hit's blood, the effects' clock across the loads, the
    // growl's talk bit, the steered member's turn to its target: the sequence to 2,927 (2,928: a missile's model collision draws, not examined), the view
    // to 3,179, the members' records, the effects and the creature count past the prefix (3,200 frames, about 10 s).
    // A creature's body moved by its animation's frame (SetMonsterGraphObject_'s root motion), a member's ready stance ended after 3 s,
    // the input at the times the platform ran it (the baseline log's), ClearActionQ_ as the steering passes: the sequence to 3,410 (3,411: the creatures' turn
    // runs in a turn-based fight where the original's time stands still), the view to 3,245, the members' records and the effects to 3,415 (3,420 frames)
    // The turn order (the steering passes on at the turn's end in a fight), a leaving NPC vanishes, the kill counters in the record:
    // the sequence to 3,833 (3,834: a creature's attached weapon does not fall, STAND-IN), the view to 3,511 (3,512: a look's motion history the original
    // empties), the members' records and the effects to 3,990 (4,000 frames)
    // The item objects hanging on the creatures (a dying one's weapon falls, an arrow takes its terrain slot when released, the
    // arrows stuck in a member fall as its sheet opens), an NPC's purse, the animation variant's draw, a vanished creature's removal (a departed NPC of
    // the level stays in use and its script runs on), the look's hold over a target that shows no name: every column to the session's end (6,979 frames)
    // The creatures' records and their objects (the mon and obj columns, never proved before). mon holds the first frame whole (664
    // bytes of each of 111 records, no byte borrowed) and stops at the second on the raft's path (its turning object is not loaded); obj holds 4,493 frames
    // and equals the original's on all but two; the dumps of the original's memory along the session say which fields differ
    // The raft's turning object is loaded (LoadModelRotObj_, NewRotObject_, RObj_Read_), an NPC's loot words are cleared as LoadNPC_
    // clears them, an NPC's greeting follows the live banner leaders, the encounters' purge window starts where the segment keeps it: every column holds the
    // whole session, mon and obj too, and no dumped field differs
    private const int PrefixPastTheTown = 6979;
    private static readonly Dictionary<string, int> FloorsPastTheTown = new()
    {
        ["seed"] = PrefixPastTheTown, ["nmon"] = PrefixPastTheTown, ["pc"] = PrefixPastTheTown, ["clk"] = PrefixPastTheTown, ["gs"] = PrefixPastTheTown,
        ["rdy"] = PrefixPastTheTown, ["tgt"] = PrefixPastTheTown, ["efx"] = PrefixPastTheTown, ["cam"] = PrefixPastTheTown,
        ["mon"] = PrefixPastTheTown, ["obj"] = PrefixPastTheTown,
    };

    // the dumps of the original's creature records or hashed objects beside the session's baselines (dumps/<kind>_<frame>.bin, trace.c D6PLAT_TRACE_DUMP), by
    // frame; empty where the folder has none
    internal static Dictionary<int, byte[]> Dumps(string kind, string folder = SessionFolder)
    {
        var game = WalkGameTests.GameFolder();
        var session = folder == SessionFolder && Environment.GetEnvironmentVariable("WW_SESSION_DIR") is { Length: > 0 } dir ? dir
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folder));
        var dumps = session is null ? null : Path.Combine(session, "dumps");
        return dumps is null || !Directory.Exists(dumps) ? [] : Directory.GetFiles(dumps, kind + "_*.bin").ToDictionary(
            f => int.Parse(Path.GetFileNameWithoutExtension(f)[(kind.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture), File.ReadAllBytes);
    }

    // the original's mouse motion beside the session's baselines (RecordedMouse.File), null where the folder has none
    internal static RecordedMouse? Mouse(string folder = SessionFolder)
    {
        var game = WalkGameTests.GameFolder();
        var session = folder == SessionFolder && Environment.GetEnvironmentVariable("WW_SESSION_DIR") is { Length: > 0 } dir ? dir
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folder));
        var path = session is null ? null : Path.Combine(session, RecordedMouse.File);
        return RecordedMouse.Parse(path is not null && File.Exists(path) ? File.ReadAllLines(path) : null);
    }

    internal static IReadOnlyList<RecordedScreenTurn>? ScreenTurns(string folder = SessionFolder)
    {
        var game = WalkGameTests.GameFolder();
        var session = folder == SessionFolder && Environment.GetEnvironmentVariable("WW_SESSION_DIR") is { Length: > 0 } dir ? dir
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folder));
        if (session is null || RecordedScreens.Load(name => File.Exists(Path.Combine(session, name)) ? File.ReadAllLines(Path.Combine(session, name)) : null) is not { } turns)
        {
            Console.WriteLine("NOT RUN: the session folder has no screen trace (baseline-screen.tsv with baseline-screen.log)");
            return null;
        }
        return turns;
    }

    /// <summary>
    /// The town hub, methods a and c: every recorded turn of the town's hub (four visits of the user's session, 1,099 turns) played
    /// through the hub's rules and the original's layout from the pointer the turn read; after each turn the hub's state, its texts and its mouse fields equal
    /// the original's line.
    /// </summary>
    [Fact]
    public void TheHubHoldsEveryRecordedTurn()
    {
        if (Load() is not { } loaded || ScreenTurns() is not { } turns)
        {
            return;
        }
        var visits = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns).ReplayTownVisits();
        Assert.Equal(4, visits.Count);
        Assert.Equal(1099, visits.Sum(v => v.Turns));
        var differences = visits.SelectMany(v => v.Parts.Where(p => p.Equal != v.Turns).Select(p => $"visit after frame {v.AfterFrame}: {p.Part} equal on {p.Equal} of {v.Turns}; {p.FirstDifference}"));
        Assert.True(visits.All(v => v.AllHeld), string.Join(Environment.NewLine, differences));
    }

    /// <summary>
    /// The town hub, method a: the product's own game enters the hub where the session's click opens the town (frames 265 and 447), plays its recorded turns,
    /// leaves by the gate the user clicked and goes on in the world: the columns hold past the screen for at least the frames it reached.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductPlaysTheTownAndGoesOn()
    {
        if (Load() is not { } loaded || ScreenTurns() is not { } turns || loaded.Session.ColumnIndex(RecordedSession.FrameMsColumn) < 0)
        {
            return;
        }
        if (Mouse() is not { } mouse)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the session folder has no mouse motion (" + RecordedMouse.File + ")");
            Console.WriteLine("NOT RUN: the session folder has no mouse motion (" + RecordedMouse.File + ")");
            return;
        }
        var (creatureDumps, objectDumps) = (Dumps("mon"), Dumps("obj"));
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = mouse, CreatureDumps = creatureDumps, ObjectDumps = objectDumps };
        var results = replay.Run(PrefixPastTheTown, stopWhenAllDiffer: false);
        var failures = results.Where(r => FloorsPastTheTown.TryGetValue(r.Column, out var floor) && r.Held < floor)
            .Select(r => $"{r.Column}: held {r.Held}, at least {FloorsPastTheTown[r.Column]} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        // the dumps along the session: every dumped frame reached, and no field differs
        Assert.False(creatureDumps.Count == 0 && Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the session folder has no dumps (dumps/mon_<frame>.bin)");
        Assert.Equal(creatureDumps.Count, replay.DumpDifferences.Count);
        Assert.Equal(objectDumps.Count, replay.ObjectDumpDifferences.Count);
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
        Assert.Equal(841, replay.TownTurns.Turns);
        Assert.All(replay.TownResults, part => Assert.True(part.Equal == 841, $"{part.Part}: {part.FirstDifference}"));
        Assert.Null(replay.Game.Town);
    }

    // the second session: the load, the town through the gate
    // and back, a walk, the fight clock, three passes, then Pixie's spell book by its hot key (F2), the spell readied there and cast, and the thief's theft.
    // the hot keys F1 to F6 and the rest's minute in the sheet's frames (ShowWorldView_'s GetMonsterRamping_): every column holds
    // the whole session
    private const string SecondSession = "session2-20261117";
    private const int SecondSessionFrames = 1688;
    private static readonly string[] SecondColumns = ["seed", "nmon", "mon", "obj", "pc", "clk", "gs", "rdy", "tgt", "efx", "cam"];
    private static readonly Dictionary<string, int> SecondFloors = SecondColumns.ToDictionary(c => c, _ => SecondSessionFrames);

    /// <summary>
    /// The second measure: the product replays the scripted session and holds each column at least as far as the baseline
    /// reached; the town's hub and the steering hold every turn; at every dump no creature or object field differs.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheSecondSession()
    {
        if (Load(SecondSession) is not { } loaded || ScreenTurns(SecondSession) is not { } turns)
        {
            return;
        }
        var (creatureDumps, objectDumps) = (Dumps("mon", SecondSession), Dumps("obj", SecondSession));
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = Mouse(SecondSession), CreatureDumps = creatureDumps, ObjectDumps = objectDumps };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(SecondSessionFrames, replay.Played);
        var failures = results.Where(r => SecondFloors.TryGetValue(r.Column, out var floor) && r.Held < floor)
            .Select(r => $"{r.Column}: held {r.Held}, at least {SecondFloors[r.Column]} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        Assert.Equal(499, replay.TownTurns.Turns);
        Assert.All(replay.TownResults, part => Assert.True(part.Equal == 499, $"{part.Part}: {part.FirstDifference}"));
        Assert.Equal(0, replay.Seams.GetValueOrDefault("steered member (a click on a member in the 3D view, ProcessAction_'s selection: not ported)"));
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
    }

    // the third session (no user, in a dungeon: the project's study files replayed by the original from the fixture crypt-game00, the original's save
    // in the crypt, level 1, made by the project's study files): the load from the menus, a walk through CRYPTA past door 1, the chest behind it, the roaches'
    // room, Pixie's spell book and cast, her fight mode, the fight clock and a pass. The dungeon's load, the march order at the
    // world's entry, the interiors' hiding places (the fauna), the doors' nav bit: every column holds the whole session
    private const string ThirdSession = "session3-crypt-20261119", ThirdFixture = "crypt-game00";
    private const int ThirdSessionFrames = 2198, ThirdSessionDumps = 21, CryptLevel = 1;

    /// <summary>
    /// The third measure: the product loads the original's save in the crypt (a dungeon level: no terrain, the null BSP and
    /// the EXE's two placements) and replays the scripted session; every column holds every frame and no creature or object field differs at any dump.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheThirdSessionInADungeon()
    {
        if (Load(ThirdSession, ThirdFixture) is not { } loaded || ScreenTurns(ThirdSession) is not { } turns)
        {
            return;
        }
        Assert.Equal(CryptLevel, loaded.Save.Spoke);
        Assert.Equal([WW.Core.Physics.PlacedInterior.NullName, "CRYPTA", "CRYPTB"], loaded.Start.Level.Interiors.Interiors.Select(i => i.Name.ToUpperInvariant()));
        var (creatureDumps, objectDumps) = (Dumps("mon", ThirdSession), Dumps("obj", ThirdSession));
        Assert.Equal(ThirdSessionDumps, creatureDumps.Count);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = Mouse(ThirdSession), CreatureDumps = creatureDumps, ObjectDumps = objectDumps };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(ThirdSessionFrames, replay.Played);
        var failures = results.Where(r => SecondColumns.Contains(r.Column) && r.Held < ThirdSessionFrames)
            .Select(r => $"{r.Column}: held {r.Held}, at least {ThirdSessionFrames} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
    }

    // the fourth session (no user, two segment changes: the project's study files replayed by the original from the fixture segment-game01, the
    // original's save in level 0's crypt chamber, made by the project's study files from crypt-game00): the lever pulled, the party moved into the crypt
    // (level 1, restored from the save's segment), the crypt's lever pulled, the party back on level 0 (restored from the segment written at the first change)
    private const string FourthSession = "session4-segments-20261126", FourthFixture = "segment-game01";
    private const int FourthSessionFrames = 1282, FourthSessionDumps = 20, ChamberLevel = 0;

    /// <summary>
    /// The fourth measure: two segment changes (NewSpokeSegment_) replay whole: every column holds every frame, no
    /// creature or object field differs at any dump, and each segment the product writes at a change is byte for byte the one the original wrote.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheFourthSessionAcrossTwoSegmentChanges()
    {
        if (Load(FourthSession, FourthFixture, keepBytes: true) is not { } loaded || ScreenTurns(FourthSession) is not { } turns)
        {
            return;
        }
        Assert.Equal(ChamberLevel, loaded.Save.Spoke);
        var (creatureDumps, objectDumps) = (Dumps("mon", FourthSession), Dumps("obj", FourthSession));
        Assert.Equal(FourthSessionDumps, creatureDumps.Count);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = Mouse(FourthSession), CreatureDumps = creatureDumps, ObjectDumps = objectDumps };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(FourthSessionFrames, replay.Played);
        var failures = results.Where(r => SecondColumns.Contains(r.Column) && r.Held < FourthSessionFrames)
            .Select(r => $"{r.Column}: held {r.Held}, at least {FourthSessionFrames} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
        // the segments written at the two changes: level 0's at the first, the crypt's at the second (the original's files from its run's game copy)
        var folder = Path.GetFullPath(Path.Combine(WalkGameTests.GameFolder()!, "..", "..", "recordings", FourthSession));
        foreach (var spoke in new[] { 0, 1 })
        {
            AssertSegmentAsWritten(File.ReadAllBytes(Path.Combine(folder, $"written-D6SEG{spoke:00}.GAM")), replay.Game.Folder.Segment(spoke)!);
        }
    }

    // the fifth session (no user, two segment changes: the project's study files replayed by the original from the fixture firstvisit-game01, the
    // original's save in level 0's crypt chamber made by the project's study files from save100-game00, whose archive holds no segment for level 1): the
    // lever pulled, the party moved into the crypt, which the load builds from its own files (CRYPTA.BOL, CRYPTB.BOL, the events' first set-up), the crypt's
    // lever pulled, the party back on level 0 (restored from the segment written at the first change)
    private const string FifthSession = "session5-firstvisit-20261126", FifthFixture = "firstvisit-game01";
    private const int FifthSessionFrames = 1282, FifthSessionDumps = 23;

    /// <summary>
    /// The fifth measure: a segment change into a level never visited (LoadSpokeSegment_ without a segment) and back
    /// replays whole: every column holds every frame, no creature or object field differs at any dump, and each segment the product writes at a change is the
    /// one the original wrote (the fresh crypt's object numbers' tags and the lists' first numbers word for word).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheFifthSessionIntoALevelNeverVisited()
    {
        if (Load(FifthSession, FifthFixture, keepBytes: true) is not { } loaded || ScreenTurns(FifthSession) is not { } turns)
        {
            return;
        }
        Assert.Equal(ChamberLevel, loaded.Save.Spoke);
        var (creatureDumps, objectDumps) = (Dumps("mon", FifthSession), Dumps("obj", FifthSession));
        Assert.Equal(FifthSessionDumps, creatureDumps.Count);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = Mouse(FifthSession), CreatureDumps = creatureDumps, ObjectDumps = objectDumps };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(FifthSessionFrames, replay.Played);
        var failures = results.Where(r => SecondColumns.Contains(r.Column) && r.Held < FifthSessionFrames)
            .Select(r => $"{r.Column}: held {r.Held}, at least {FifthSessionFrames} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
        var folder = Path.GetFullPath(Path.Combine(WalkGameTests.GameFolder()!, "..", "..", "recordings", FifthSession));
        foreach (var spoke in new[] { ChamberLevel, CryptLevel })
        {
            var (original, product) = (File.ReadAllBytes(Path.Combine(folder, $"written-D6SEG{spoke:00}.GAM")), replay.Game.Folder.Segment(spoke)!);
            AssertSegmentAsWritten(original, product);
            var (theirs, mine) = (SegmentReader.Parse(original), SegmentReader.Parse(product));
            Assert.Equal(theirs.ObjectTags, mine.ObjectTags);
            Assert.Equal(theirs.BspObjectFirst, mine.BspObjectFirst);
        }
    }

    // the header (25 words) and every block from the NPCs' on are byte for byte the original's; the objects and the creatures are compared by their read fields:
    // two differences are registered: an animated prop's frame (the props' model sequences are drawn, not stepped, in
    // the walk) and the man-record words no rule reads of a creature made in the session (the writer keeps none for it)
    private static void AssertSegmentAsWritten(byte[] original, byte[] product)
    {
        const int HeaderBytes = 25 * sizeof(int), NpcOffsetWord = 8;
        Assert.Equal(original.Length, product.Length);
        Assert.Equal(original.AsSpan(0, HeaderBytes).ToArray(), product.AsSpan(0, HeaderBytes).ToArray());
        var npcs = BitConverter.ToInt32(original, NpcOffsetWord * sizeof(int));
        Assert.Equal(original.AsSpan(npcs).ToArray(), product.AsSpan(npcs).ToArray());
        var (theirs, mine) = (SegmentReader.Parse(original), SegmentReader.Parse(product));
        Assert.Equal(theirs.Objects.Count, mine.Objects.Count);
        var objectDifferences = theirs.Objects.Zip(mine.Objects).Where(p => p.First != p.Second).Select(p => $"object {p.First.Index} (record {p.First.RecordId}): original {p.First}, product {p.Second}").ToList();
        Assert.True(objectDifferences.Count == 0, $"{objectDifferences.Count} objects differ:{Environment.NewLine}{string.Join(Environment.NewLine, objectDifferences.Take(30))}");
        Assert.Equal(theirs.Creatures.Select(c => c.ToString()), mine.Creatures.Select(c => c.ToString()));
        // the lists a record's text leaves out: the items on each creature's attach places
        Assert.Equal(theirs.Creatures.Select(c => string.Join(",", c.AttachedItems)), mine.Creatures.Select(c => string.Join(",", c.AttachedItems)));
    }

    /// <summary>The save's ready modes reach the walk: the fixture has all six members in the fight mode (21), as RestoreCurrentGame_ reads them.</summary>
    [Fact]
    public void TheWalkStartsWithTheSavesReadyModes()
    {
        if (Load() is not { } loaded)
        {
            return;
        }
        Assert.All(loaded.Save.ReadyModes, m => Assert.Equal(21, m));
        Assert.All(new WalkGame(loaded.Start).World.ReadyModes, m => Assert.Equal(21, m));
    }

    /// <summary>The trace's hash, checked on values worked by hand: an empty effect table (32 slots of "-") is the session's efx column, f038f9a5.</summary>
    [Fact]
    public void TheHashIsTheTracesFnv()
    {
        var hash = 2166136261u;
        for (var slot = 0; slot < 32; slot++)
        {
            hash = OriginalColumns.Fnv(hash, "-"u8);
        }
        Assert.Equal(0xF038F9A5u, hash);
    }
}

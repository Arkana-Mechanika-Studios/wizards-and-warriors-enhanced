using System.IO.Compression;
using System.Text;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Recording;
using WW.Recording.Marks;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The glitch marker and the inspect box (rewrite/public/the project's design notes): a mark's data and pictures, how a report packs
/// it, and the replay of a report to a mark's frame, where the same pick is under the same point.
/// </summary>
// new: tests of the glitch marks
[Collection("console")]
public sealed class GlitchMarkTests
{
    private static string Temp() => Directory.CreateTempSubdirectory("ww-mark-").FullName;

    private static GlitchMark Mark(int number, string note = "the wall is wrong") => new(number, 1, 120, "00000000DEADBEEF", note, "software renderer", 640, 480, "world", "level 0, eye 1,2,3, party at 4,5,6",
        BookPicture(number), [new MarkSpot(100, 200, 100, 200, MarkBook.CropName(number, 1), new PointFacts("creature", 7, "20000003", "SKELETON", "models/monster/SKELETON.MDL", "30.29",
            "creature slot 3, level 2, hit points 9/12", "10,20,30 tile 4,5", "light 12, point light 0", ""))]);

    private static string BookPicture(int number) => MarkBook.PictureName(number);

    /// <summary>A mark goes through its JSON as it is, and its facts read as short lines a person can follow.</summary>
    [Fact]
    public void AMarkGoesThroughItsJsonAndItsFactsReadAsLines()
    {
        var mark = Mark(1);
        var back = Assert.Single(GlitchMark.FromJson(GlitchMark.ToJson([mark])));
        Assert.Equal(mark.Note, back.Note);
        Assert.Equal((mark.Walk, mark.Frame, mark.Hash), (back.Walk, back.Frame, back.Hash));
        Assert.Equal(mark.Spots[0].Facts, back.Spots[0].Facts);
        var lines = mark.Spots[0].Facts.Lines();
        Assert.Equal("creature: SKELETON", lines[0]);
        Assert.Contains("file: models/monster/SKELETON.MDL", lines);
        Assert.Contains("record: creature slot 3, level 2, hit points 9/12", lines);
        Assert.Contains("pick 00000007, tag 20000003", lines);
        var onInterface = (mark.Spots[0].Facts with { Interface = "World Mode 1 (Button); box 10,20 to 40,60; picture ball1.bmp" }).Lines();
        Assert.Equal(["interface: World Mode 1 (Button)", "  box 10,20 to 40,60", "  picture ball1.bmp"], onInterface.Take(3));
    }

    /// <summary>The book keeps the newest marks (and their pictures), numbers a new mark after the last made, and names the pictures by mark and spot.</summary>
    [Fact]
    public void TheBookKeepsTheNewestMarksAndTheirPictures()
    {
        var book = new MarkBook();
        for (var n = 1; n <= MarkBook.Limit + 3; n++)
        {
            Assert.Equal(n, book.NextNumber);
            book.Add(Mark(n), new Dictionary<string, byte[]> { [MarkBook.PictureName(n)] = [1], [MarkBook.CropName(n, 1)] = [2] });
        }
        Assert.Equal(MarkBook.Limit, book.Count);
        Assert.Equal(4, book.Marks[0].Number);
        Assert.Equal(2 * MarkBook.Limit, book.Files.Count);
        Assert.DoesNotContain("mark-01-picture.png", book.Files.Keys);
        Assert.Contains("mark-04-spot1-crop.png", book.Files.Keys);
    }

    /// <summary>A crop is the size asked for, stays inside the picture at its edges, and shows where the player pointed.</summary>
    [Fact]
    public void ACropShowsThePointAndStaysInsideThePicture()
    {
        var (width, height) = (640, 480);
        var rgba = new byte[width * height * 4];
        Array.Fill(rgba, (byte)90);
        foreach (var (fx, fy) in new[] { (0.5, 0.5), (0.0, 0.0), (1.0, 1.0) })
        {
            var png = MarkPictures.Crop(rgba, width, height, fx, fy);
            Assert.Equal([137, 80, 78, 71], png[..4]);
            Assert.Equal(MarkPictures.CropSize, (png[18] << 8) | png[19]);       // the PNG header's width
        }
    }

    /// <summary>A report with marks holds marks.json and the mark pictures, says how many marks it holds in its text and in the player's line, and has the user's name out of the notes.</summary>
    [Fact]
    public void AReportHoldsTheMarksAndTheirPicturesWithoutTheUserName()
    {
        var home = Temp();
        var settings = Path.Combine(home, "settings.json");
        var book = new MarkBook();
        book.Add(Mark(1, $"{Environment.UserName} saw a hole in the wall"), new Dictionary<string, byte[]> { [MarkBook.PictureName(1)] = [9], [MarkBook.CropName(1, 1)] = [8] });
        Environment.SetEnvironmentVariable("WW_NO_OPEN", "1");
        var line = ReportMaker.Make(new ReportInput(settings, "test", null, null, "none", book));
        Assert.Contains("It holds 1 glitch mark(s)", line);
        using var zip = ZipFile.OpenRead(Assert.Single(Directory.GetFiles(Path.Combine(home, "reports"))));
        Assert.Equal(["marks.json", "marks/mark-01-picture.png", "marks/mark-01-spot1-crop.png", "report.txt", "settings/settings.json"],
            zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).Where(n => n != "settings/settings.json").Append("settings/settings.json").ToList());
        string Text(string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();
        Assert.Contains("glitch marks: 1", Text("report.txt"));
        Assert.Contains("mark 1: walk 1, frame 120", Text("report.txt"));
        Assert.DoesNotContain(Environment.UserName, Text("marks.json"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("saw a hole in the wall", Text("marks.json"));
        // the bare file reads back as the report's marks
        var bytes = zip.GetEntry("marks.json")!;
        using var stream = bytes.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Assert.Single(GlitchMark.FromJson(copy.ToArray()));
    }

    /// <summary>
    /// A scripted run with a mark replays to the mark's frame, and there the software renderer finds the same pick (and the same facts) under the mark's point as the
    /// live run did; a mark whose frame the recording does not reach is said.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AMarkReplaysToItsFrameWithTheSamePickUnderThePoint()
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The mark replay needs WW_GAME_DIR and the fixture save.");
            return;
        }
        var files = new DirectoryGameFiles(folder);
        var (recording, mark, livePicks) = RecordWithAMark(files, File.ReadAllBytes(savePath));
        // through a report zip, as a player sends it
        var home = Temp();
        var book = new MarkBook();
        book.Add(mark, new Dictionary<string, byte[]>());
        Environment.SetEnvironmentVariable("WW_NO_OPEN", "1");
        var zipPath = ReportPacker.Pack(new ReportInput(Path.Combine(home, "settings.json"), "test", null, recording.ToBytes(), "test", book));
        var report = ReportFile.Read(zipPath);
        using var reached = MarkReplay.Run(report.Recording, report.Marks, files, 1);
        Assert.True(reached.Frame.Reached, reached.Message);
        Assert.True(reached.SameGame, reached.Message);
        var picture = new Framebuffer(640, 480);
        var seen = MarkViewer.Look(reached, files, picture);
        Assert.Equal(livePicks.Count, seen.Count);
        for (var i = 0; i < seen.Count; i++)
        {
            Assert.Equal(livePicks[i], seen[i].Pick);
            Assert.True(seen[i].SameAsMark, string.Join(" | ", seen[i].Facts.Lines()));
            Assert.Equal(mark.Spots[i].Facts, seen[i].Facts);
        }
        Assert.Contains(seen, s => s.Pick != ScenePick.None);
        var missing = MarkReplay.Run(report.Recording, [mark with { Number = 2, Frame = 99999 }], files, 2);
        Assert.False(missing.Frame.Reached);
        Assert.Contains("ends before frame 99999", missing.Message);
    }

    /// <summary>
    /// The program's own marker, driven by a script (Ctrl-F11, a click, a typed note, Enter) and its pictures: the report it makes holds the mark, and both hosts replay
    /// the report to the mark's frame and find the game the marked one.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AScriptedMarkInTheProgramGoesIntoTheReportAndBothHostsReplayToIt()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the marker test needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Temp();
        // the scripted menu keys leave the walk at frame 40: the mark is at 20, the report at 30
        HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"), "--new-game", save,
            "--renderer", "cpu", "--size", "640x480", "--plain-menus", "--no-sound", "--menu-keys", "start:enter;40:up,enter,up,enter", "--mark-at", "20:320,200:the wall: looks wrong",
            "--mark-pictures", Path.Combine(folder, "pictures"), "--report-at", "30");
        Assert.True(File.Exists(Path.Combine(folder, "pictures", "inspect.png")) && File.Exists(Path.Combine(folder, "pictures", "marker.png")));
        var zip = Assert.Single(Directory.GetFiles(Path.Combine(folder, "reports"), "ww-report-*.zip"));
        var marks = ReportFile.Read(zip).Marks;
        var mark = Assert.Single(marks);
        Assert.Equal(("the wall: looks wrong", 1, 20L), (mark.Note, mark.Walk, mark.Frame));
        Assert.Single(mark.Spots);
        using (var opened = ZipFile.OpenRead(zip))
        {
            Assert.NotNull(opened.GetEntry("marks/" + MarkBook.PictureName(1)));
            Assert.NotNull(opened.GetEntry("marks/" + MarkBook.CropName(1, 1)));
        }
        var headless = HostProcess.Output("WW.Host.Headless.dll", false, "--replay-report", zip, "--game", game, "--any-build", "--mark", "1");
        Assert.Contains("the game is the marked one", headless);
        var sdl = HostProcess.Output("WW.Host.Sdl.dll", true, "--walk", "--report", zip, "--mark", "1", "--game", game, "--any-build", "--png", Path.Combine(folder, "replayed.png"));
        Assert.Contains("same as the mark", sdl);
        Assert.True(File.Exists(Path.Combine(folder, "replayed.png")));
    }

    /// <summary>
    /// The marker outside the world: a scripted mark on the original's main menu and another on the new game's town screen name the
    /// interface element and its picture file, the mark says the recording holds no frame of the screen, and a report made there holds a screenshot and the mark.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData("menu", "320,390", "t5:320,300:the start button is wrong", "front end: Front", "Front Start", "tpbutt00.bmp")]
    [InlineData("town", "320,300", "t300:320,300:the town looks wrong", "new game: TownHub", "TownHub View", "townhub")]
    public void AMarkOnTheFrontEndAndTheTownNamesTheElementAndTheReportHoldsAScreenshot(string name, string clicks, string markAt, string screen, string element, string file)
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the front end's marker test needs WW_GAME_DIR");
            return;
        }
        var folder = Path.Combine(Temp(), name);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "INTROOFF.DAT"), []);                // the intro was shown: the main menu is the first screen
        var turn = int.Parse(markAt.Split(':')[0][1..]);
        var output = HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"), "--renderer", "cpu",
            "--size", "640x480", "--no-sound", "--menu-clicks", clicks, "--frames", (turn + 100).ToString(), "--mark-at", markAt, "--mark-pictures", Path.Combine(folder, "pictures"),
            "--report-at", $"t{turn + 5}");
        Assert.Contains("mark: 1 added (1 spot(s))", output);
        Assert.True(File.Exists(Path.Combine(folder, "pictures", "inspect.png")) && File.Exists(Path.Combine(folder, "pictures", "marker.png")));
        var zip = Assert.Single(Directory.GetFiles(Path.Combine(folder, "reports"), "ww-report-*.zip"));
        var mark = Assert.Single(ReportFile.Read(zip).Marks);
        Assert.Equal(screen, mark.Screen);
        Assert.Equal(0, mark.Walk);
        Assert.Contains("holds no frame of this screen", mark.Camera);
        var facts = Assert.Single(mark.Spots).Facts;
        Assert.Equal("interface", facts.Kind);
        Assert.Contains(element, facts.Interface);
        Assert.Contains(file, facts.File + facts.Interface);
        using var opened = ZipFile.OpenRead(zip);
        Assert.NotNull(opened.GetEntry("screenshot.png"));                              // a report made outside the world holds the picture last presented
        Assert.NotNull(opened.GetEntry("marks/" + MarkBook.PictureName(1)));
        Assert.NotNull(opened.GetEntry("marks/" + MarkBook.CropName(1, 1)));
    }

    // a walk from the save recorded as the host does it; at a frame a point with something under it is picked by the software renderer and made a mark
    // (the points: a grid of the picture; those with a pick)
    private static (SessionRecording Recording, GlitchMark Mark, List<int> Picks) RecordWithAMark(IGameFiles files, byte[] save)
    {
        const int Frames = 400;
        var recorder = new SessionRecorder(ProductVersion.Text, ProductVersion.Commit);
        uint clock = 1000;
        var flow = new ProgramFlow(files, recorder.Folder(new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 11, 29, 10, 0, 0))), recorder.Clock(() => clock += 17), null) { StartNote = recorder };
        flow.StartFromSave(save);
        var game = flow.Walk!;
        recorder.WalkBegan(GameSettingsJson.ToJson(new WW.Runner.Menus.GameSettings()), game.ShowsLoading);
        using var runner = new GameRunner(game.Main);
        var renderer = new SceneRenderer(new SceneAssets(files), game.ModelNames, game.BspNames);
        var picture = new Framebuffer(640, 480);
        GlitchMark? mark = null;
        var picks = new List<int>();
        for (uint f = 0; f < Frames; f++)
        {
            var input = new FrameInput(f, 40, (ushort)(f % 90 < 60 ? WalkButtons.Forward : WalkButtons.TurnLeft), 320, 240, -1);
            recorder.Input(input);
            var output = runner.Advance(input);
            recorder.Output(FrameHasher.Hash(output));
            if (mark is null && f >= 200 && f % 20 == 0 && output.Screen.Kind == ScreenKind.None)
            {
                renderer.Render(output.Scene, picture);
                var spots = new List<MarkSpot>();
                for (var y = 40; y < 440 && spots.Count < 2; y += 40)
                {
                    for (var x = 40; x < 600 && spots.Count < 2; x += 40)
                    {
                        if (picture.PickAt(x, y) is var pick and not ScenePick.None)
                        {
                            picks.Add(pick);
                            spots.Add(new MarkSpot(x, y, x, y, "", InspectFacts.Of(game, output.Scene, pick)));
                        }
                    }
                }
                if (spots.Count > 0)
                {
                    var (walk, frame, hash) = recorder.Position;
                    mark = new GlitchMark(1, walk, frame, hash.ToString("X16"), "a test's mark", "software renderer", 640, 480, "world", InspectFacts.Camera(game, output.Scene), "", spots);
                }
            }
        }
        return (recorder.Snapshot(), mark ?? throw new InvalidOperationException("nothing was ever picked in the first 400 frames"), picks);
    }
}

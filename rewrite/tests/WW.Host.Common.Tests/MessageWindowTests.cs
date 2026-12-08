using System.Text;
using WW.Content.Text;
using WW.Core.Screens;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The message windows in HD (play test 2026-12-06, mark 2: "the text is still wrapped even though there is enough space"): Gareth's greeting on the
/// town hub, which the original breaks into four lines at its 408 pixels, is laid out from its two messages at the HD widths, in the hub's window at
/// 1920 x 1009 and in the world's; the game's own lines (the ring, the elements) stay the original's four, and the original's lettering draws them.
/// </summary>
// new: no original counterpart; the check of DialogLines.Messages and the HD windows
public sealed class MessageWindowTests
{
    private const string First = "I have seen visions of unspeakable horror in the night...", Second = "I fear the Prophecy of the Age has come to pass...";
    private static readonly string[] Said = [$"Gareth: {First}", $"Gareth: {Second}"];
    private static readonly string[] Broken = ["Gareth: I have seen visions of unspeakable horror", "in the night...", "Gareth: I fear the Prophecy of the Age has come to", "pass..."];

    /// <summary>The ring keeps the original's four lines; its messages are the two said, whole.</summary>
    [Fact]
    public void TheRingKeepsTheOriginalsLinesAndItsMessagesWhole()
    {
        if (Fixture(out var why) is not { } fixture)
        {
            TestSettings.NotRun($"NOT RUN: the dialog font needs {why}");
            return;
        }
        var lines = TownDialogLines.Of("Gareth", Said, new DialogDrag(), fixture.Font, (int)TownCommand.DialogLine);
        Assert.Equal(Broken, lines.Select(l => l.Text));
        Assert.Equal(Said, TownDialogLines.Messages("Gareth", Said, new DialogDrag(), fixture.Font).Where(m => m.Length > 0));      // the empty: the ring's unwritten lines
        var ring = WorldRing(fixture.Font);
        Assert.Equal(Broken.Reverse(), Enumerable.Range(0, 4).Select(ring.Text));
        Assert.Equal(Said, ring.Messages(0, 8).Select(m => string.Concat(m.Select(p => p.Text))).Where(m => m.Length > 0));
        Assert.Equal([null, " ", null, " "], Enumerable.Range(0, 4).Reverse().Select(ring.Joins));
        // a window scrolled back one line ends its newest message there
        Assert.Equal([Said[0], "Gareth: I fear the Prophecy of the Age has come to"], ring.Messages(1, 3).Select(m => string.Concat(m.Select(p => p.Text))));
    }

    /// <summary>The hub's window at 1920 x 1009: HD writes each message on one line; the original's lettering writes the original's four.</summary>
    [Fact]
    public void TheHubsWindowLaysTheGreetingOutAtTheHdWidths()
    {
        if (Fixture(out var why) is not { } fixture)
        {
            TestSettings.NotRun($"NOT RUN: the hub's window needs {why}");
            return;
        }
        var frames = new ScreenFrameBuffer();
        var frame = frames.Frame(ScreenKind.TownHub, 0, 0, TownDialogLines.Of("Gareth", Said, new DialogDrag(), fixture.Font, (int)TownCommand.DialogLine));
        var texts = new Dictionary<string, string>();
        DialogSpeakers.Add(texts, [], "Gareth");
        DialogMessages.Add(texts, nameof(TownCommand.DialogLine), TownDialogLines.Messages("Gareth", Said, new DialogDrag(), fixture.Font));
        var values = new PanelValues { Texts = texts };
        Assert.Equal(Said, Written(fixture, TextMode.Hd, p => p.Screen(frame, Canvas(), 1, null, [], values)));
        Assert.Equal(Broken, Written(fixture, TextMode.Original, p => p.Screen(frame, Canvas(), 1, null, [], values)));
    }

    /// <summary>The world's window at 1920 x 1009: the same, from the overlay's messages.</summary>
    [Fact]
    public void TheWorldsWindowLaysTheGreetingOutAtTheHdWidths()
    {
        if (Fixture(out var why) is not { } fixture)
        {
            TestSettings.NotRun($"NOT RUN: the world's window needs {why}");
            return;
        }
        var ring = WorldRing(fixture.Font);
        var overlay = new WalkOverlay([.. Enumerable.Range(0, 4).Reverse().Select(ring.Text)], [])
        {
            LineParts = [.. Enumerable.Range(0, 4).Reverse().Select(ring.Parts)],
            Messages = ring.Messages(0, 8),
        };
        // the window writes its lines from the bottom up
        Assert.Equal(Said.Reverse(), Written(fixture, TextMode.Hd, p => p.World(overlay, Canvas(), 1, null)));
        Assert.Equal(Broken.Reverse(), Written(fixture, TextMode.Original, p => p.World(overlay, Canvas(), 1, null)));
    }

    /// <summary>
    /// The guide's window while its skull is held (play test 2026-12-07: the HD lines spilled over the view above the window's top): the drag shows ten
    /// lines, so the window is pulled up to its tall size (the original's SetDialogWindow_(1)); on every frame of the drag, at 4:3 and on the wide hub,
    /// every line written lies inside the window, in HD and in the original's lettering alike, and the window's top is drawn over the view.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(320)]
    public void ADragsLinesStayInsideThePulledUpWindow(int wide)
    {
        if (Fixture(out var why) is not { } fixture)
        {
            TestSettings.NotRun($"NOT RUN: the guide's window needs {why}");
            return;
        }
        string[] said = [.. Enumerable.Range(1, 16).Select(n => $"Gareth: Line {n} of what the guide tells the party about the Mavin Sword and the prophecy...")];
        var drag = new DialogDrag();
        drag.Begin(424, trap: false);
        foreach (var y in new[] { 424, 415, 410, 403, 250 })
        {
            drag.Move(new ScreenPointer(520, y, ScreenButtons.LeftHeld));
            var lines = TownDialogLines.Of("Gareth", said, drag, fixture.Font, (int)TownCommand.DialogLine).Select(e => WideTownHub.Widen(e, wide)).ToList();
            var frame = new ScreenFrameBuffer().Frame(ScreenKind.TownHub, 0, 0, lines) with { WideColumns = wide };
            var texts = new Dictionary<string, string>();
            DialogSpeakers.Add(texts, [], "Gareth");
            DialogMessages.Add(texts, nameof(TownCommand.DialogLine), TownDialogLines.Messages("Gareth", said, drag, fixture.Font));
            var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>> { [TownDialogLines.Expanded] = TownDialogLines.Top };
            var values = new PanelValues { Texts = texts, Pictures = pictures };
            // the window's ten rows of the 32 lines the sixteen said break into, fewer near the oldest, none past it (the original's scroll runs to 128 - 10 lines, written or not)
            Assert.Equal(Math.Clamp(32 - drag.FirstLine, 0, drag.Rows), lines.Count);
            foreach (var mode in new[] { TextMode.Hd, TextMode.Original })
            {
                var (shot, bare) = (new Framebuffer(1920, 1009), new Framebuffer(1920, 1009));
                var painter = Painter(fixture, mode);
                painter.WideTown = wide > 0;
                painter.Screen(frame, new FramebufferCanvas(shot), 1, null, [], values);
                var (x0, y0, x1, y1) = painter.Placement!.ToCanvas(WideTownHub.ViewLeft, WideTownHub.PulledTop, WideTownHub.PanelLeft + wide, 480);
                var written = painter.Written!.Where(l => !l.Outline && l.Kind is "text" or "dialog" && l.Text.Length > 0).ToList();
                Assert.Equal(lines.Count > 0, written.Count > 0);
                Assert.All(written, l => Assert.True(Inside(l, (x0, y0, x1, y1)), $"{mode} at y {y}: \"{l.Text}\" outside the window {(x0, y0, x1, y1)}"));
                // and they start at one column (on the wide hub the lines over the view widen with the window, not move right)
                Assert.True(written.Count == 0 || written.Max(Left) - written.Min(Left) < 2, $"{mode} at y {y}: the lines start at {string.Join(", ", written.Select(Left).Distinct())}");
                // the window's top is drawn: its row under the top differs from the hub painted without it
                Painter(fixture, mode).Screen(frame, new FramebufferCanvas(bare), 1, null, [], new PanelValues { Texts = texts });
                var row = (int)MathF.Ceiling(painter.Placement.ToCanvas(0, WideTownHub.PulledTop + 4).Y);
                Assert.NotEqual(Row(bare, row), Row(shot, row));
            }
        }
    }

    // a line within a canvas rectangle: a bitmap line's rectangle; an HD line's runs, from a letter's height above the baseline to the baseline
    private static bool Inside(WrittenLine line, (float X0, float Y0, float X1, float Y1) window) => line.Runs.Count == 0
        ? line.Rect.X0 >= window.X0 && line.Rect.X1 <= window.X1 && line.Rect.Y0 >= window.Y0 && line.Rect.Y1 <= window.Y1
        : line.Runs.All(r => r.Baseline.X >= window.X0 && r.Baseline.X < window.X1 && r.Baseline.Y - r.Size >= window.Y0 && r.Baseline.Y <= window.Y1);

    // a line's left edge on the canvas
    private static float Left(WrittenLine line) => line.Runs.Count == 0 ? line.Rect.X0 : line.Runs.Min(r => r.Baseline.X);

    private static byte[] Row(Framebuffer picture, int y) => picture.Rgba[(y * picture.Width * 4)..((y + 1) * picture.Width * 4)];

    /// <summary>
    /// The skull held on the game's own paths (play test 2026-12-07, Gareth's opening talk over the hub): the town from the fixture's roster, Gareth's lines
    /// playing (the hub's panorama, a view element, under them) or a building's keeper's greeting, then the skull pressed and pulled up; and the world's talk
    /// with its skull pulled up (the tour's stop). Painted with the values the window makes (ScreenValues), in HD and in the original's lettering: every
    /// line lies inside the tall window and the window's top is drawn (over the panorama on the hub). With WW_SKULL_PICTURES set, the HD frames are saved
    /// there as PNG files (skull-gareth, skull-building, skull-world).
    /// </summary>
    [Fact]
    public void TheSkullPullsTheWindowUpOnTheGamesPaths()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the town needs {why}");
            return;
        }
        var roster = File.ReadAllBytes(Path.Combine(folders.Fixtures, "creation-roster.dat"));
        TownGame Town()
        {
            var town = TownGame.Open(folders.Files, roster, _ => { }, 1);
            town.SpeechOff = true;
            Assert.True(town.HubWithMembers(3));
            return town;
        }
        var gareth = Town();
        gareth.OpenGuide();
        TownDrag(folders.Files, gareth, (int)TownCommand.DialogSkull, () => gareth.Guide?.Talk.Lines.Count ?? 0, 11, 0, "skull-gareth");
        Assert.True(gareth.Guide is { Dialog.Active: true });
        var keeper = Town();
        keeper.OpenBuilding(12);
        TownDrag(folders.Files, keeper, (int)BuildingCommand.DialogSkull, () => keeper.Building?.Talk.Lines.Count ?? 0, 2, 300, "skull-building");
        Assert.True(keeper.Building is { Dialog.Active: true });
        var save = File.ReadAllBytes(Path.Combine(folders.Fixtures, "save100-game00.sav"));
        // the tour's world-npc-trade-scroll, the skull held a few pixels up (its own pull to 280 scrolls past her lines)
        const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
        var stop = ScreenTour.Walked("skull-world", new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(save, folders.Files), [94208f, 6152.5f, 11088f, 1f])), 528,
            new ScreenTour.WorldClick(250, 50, 267, Left), new ScreenTour.WorldClick(260, 40, 371, Left),
            new ScreenTour.WorldClick(266, 300, 200, PointerButtons.None) { Typed = "\r" }, new ScreenTour.WorldClick(525, 519, 431, Left),
            new ScreenTour.WorldClick(526, 519, 431, PointerButtons.LeftHeld), new ScreenTour.WorldClick(527, 519, 429, PointerButtons.LeftHeld));
        var overlay = stop.World!;
        Assert.Equal(1, overlay.DialogWindow);
        Assert.True(overlay.Lines.Count > DialogLines.Shown);
        Pulled(folders.Files, "skull-world", 1, (painter, canvas) => painter.World(overlay, canvas, 1, null), (painter, canvas) => painter.World(overlay with { DialogWindow = 0 }, canvas, 1, null));
    }

    // a town's screen played until `lines` lines are said (Gareth's: more than the tall window's ten rows, one of them broken in two) and `settle` turns
    // (a building's greeting, the tour's 300), then its skull (`skull`) pressed and pulled up, frame by frame
    private static void TownDrag(DirectoryGameFiles files, TownGame town, int skull, Func<int> said, int lines, int settle, string picture)
    {
        for (var turn = 0; turn < 4000 && (said() < lines || turn < settle); turn++)
        {
            town.Turn(0, 0, PointerButtons.None, 45, []);
        }
        Assert.True(said() >= lines, $"{picture}: {said()} lines said");
        var e = town.Frame().ElementSpan.ToArray().First(e => e.Command == skull && e.Kind == WW.HostApi.ScreenElementKind.Button);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        var models = new ScreenModels(town.Files);
        town.Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld, 45, []);
        foreach (var up in new short[] { 0, 6, 12 })
        {
            var frame = town.Turn(x, (short)(y - up), PointerButtons.LeftHeld, 45, []);
            var members = TownPanels.Of(town.PartyFrame());
            var values = ScreenValues.Town(town) with { Models = models.Of(town, 45) };
            Assert.True(values.PicturesOf(TownDialogLines.Expanded).Count > 0, $"{picture}: no tall window while the skull is held");
            // the lines the window shows (a few scrolled past may show none)
            var bare = values with { Pictures = values.Pictures.Where(p => p.Key != TownDialogLines.Expanded).ToDictionary() };
            Pulled(files, up == 0 ? picture : "", up > 0 ? 0 : lines > DialogLines.Shown ? DialogLines.Shown + 1 : 1, (painter, canvas) => painter.Screen(frame, canvas, 1, null, members, values),
                (painter, canvas) => painter.Screen(frame, canvas, 1, null, members, bare));
        }
    }

    // a frame of a pulled-up window painted in each lettering: its lines inside the tall window, its top drawn (it differs from `bare`, the frame without it),
    // and a 3D picture (the guide, a keeper) cut at the view's last row and under the window: whatever lies in the tall window above that row is drawn after it
    // (the GPU canvas lays its pictures in the order asked: the order is the picture)
    private static void Pulled(DirectoryGameFiles files, string picture, int least, Action<SkinPainter, ICanvas> paint, Action<SkinPainter, ICanvas> bare)
    {
        foreach (var mode in new[] { TextMode.Hd, TextMode.Original })
        {
            var (shot, without) = (new Framebuffer(1920, 1009), new Framebuffer(1920, 1009));
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false }) { Written = [], TextMode = mode };
            var order = new OrderCanvas(new FramebufferCanvas(shot));
            paint(painter, order);
            bare(new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false }) { TextMode = mode }, new FramebufferCanvas(without));
            var (x0, y0, x1, y1) = painter.Placement!.ToCanvas(WideTownHub.ViewLeft, WideTownHub.PulledTop, WideTownHub.PanelLeft, 480);
            if (mode == TextMode.Hd && picture.Length > 0 && Environment.GetEnvironmentVariable("WW_SKULL_PICTURES") is { Length: > 0 } folder)
            {
                File.WriteAllBytes(Path.Combine(folder, picture + ".png"), PngWriter.Encode(shot));
            }
            // the window's lines: those written at its text column
            var lines = painter.Written!.Where(l => !l.Outline && l.Kind is "text" or "dialog" && l.Text.Length > 0 && l.Box.Left is >= 110 and <= 120).ToList();
            Assert.True(lines.Count >= least, $"{picture} {mode}: {lines.Count} lines: {string.Join(" | ", painter.Written!.Where(l => !l.Outline).Select(l => $"{l.Kind} {l.Box} {l.Text}"))}");
            Assert.All(lines, l => Assert.True(Inside(l, (x0, y0, x1, y1)), $"{picture} {mode}: \"{l.Text}\" outside the window {(x0, y0, x1, y1)}"));
            var row = (int)MathF.Ceiling(painter.Placement.ToCanvas(0, WideTownHub.PulledTop + 4).Y);
            Assert.NotEqual(Row(without, row), Row(shot, row));
            var viewBottom = painter.Placement.ToCanvas(0, WideTownHub.ViewBottom).Y;
            foreach (var model in order.Drawn.Select((d, i) => (d, i)).Where(m => m.d.What == "model"))
            {
                Assert.True(model.d.Y1 <= viewBottom + 0.5f, $"{picture} {mode}: the 3D picture reaches row {model.d.Y1} below the view's {viewBottom}");
                var under = order.Drawn.Take(model.i).Where(d => d.What != "model" && d.Y0 >= y0 - 0.5f && d.Y0 < viewBottom - 0.5f && d.Y1 <= y1 + 0.5f && d.X0 >= x0 - 0.5f).ToList();
                Assert.True(under.Count == 0, $"{picture} {mode}: drawn under the 3D picture: {string.Join(", ", under)}");
            }
        }
    }

    // a canvas that draws into another and notes what it drew, in order (the 3D pictures as "model")
    private sealed class OrderCanvas(ICanvas inner) : ICanvas
    {
        public List<(string What, float X0, float Y0, float X1, float Y1)> Drawn { get; } = [];

        public int Width => inner.Width;

        public int Height => inner.Height;

        public void Clear((byte R, byte G, byte B) colour) => inner.Clear(colour);

        public void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour)
        {
            Drawn.Add(("fill", x0, y0, x1 + 1, y1 + 1));
            inner.Fill(x0, y0, x1, y1, colour);
        }

        public void Shade(int x, int y, int width, int height, (byte R, byte G, byte B) colour) => inner.Shade(x, y, width, height, colour);

        public void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount) => inner.Subtract(x0, y0, x1, y1, amount);

        public void Dim(int x0, int y0, int x1, int y1, float keep) => inner.Dim(x0, y0, x1, y1, keep);

        public void Write(string text, int x, int y, (byte R, byte G, byte B) colour) => inner.Write(text, x, y, colour);

        public void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling)
        {
            Drawn.Add(("image", x0, y0, x1, y1));
            inner.Image(image, sx, sy, sw, sh, x0, y0, x1, y1, tint, sampling);
        }

        public void Text(TextRun run)
        {
            Drawn.Add(("text " + run.Text, run.Baseline.X, run.Baseline.Y - run.Size, run.Baseline.X + 1, run.Baseline.Y));
            inner.Text(run);
        }

        public void Model(string name, ScreenModel model, float x0, float y0, float x1, float y1)
        {
            Drawn.Add(("model", x0, y0, x1, y1));
            inner.Model(name, model, x0, y0, x1, y1);
        }
    }

    // the world's ring as an NPC's lines fill it: the name in its colour, then the text
    private static DialogLines WorldRing(FontMetrics font)
    {
        var ring = new DialogLines((text, start, width) => font.StrMax(StringTable.CString(text, 0), start, width));
        foreach (var said in Said)
        {
            var bytes = Encoding.Latin1.GetBytes("\u0007Gareth: \u0001" + said["Gareth: ".Length..] + "\0");
            for (var at = 0; (at = ring.Format(bytes, at)) != 0;)
            {
            }
        }
        return ring;
    }

    // the window's lines a painter in `mode` writes (its text lines and its dialog lines with text)
    private static List<string> Written((DirectoryGameFiles Files, FontMetrics Font) fixture, TextMode mode, Action<SkinPainter> paint)
    {
        var painter = Painter(fixture, mode);
        paint(painter);
        return [.. painter.Written!.Where(l => !l.Outline && l.Kind is "text" or "dialog" && l.Text.Contains(' ', StringComparison.Ordinal) | l.Text.EndsWith("...", StringComparison.Ordinal))
            .Select(l => l.Text)];
    }

    // a painter in `mode` that keeps the lines it writes
    private static SkinPainter Painter((DirectoryGameFiles Files, FontMetrics Font) fixture, TextMode mode) =>
        new(new SkinPictures(Skin.Classic, new InterfaceAssets(fixture.Files)) { Report = false }) { Written = [], TextMode = mode };

    private static FramebufferCanvas Canvas() => new(new Framebuffer(1920, 1009));

    private static (DirectoryGameFiles Files, FontMetrics Font)? Fixture(out string why)
    {
        if (TourFixture.Folders(out why) is not { } folders)
        {
            return null;
        }
        return (folders.Files, TextReaders.ReadFont(folders.Files.Read(TextReaders.DialogFontFile), TextReaders.DialogFontFile));
    }
}

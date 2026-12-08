using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The HD interface text: the shipped font set has every character the game writes and applies its OpenType features;
/// the fit shrinks, then squeezes, then cuts, never past its limits; the setting names its modes and the interface look sets them; over every screen of the
/// tour at three window sizes the HD text stays inside its clip (no letter cut), shows names whole where it can, overlaps nothing the original's lettering
/// did not, and every mode writes the same lines and keeps every element's place; the original fonts' looks are measured as the samples found them.
/// </summary>
// new: no original counterpart; the checks of the project's design notes
public sealed class HdTextTests
{
    /// <summary>Every face of the set has a glyph of its own for printable ASCII (all the game's texts use, hd-text.md 3.1) and small capitals for a to z.</summary>
    [Fact]
    public void TheFontSetHasEveryCharacterTheGameWritesAndItsFeatures()
    {
        var set = FontSet.Default;
        Assert.NotEmpty(set.Faces);
        foreach (var face in set.Faces)
        {
            var missing = Enumerable.Range(32, 95).Select(c => (char)c).Where(c => c != ' ' && !face.Has(c)).ToList();
            Assert.True(missing.Count == 0, $"{face.Name} lacks {string.Concat(missing)}");
            var letters = "abcdefghijklmnopqrstuvwxyz";
            var plain = face.Glyphs(letters, smallCaps: false);
            var small = face.Glyphs(letters, smallCaps: true);
            Assert.True(plain.Zip(small).All(p => p.First != p.Second), $"{face.Name}: smcp does not reach every lowercase letter");
            Assert.Equal(face.Glyphs("ABC", false), face.Glyphs("ABC", true));      // capitals stay capitals
        }
        // every skin font key has a role
        foreach (var key in new[] { "title", "trapTitle", "caption", "names", "panel", "font9", "font10", "font11", "dialog", "request", "note", "tag", "font1",
            "slider", "font2", "list", "font4" })
        {
            Assert.NotNull(set.Of(key));
        }
        Assert.Null(set.Of("no such font"));
    }

    /// <summary>
    /// The fit (hd-text.md 2.4): at the role's size while the line fits its room; too wide, the size shrinks down to 85 %, then the line is squeezed down to
    /// 90 %, then a centred line is cut a letter at a time; a left line is never cut (the clip holds it). The fitted line is never wider than its room unless
    /// both limits are reached.
    /// </summary>
    [Fact]
    public void TheFitShrinksThenSqueezesThenCuts()
    {
        var font = Blocks();
        var place = new UiPlacement(640, 480, 1, UiScaling.Sharp, []);
        var previous = (Shrink: 1f, Squeeze: 1f, Shown: int.MaxValue);
        var seen = new HashSet<string>();
        for (var room = 140; room >= 4; room -= 2)
        {
            var laid = TextLayout.Line(FontSet.Default, "caption", font, [("Zenmaster", (255, 255, 255))], new LineFit(320, 100, "Centre", room, (0, 100, 639, 115)), place, false)!;
            Assert.InRange(laid.Shrink, 0.85f, 1f);
            Assert.InRange(laid.Squeeze, 0.9f, 1f);
            Assert.True(laid.Squeeze == 1 || laid.Shrink == 0.85f, $"room {room}: squeezed before the size reached 85 %");
            Assert.True(laid.Shown.Length == 9 || laid.Squeeze == 0.9f, $"room {room}: cut before the squeeze reached 90 %");
            Assert.True(laid.Width <= laid.Room + 0.5f || laid.Shown.Length == 1, $"room {room}: {laid.Width} wider than {laid.Room}");
            Assert.True(laid.Shrink <= previous.Shrink && laid.Squeeze <= previous.Squeeze && laid.Shown.Length <= previous.Shown, $"room {room}: not monotonic");
            previous = (laid.Shrink, laid.Squeeze, laid.Shown.Length);
            seen.Add(laid.Shrink == 1 ? "whole" : laid.Squeeze == 1 ? "shrunk" : laid.Shown.Length == 9 ? "squeezed" : "cut");
            var left = TextLayout.Line(FontSet.Default, "caption", font, [("Zenmaster", (255, 255, 255))], new LineFit(10, 100, "Left", room, (10, 100, 10 + room, 115)), place, false)!;
            Assert.Equal("ZENMASTER", left.Shown);      // the blocks font has capitals in the lowercase places: drawn in capitals
        }
        Assert.True(seen.SetEquals(["whole", "shrunk", "squeezed", "cut"]), "steps seen: " + string.Join(", ", seen));
    }

    /// <summary>A run's pens rise with its glyphs, its colour parts follow one another, and its ink is drawn at the canvas's window pixels.</summary>
    [Fact]
    public void ARunsPartsFollowOneAnotherAndItsInkScalesWithTheWindow()
    {
        var place = new UiPlacement(1280, 960, 1, UiScaling.Sharp, []);
        var laid = TextLayout.Line(FontSet.Default, "dialog", Blocks(), [("NAME: ", (255, 0, 0)), ("SAYS HELLO", (255, 255, 255))],
            new LineFit(20, 100, "Left", 400, (20, 100, 420, 115)), place, false)!;
        Assert.Equal(2, laid.Runs.Count);
        Assert.Equal(("NAME: ", "SAYS HELLO"), (laid.Runs[0].Text, laid.Runs[1].Text));
        Assert.True(laid.Runs[1].Pens[0] > laid.Runs[0].Pens[^1], "the second part does not follow the first");
        Assert.All(laid.Runs, r => Assert.True(r.Pens.Zip(r.Pens.Skip(1)).All(p => p.Second > p.First), "the pens do not rise"));
        var once = GlyphAtlas.Shared.Ink(laid.Runs[1], 1)!.Value;
        var twice = GlyphAtlas.Shared.Ink(laid.Runs[1], 2)!.Value;
        Assert.InRange(twice.Right - twice.Left, (2 * (once.Right - once.Left)) - 3, (2 * (once.Right - once.Left)) + 3);
    }

    /// <summary>The setting's values name their modes (an unknown one HD); the original's look sets HD original, Enhanced gives the player's choice back.</summary>
    [Fact]
    public void TheSettingNamesItsModesAndTheLookSetsThem()
    {
        Assert.Equal([TextMode.Hd, TextMode.HdOriginal, TextMode.Original, TextMode.Hd], new[] { "hd", "hdOriginal", "original", "x" }.Select(InterfaceSkin.TextModeOf));
        var settings = new GameSettings();
        Assert.Equal("hd", settings.Display.Text);
        var original = InterfaceLooks.ToOriginal(settings with { Display = settings.Display with { Text = "original" } });
        Assert.Equal(("hdOriginal", InterfaceLooks.Original), (original.Display.Text, original.Display.InterfaceLook));
        Assert.Equal("original", InterfaceLooks.ToEnhanced(original).Display.Text);
        var raw = InterfaceLooks.Settle(original with { Display = original.Display with { Text = "original" } });
        Assert.Equal(InterfaceLooks.Custom, raw.Display.InterfaceLook);           // the raw pixels in the original's look: custom
        Assert.Equal("hd", (settings with { Display = settings.Display with { Text = "fancy" } }).Validated(out var problems).Display.Text);
        Assert.Single(problems);
    }

    /// <summary>
    /// The original fonts' looks as the samples measured them (hd-text.md 4.5): the caption and dialog fonts' baked drop shadows, the panel and names fonts'
    /// outlines, font 54's plate, font 49's outline plane (no plate), fonts 03 and 54's small capitals.
    /// </summary>
    [Fact]
    public void TheOriginalFontsLooksAreMeasured()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the fonts' looks need {why}");
            return;
        }
        var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false };
        FontLook Look(string key) => FontLook.Of(pictures.Font(key) ?? throw new InvalidOperationException(key));
        Assert.True(Look("caption").Shadow is { R: < 60, G: < 60, B: < 60 }, "caption: no dark drop shadow");
        Assert.True(Look("dialog").Shadow is not null, "dialog: no drop shadow");
        Assert.True(Look("panel").Outline is not null, "panel: no outline");
        Assert.True(Look("names").Outline is not null, "names: no outline");
        Assert.NotNull(Look("list").Plate);
        Assert.Null(Look("font4").Plate);
        Assert.True(Look("font1").SmallCaps && Look("list").SmallCaps, "fonts 03 and 54: no small capitals measured");
        foreach (var key in new[] { "caption", "panel", "dialog", "note", "list" })
        {
            Assert.InRange(Look(key).CapRows, 4, 14);
        }
    }

    /// <summary>
    /// No missing-glyph box (play test 1, 2026-12-06): every character code the game draws (0 to 127: the original fonts' arrows at 0x1E and 0x1F, the tag
    /// font's caret at 0x7F) is drawn from the face, or, where the face has no glyph of its own (a control code, the caret), from the original font in its slot.
    /// </summary>
    [Fact]
    public void EveryCharacterIsDrawnFromTheFaceOrTheOriginalFont()
    {
        var place = new UiPlacement(1280, 960, 1, UiScaling.Sharp, []);
        var face = FontSet.Default.Of("caption")!.Face;
        for (var c = 1; c < 128; c++)
        {
            var ch = (char)c;
            var laid = TextLayout.Line(FontSet.Default, "caption", Blocks(), [($"A{ch}B", (255, 255, 255))], new LineFit(20, 100, "Left", 400, (20, 100, 420, 115)), place, false)!;
            var drawn = string.Concat(laid.Runs.Select(r => r.Text));
            var symbol = laid.Symbols.Any(m => m.C == ch);
            Assert.True(symbol || (ch != '\u007f' && c >= 32 && (ch == ' ' || (face.Has(ch) && drawn.Contains(char.ToUpperInvariant(ch))))), $"0x{c:X2} is neither the face's glyph nor the original's");
            Assert.DoesNotContain('?', c == '?' ? "" : drawn);
        }
    }

    /// <summary>
    /// Typing (play test 1): the caret after the text is drawn (the original's glyph), and the text does not move as the caret blinks or a letter is added:
    /// a centred line is placed by its text alone, the caret trails it.
    /// </summary>
    [Fact]
    public void TheCaretShowsAndTheTextStaysStillWhileTyping()
    {
        var place = new UiPlacement(1920, 1080, 1, UiScaling.Sharp, []);
        LaidLine Typed(string text, int tail) => TextLayout.Line(FontSet.Default, "tag", Blocks(), [(text, (255, 255, 255))],
            new LineFit(320, 100, "Centre", 300, (170, 100, 470, 115)) { Tail = tail }, place, false)!;
        var withCaret = Typed("Nim\u007f", 1);
        var without = Typed("Nim", 0);
        Assert.Contains(withCaret.Symbols, m => m.C == '\u007f');
        Assert.Equal(without.Runs[0].Pens, withCaret.Runs[0].Pens);
        Assert.Equal(without.Runs[0].Baseline, withCaret.Runs[0].Baseline);
        var underscore = Typed("Nim_", 1);
        Assert.Equal(without.Runs[0].Pens[0], underscore.Runs[0].Pens[0]);
    }

    /// <summary>
    /// Our settings pages (play test 1, 2026-12-06: the keys page's 32 rows were 10 pixels apart in boxes 24 high): every element's box lies apart from the
    /// others', and at 1280 x 720, about 1441 x 1018, 1920 x 1080 and 2560 x 1440 each line's letters stay inside their box, in HD and the original's lettering.
    /// </summary>
    [Fact]
    public void TheSettingsRowsFitAtEverySize()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the settings' pictures need {why}");
            return;
        }
        var failures = new List<string>();
        foreach (var mode in new[] { TextMode.Hd, TextMode.Original })
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Written = [], TooltipDelayMs = 0, TextMode = mode,
            };
            foreach (var stop in ScreenTour.Menus(new GameSettings(), new MenuLayout()).Where(s => s.Name.StartsWith("settings-", StringComparison.Ordinal)))
            {
                var boxes = stop.Frame.ElementSpan.ToArray().Select(e => ((int)e.Left, (int)e.Top, (int)e.Right, (int)e.Bottom)).ToList();
                for (var a = 0; a < boxes.Count; a++)
                {
                    failures.AddRange(boxes.Skip(a + 1).Where(b => Overlap(boxes[a], b) >= 0).Select(b => $"{stop.Name}: boxes {boxes[a]} and {b} overlap"));
                }
                foreach (var (w, h) in new[] { (1280, 720), (1441, 1018), (1920, 1080), (2560, 1440) })
                {
                    var place = new UiPlacement(w, h, 1, UiScaling.Sharp, []);
                    painter.Written!.Clear();
                    painter.Screen(stop.Frame, new FramebufferCanvas(new Framebuffer(w, h)), 1, null, stop.Members, stop.Values);
                    foreach (var line in painter.Written.Where(l => !l.Outline && l.Text.Trim().Length > 0))
                    {
                        var ink = line.Runs.Count > 0
                            ? line.Runs.Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().ToList()
                            : [((int)line.Rect.X0, (int)line.Rect.Y0, (int)line.Rect.X1, (int)line.Rect.Y1)];
                        var (x0, y0, x1, y1) = place.ToCanvas(line.Box.Left, line.Box.Top, line.Box.Right + 1, line.Box.Bottom + 1);
                        if (ink.Count > 0 && (ink.Min(r => r.T) < y0 - 1 || ink.Max(r => r.B) > y1 + 1 || ink.Min(r => r.L) < x0 - 1 || ink.Max(r => r.R) > x1 + 1))
                        {
                            failures.Add($"{stop.Name} {w}x{h} {mode}: \"{line.Text}\" leaves its box ({ink.Min(r => r.L)},{ink.Min(r => r.T)} to {ink.Max(r => r.R)},{ink.Max(r => r.B)} in {x0},{y0} to {x1},{y1})");
                        }
                    }
                }
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", failures.Take(40)));
    }

    /// <summary>
    /// Every settings row's explanation (the line under the rows while the row is selected or hovered) stays inside the
    /// line's box at 1280 x 720, about 1441 x 1018, 1920 x 1080 and 2560 x 1440, in HD and the original's lettering.
    /// </summary>
    [Fact]
    public void EverySettingsExplanationFitsItsLine()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the settings' pictures need {why}");
            return;
        }
        var failures = new List<string>();
        var frames = new MenuFrames(new MenuScreens(new MenuLayout()));
        foreach (var mode in new[] { TextMode.Hd, TextMode.Original })
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Written = [], TooltipDelayMs = 0, TextMode = mode,
            };
            var menu = new SettingsMenu(new GameSettings());
            for (var page = 0; page < SettingRows.Pages.Count; page++)
            {
                menu.Do(MenuCommand.Tab, page);
                for (var r = 0; r < menu.Rows.Count; r++)
                {
                    menu.Do(MenuCommand.Row, r);
                    var frame = frames.Frame(menu);
                    foreach (var (w, h) in new[] { (1280, 720), (1441, 1018), (1920, 1080), (2560, 1440) })
                    {
                        var place = new UiPlacement(w, h, 1, UiScaling.Sharp, []);
                        painter.Written!.Clear();
                        painter.Screen(frame, new FramebufferCanvas(new Framebuffer(w, h)), 1, null, [], Runner.Walk.PanelValues.Empty);
                        var line = painter.Written.FirstOrDefault(l => !l.Outline && l.Text == menu.Rows[r].Help);
                        if (line is null)
                        {
                            failures.Add($"{SettingRows.Pages[page]} {menu.Rows[r].Label} {w}x{h} {mode}: the explanation is not written");
                            continue;
                        }
                        var ink = line.Runs.Count > 0
                            ? line.Runs.Select(run => GlyphAtlas.Shared.Ink(run, 1)).OfType<(int L, int T, int R, int B)>().ToList()
                            : [((int)line.Rect.X0, (int)line.Rect.Y0, (int)line.Rect.X1, (int)line.Rect.Y1)];
                        var (x0, y0, x1, y1) = place.ToCanvas(line.Box.Left, line.Box.Top, line.Box.Right + 1, line.Box.Bottom + 1);
                        if (ink.Count > 0 && (ink.Min(q => q.T) < y0 - 1 || ink.Max(q => q.B) > y1 + 1 || ink.Min(q => q.L) < x0 - 1 || ink.Max(q => q.R) > x1 + 1))
                        {
                            failures.Add($"{SettingRows.Pages[page]} {menu.Rows[r].Label} {w}x{h} {mode}: \"{line.Text}\" leaves its box");
                        }
                    }
                }
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", failures.Take(40)));
    }

    /// <summary>
    /// No empty tooltip (play test 2, 2026-12-06: the world's use and map balls showed blank boxes): over every element of every screen of the tour, at
    /// 1280 x 720 in HD and the original's lettering, a tooltip box that is drawn has text, and that text is written inside the box (in HD its letters' ink
    /// on the box's canvas pixels: the world's panels are placed apart from its view, and a box reaching from one into the other keeps its letters); the
    /// box stays inside the screen, and in HD the letters are at least the tag font's capitals plus one of its pixels high (settings1's play test).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryTooltipShowsItsText()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the tooltips' tour needs {why}");
            return;
        }
        var failures = new HashSet<string>();
        var tips = 0;
        var canvas = new FramebufferCanvas(new Framebuffer(1280, 720));
        var painters = new[] { TextMode.Hd, TextMode.Original }.Select(m => new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
        {
            Report = [], Written = [], TooltipDelayMs = 0, KeepsElements = true, TextMode = m,
        }).ToList();
        var tagFont = new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false }.Font("tag")!;
        void Paint(SkinPainter painter, TourStop stop, (float X, float Y)? pointer)
        {
            painter.Written!.Clear();
            painter.Report!.Clear();
            if (stop.World is { } overlay)
            {
                painter.World(overlay, canvas, 1, pointer);
            }
            else
            {
                painter.Screen(stop.Frame, canvas, 1, pointer, stop.Members, stop.Values);
            }
        }
        foreach (var stop in TourFixture.Stops(folders.Files, folders.Fixtures))
        {
            foreach (var painter in painters)
            {
                Paint(painter, stop, null);
                foreach (var e in painter.Report!.ToList().DistinctBy(e => (e.Left, e.Top, e.Right, e.Bottom)))
                {
                    var place = painter.Placement!;
                    Paint(painter, stop, place.ToCanvas((e.Left + e.Right) / 2f, (e.Top + e.Bottom) / 2f));
                    if (painter.TooltipShown is not { } tip)
                    {
                        continue;
                    }
                    tips++;
                    var at = $"{stop.Name} {painter.TextMode} {e.Screen} {e.Command} {e.Argument}";
                    var written = painter.Written!.Where(l => !l.Outline && l.Box.Left >= tip.Box.Left && l.Box.Right <= tip.Box.Right + 1
                        && l.Box.Top >= tip.Box.Top - 1 && l.Box.Bottom <= tip.Box.Bottom + 1).ToList();
                    if (tip.Text.Trim().Length == 0 || !written.Any(l => l.Shown.Trim().Length > 0 && (l.Runs.Count > 0 || painter.TextMode != TextMode.Hd)))
                    {
                        failures.Add($"{at}: a tooltip box \"{tip.Text}\" {tip.Box} with no text written in it");
                    }
                    var (x0, y0, x1, y1) = painter.Placement!.ToCanvas(tip.Box.Left, tip.Box.Top, tip.Box.Right + 1, tip.Box.Bottom + 1);
                    var ink = written.SelectMany(l => l.Runs).Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().ToList();
                    if (ink.Any(r => r.L < x0 - 2 || r.R > x1 + 2 || r.T < y0 - 2 || r.B > y1 + 2))
                    {
                        failures.Add($"{at}: the letters of \"{tip.Text}\" lie outside its box ({x0},{y0} to {x1},{y1})");
                    }
                    if (tip.Box.Left < 0 || tip.Box.Top < 0 || tip.Box.Right >= UiPlacement.ScreenWidth || tip.Box.Bottom >= UiPlacement.ScreenHeight)
                    {
                        failures.Add($"{at}: the tooltip box {tip.Box} leaves the screen");
                    }
                    // HD (play test 2026-12-06: "too small"): the capitals at least one of the original's pixels taller than the tag font's
                    var capitals = (FontLook.Of(tagFont).CapRows + 1) * painter.Placement!.Scale;
                    if (painter.TextMode == TextMode.Hd && ink.Count > 0 && tip.Text.Any(char.IsUpper) && ink.Max(r => r.B) - ink.Min(r => r.T) + 1 < capitals - 1)
                    {
                        failures.Add($"{at}: \"{tip.Text}\" is {ink.Max(r => r.B) - ink.Min(r => r.T) + 1} pixels high, under the {capitals} its capitals need");
                    }
                }
            }
        }
        Console.WriteLine($"tooltips over the tour: {tips}");
        Assert.True(tips > 50, $"only {tips} tooltips");
        Assert.True(failures.Count == 0, $"{failures.Count} failures:{Environment.NewLine}" + string.Join(Environment.NewLine, failures.Order(StringComparer.Ordinal).Take(40)));
    }

    /// <summary>
    /// Every screen of the tour at 1280 x 720, 1920 x 1080 and 2560 x 1440, in HD and the original's lettering (HD original at 1920 x 1080): the same lines
    /// written in every mode (HD's message windows: the same words, broken afresh), the same elements in the same places; in HD no run's ink leaves its clip
    /// (no letter cut), no squeeze below 90 %, no line cut that the original shows whole, and no letter of one element's text on a letter of another's
    /// where the original's lines did not overlap.
    /// The lines the original cuts and HD shows cut too are listed for review.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void HdTextStaysInItsBoxesAndKeepsTheLinesAndPlacesOnEveryScreen()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the HD text's tour needs {why}");
            return;
        }
        (int W, int H)[] sizes = [(1280, 720), (1920, 1080), (2560, 1440)];
        var painters = new[] { TextMode.Original, TextMode.Hd, TextMode.HdOriginal }.ToDictionary(m => m, m =>
            new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Report = [], Written = [], TooltipDelayMs = 0, KeepsElements = true, TextMode = m,
            });
        var canvases = sizes.ToDictionary(s => s, s => new FramebufferCanvas(new Framebuffer(s.W, s.H)));
        var failures = new List<string>();
        var review = new HashSet<string>();
        var (stops, lines, runs) = (0, 0, 0);
        foreach (var stop in TourFixture.Stops(folders.Files, folders.Fixtures))
        {
            stops++;
            foreach (var size in sizes)
            {
                var place = new UiPlacement(size.W, size.H, 1, UiScaling.Sharp, []);
                (float X, float Y)? pointer = stop.Pointer is { } p ? place.ToCanvas(p.X, p.Y) : null;
                var drawn = new Dictionary<TextMode, (List<WrittenLine> Lines, List<DrawnElement> Elements)>();
                foreach (var (mode, painter) in painters)
                {
                    if (mode == TextMode.HdOriginal && size.W != 1920)
                    {
                        continue;
                    }
                    painter.Written!.Clear();
                    painter.Report!.Clear();
                    if (stop.World is { } overlay)
                    {
                        painter.World(overlay, canvases[size], 1, pointer);
                    }
                    else
                    {
                        painter.Screen(stop.Frame, canvases[size], 1, pointer, stop.Members, stop.Values);
                    }
                    drawn[mode] = ([.. painter.Written], [.. painter.Report]);
                }
                var at = $"{stop.Name} {size.W}x{size.H}";
                var original = drawn[TextMode.Original];
                foreach (var (mode, got) in drawn.Where(d => d.Key != TextMode.Original))
                {
                    var (a, b) = (Keys(original.Lines), Keys(got.Lines));
                    if (!a.SequenceEqual(b) && (mode != TextMode.Hd || !SameWords(Words(original.Lines), Words(got.Lines))))
                    {
                        failures.Add($"{at} {mode}: other lines than the original's: {string.Join(" | ", b.Except(a).Take(3))} for {string.Join(" | ", a.Except(b).Take(3))}");
                    }
                    if (!Comparable(stop, original.Elements).SequenceEqual(Comparable(stop, got.Elements)))
                    {
                        failures.Add($"{at} {mode}: the elements differ from the original's");
                    }
                    if (mode != TextMode.Hd && got.Lines.Any(l => l.Runs.Count > 0))
                    {
                        failures.Add($"{at} {mode}: HD runs drawn");
                    }
                }
                var hd = drawn[TextMode.Hd].Lines;
                lines += hd.Count;
                runs += hd.Sum(l => l.Runs.Count);
                Check(at, hd, original.Lines, failures, review);
            }
        }
        Console.WriteLine($"HD text over the tour: {stops} stops, {lines} lines, {runs} runs; cut as the original cuts: {review.Count}");
        foreach (var line in review.Order(StringComparer.Ordinal))
        {
            Console.WriteLine("  review: " + line);
        }
        Assert.True(stops > 100, $"only {stops} stops");
        Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", failures.Take(60)));
    }

    // the elements as the modes must agree on them, a message window's lines (DialogMessages) left out: HD's fewer, longer lines may need fewer rows
    private static List<DrawnElement> Comparable(TourStop stop, List<DrawnElement> elements) =>
        [.. elements.Where(e => e.Kind != nameof(HostApi.ScreenElementKind.Text) || e.Command != stop.Values.Text(DialogMessages.Window))];

    // the lines as the modes must agree on them
    private static List<string> Keys(List<WrittenLine> lines) => [.. lines.Select(l => $"{l.Kind} {l.Box} {l.Outline} {l.Text}")];

    // the words the lines write, in order down each column of boxes (HD breaks the message windows' lines afresh at its own widths: the same words, other breaks)
    private static List<string> Words(List<WrittenLine> lines) => [.. lines.Where(l => !l.Outline).OrderBy(l => l.Box.Left).ThenBy(l => l.Box.Top).SelectMany(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))];

    // the same words, or (a message window showing its last lines: HD's fewer, longer lines reach further back) one list the other's end, or HD's the
    // original's with one run of words more (a message window's earlier messages, or the start of a message the original's window shows the end of)
    private static bool SameWords(List<string> original, List<string> hd)
    {
        if (original.SequenceEqual(hd))
        {
            return true;
        }
        var prefix = original.Zip(hd).TakeWhile(p => p.First == p.Second).Count();
        var suffix = Enumerable.Range(1, Math.Min(original.Count, hd.Count)).TakeWhile(k => original[^k] == hd[^k]).Count();
        if (hd.Count > original.Count && prefix + suffix >= original.Count)
        {
            return true;
        }
        var (shorter, longer) = original.Count <= hd.Count ? (original, hd) : (hd, original);
        var cut = Enumerable.Range(0, longer.Count - shorter.Count + 1).Any(at => longer.Skip(at).Take(shorter.Count).SequenceEqual(shorter));
        if (!cut)
        {
            Console.WriteLine("words: " + string.Join(" ", original) + "\n   hd: " + string.Join(" ", hd));
        }
        return cut;
    }

    // where the original's lettering of a box went: the union of its lines' places (HD may break a box's text into other lines)
    private static (int L, int T, int R, int B) OriginalInk(List<WrittenLine> original, (int L, int T, int R, int B) box)
    {
        var lines = original.Where(l => Near(l.Box, box)).ToList();
        return lines.Count == 0 ? (0, 0, -1, -1)
            : ((int)lines.Min(l => l.Rect.X0), (int)lines.Min(l => l.Rect.Y0), (int)lines.Max(l => l.Rect.X1), (int)lines.Max(l => l.Rect.Y1));
    }

    // one picture's HD lines: inside their clips, fitted within the limits, cut only where the original cuts, overlapping only where the original overlaps
    private static void Check(string at, List<WrittenLine> hd, List<WrittenLine> original, List<string> failures, HashSet<string> review)
    {
        var inks = new List<(int Index, (int L, int T, int R, int B) Ink)>();
        for (var i = 0; i < hd.Count; i++)
        {
            var line = hd[i];
            if (line.Runs.Count == 0)
            {
                continue;
            }
            Assert.InRange(line.Squeeze, 0.9f, 1f);
            Assert.InRange(line.Shrink, 0.85f, 1f);
            if (line.Shown.Length < line.Text.Length && !line.OriginalCuts && line.Kind == "text")
            {
                failures.Add($"{at}: \"{line.Text}\" cut to \"{line.Shown}\" where the original shows it whole");
            }
            else if (line.Shown.Length < line.Text.Length)
            {
                review.Add($"{at.Split(' ')[0]}: \"{line.Text}\" -> \"{line.Shown}\"");
            }
            var ink = line.Runs.Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().ToList();
            if (ink.Count == 0)
            {
                continue;
            }
            var whole = (ink.Min(r => r.L), ink.Min(r => r.T), ink.Max(r => r.R), ink.Max(r => r.B));
            var clip = line.Runs[0].Clip;
            if (whole.Item1 < clip.Left - 1 || whole.Item2 < clip.Top - 1 || whole.Item3 > clip.Right + 1 || whole.Item4 > clip.Bottom + 1)
            {
                failures.Add($"{at}: \"{line.Text}\" cut by its clip: ink {whole}, clip {clip}");
            }
            if (!line.Outline)
            {
                inks.Add((i, whole));
            }
        }
        for (var a = 0; a < inks.Count; a++)
        {
            for (var b = a + 1; b < inks.Count; b++)
            {
                var (la, lb) = (hd[inks[a].Index], hd[inks[b].Index]);
                if (Near(la.Box, lb.Box) || Overlap(inks[a].Ink, inks[b].Ink) < 1 || la.Kind == "label" || lb.Kind == "label")
                {
                    continue;                              // one element's lines (or its painter shadow), apart, or a tooltip (on its own fill, over the rest)
                }
                var (pa, pb) = (Pixels(la), Pixels(lb));
                var shared = pa.Count(pb.Contains);
                if (shared <= Math.Min(pa.Count, pb.Count) * 3 / 100)
                {
                    continue;                              // apart, or a tail touching (a Q's or a p's, at most 3 % of the smaller line's letters)
                }
                if (Overlap(OriginalInk(original, la.Box), OriginalInk(original, lb.Box)) < 1)
                {
                    failures.Add($"{at}: \"{la.Text}\" overlaps \"{lb.Text}\" ({shared} pixels, {inks[a].Ink} and {inks[b].Ink}); the original's do not");
                }
            }
        }
    }

    // a line's letters' window pixels (coverage over a third), without their shadow and outline (an edge may touch the next line's, as the original's)
    private static HashSet<(int, int)> Pixels(WrittenLine line)
    {
        var pixels = new HashSet<(int, int)>();
        foreach (var q in line.Runs.Where(r => r.Paint.Fill is not null)
            .SelectMany(r => GlyphAtlas.Shared.Quads(r with { Paint = r.Paint with { Outline = null, Shadow = null } }, 1)))
        {
            for (var y = 0; y < q.SH; y++)
            {
                for (var x = 0; x < q.SW; x++)
                {
                    if (q.Page.Image.Rgba[((((q.SY + y) * q.Page.Image.Width) + q.SX + x) * 4) + 3] > 85)
                    {
                        pixels.Add(((int)q.X0 + x, (int)q.Y0 + y));
                    }
                }
            }
        }
        return pixels;
    }

    // two boxes of one element (equal, or a painter's shadow copy a pixel down and right)
    private static bool Near((int L, int T, int R, int B) a, (int L, int T, int R, int B) b) =>
        Math.Abs(a.L - b.L) <= 1 && Math.Abs(a.T - b.T) <= 1 && Math.Abs(a.R - b.R) <= 1 && Math.Abs(a.B - b.B) <= 1;

    // the smaller of two rectangles' overlaps across and down (0 or less: apart)
    private static int Overlap((int L, int T, int R, int B) a, (int L, int T, int R, int B) b) =>
        Math.Min(Math.Min(a.R, b.R) - Math.Max(a.L, b.L), Math.Min(a.B, b.B) - Math.Max(a.T, b.T));

    // a bitmap font of white blocks: 128 glyphs 9 wide, 12 rows, the ink on rows 2 to 9 (capitals in the lowercase places), spacing 1
    private static FontImage Blocks()
    {
        const int GlyphWidth = 9, Height = 12, Count = 128;
        var stripWidth = Count * (GlyphWidth + 1);
        var rgba = new byte[stripWidth * Height * 4];
        for (var c = 0; c < Count; c++)
        {
            for (var y = 2; y <= 9; y++)
            {
                for (var x = 0; x < GlyphWidth; x++)
                {
                    var at = ((y * stripWidth) + (c * (GlyphWidth + 1)) + x) * 4;
                    (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 255, 255, 255);
                }
            }
        }
        return new FontImage(new TextureImage(stripWidth, Height, rgba), [.. Enumerable.Range(0, Count).Select(c => c * (GlyphWidth + 1))],
            [.. Enumerable.Repeat(GlyphWidth, Count)], Height, 1);
    }

    /// <summary>
    /// An ability's marks keep the original's gap to its number in HD (settings1's play test, mark 1: "the plus sign is too close to the number"): on
    /// creation's abilities with points spent, at 1920 x 1009, the number is centred where PCDrawAbil_ centres it and each "+" stands as far from the HD
    /// number's letters as the original's from the bitmap number's (their inks), less than one of the original's pixels more.
    /// </summary>
    [Fact]
    public void AnAbilitysMarksKeepTheOriginalsGapToItsNumber()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: creation's pictures need {why}");
            return;
        }
        var stop = ScreenTour.Creation(folders.Files).First(s => s.Name == "creation-abilities-spent");
        var gaps = new Dictionary<TextMode, List<(string Number, float Gap)>>();
        var scale = 0f;
        var look = FontLook.Of(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false }.Font("caption")!);
        foreach (var mode in new[] { TextMode.Original, TextMode.Hd })
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false }) { Written = [], TextMode = mode };
            painter.Screen(stop.Frame, new FramebufferCanvas(new Framebuffer(1920, 1009)), 1, null, stop.Members, stop.Values);
            var written = painter.Written!.Where(l => !l.Outline).ToList();
            scale = painter.Placement!.Scale;
            gaps[mode] = [];
            foreach (var plus in written.Where(l => l.Text == "+"))
            {
                var number = written.Single(l => l.Text.Length > 0 && l.Text.All(char.IsAsciiDigit) && l.Box.Top == plus.Box.Top + 1);
                Assert.Equal(238, (number.Box.Left + number.Box.Right + 1) / 2);       // PCDrawAbil_: the marker's column + 97
                // between the letters' ink: the bitmap glyphs' inked columns in their cells, the HD runs' ink
                var gap = mode == TextMode.Original
                    ? number.Rect.X0 + (look.Ink(number.Text[0])!.Value.First * scale) - (plus.Rect.X0 + ((look.Ink('+')!.Value.Last + 1) * scale))
                    : number.Runs.Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().Min(r => r.L)
                      - plus.Runs.Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().Max(r => r.R) - 1;
                gaps[mode].Add((number.Text, gap));
            }
        }
        Assert.NotEmpty(gaps[TextMode.Hd]);
        Assert.Equal(gaps[TextMode.Original].Select(g => g.Number), gaps[TextMode.Hd].Select(g => g.Number));
        foreach (var ((number, original), (_, hd)) in gaps[TextMode.Original].Zip(gaps[TextMode.Hd]))
        {
            Console.WriteLine($"+{number}: the original's gap {original}, HD's {hd} canvas pixels (scale {scale})");
            Assert.InRange(hd, original - 1, original + scale + 2);       // at least the original's, less than one of its pixels more (a pixel's rounding)
        }
    }
}

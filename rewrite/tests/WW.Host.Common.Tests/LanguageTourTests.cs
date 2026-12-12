using System.Globalization;
using WW.Host.Common.Languages;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Localization;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The language packs over the player's game: the pseudo-language's pack, made from the game's own English, drawn over a
/// played talk changes the lines drawn and nothing else (each frame's hash and the save at the end the same as the English run's); the tour's screens
/// drawn in it, with the English lines no key reached listed; the boxes the program ships measured on the tour (written only when asked:
/// <c>WW_WRITE_TEXT_BOXES=1</c>) and holding no game text.
/// </summary>
// new: no original counterpart
[Collection("tours")]
public sealed class LanguageTourTests
{
    private const uint TurnMs = 45;

    // the pseudo-language's pack of the game's English, written to a folder of its own and read as the program reads a pack
    private static LanguageOverlay Pseudo(DirectoryGameFiles files, string folder)
    {
        Assert.Equal(Packs.PackCheck.Clean, LanguageTools.Template(folder, files, pseudo: true, TextWriter.Null));
        var pack = Packs.Pack.Read(folder, ProductVersion.Text);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        var problems = new List<string>();
        var overlay = LanguageOverlay.Load(pack, files, problems.Add);
        Assert.NotNull(overlay);
        Assert.Empty(problems);
        Assert.True(overlay.NeedsHd);                       // its accented letters are not the game's fonts'
        return overlay;
    }

    private static string SourceFolder([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetDirectoryName(here)!;

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "ww-qps-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ThePseudoLanguageChangesTheDrawingAndNothingElse()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the pseudo-language's replay needs {why}");
            return;
        }
        var folder = TempFolder();
        try
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Written = [], TooltipDelayMs = 0, Language = Pseudo(folders.Files, folder),
            };
            var plain = Played(folders, null);
            var drawn = Played(folders, painter);
            Assert.Equal(plain.Hashes, drawn.Hashes);
            Assert.Equal(plain.Save, drawn.Save);
            // her lines were drawn in the pack's words: marked, accented
            Assert.Contains(painter.Written!, l => l.Kind == "dialog" && l.Text.Contains(PseudoLocale.Open, StringComparison.Ordinal) && l.Text.Any(c => c > '~'));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // the talk of the screen tour (her greeting, the Trade keyword said, her answer and the trade's parchment), drawn each frame by the painter when given:
    // each frame's hash and the save at the end
    private static (List<ulong> Hashes, byte[] Save) Played((DirectoryGameFiles Files, string Fixtures) folders, SkinPainter? painter)
    {
        var save = File.ReadAllBytes(Path.Combine(folders.Fixtures, "save100-game00.sav"));
        var game = new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(save, folders.Files), [94208f, 6152.5f, 11088f, 1f]));
        (uint Frame, short X, short Y, PointerButtons Buttons, string Typed)[] clicks =
            [(250, 50, 267, PointerButtons.LeftPressed | PointerButtons.LeftHeld, ""), (260, 40, 371, PointerButtons.LeftPressed | PointerButtons.LeftHeld, ""),
                (266, 300, 200, PointerButtons.None, "\r")];
        var canvas = new FramebufferCanvas(new Framebuffer(640, 480));
        var hashes = new List<ulong>();
        (short X, short Y) pointer = (320, 200);
        for (uint frame = 0; frame < 520; frame++)
        {
            var (buttons, typed) = (PointerButtons.None, "");
            foreach (var click in clicks.Where(c => c.Frame == frame))
            {
                (pointer, buttons, typed) = ((click.X, click.Y), click.Buttons, click.Typed);
            }
            var output = game.Frame(new FrameInput(frame, TurnMs, 0, pointer.X, pointer.Y, ScenePick.None) { Pointer = buttons, Typed = TypedKeys.Of(typed) });
            hashes.Add(FrameHasher.Hash(output));
            if (painter is null)
            {
                continue;
            }
            if (output.Screen.Kind == ScreenKind.None)
            {
                painter.World(game.LastOverlay, canvas, 1, (pointer.X, pointer.Y));
            }
            else
            {
                painter.Screen(output.Screen, canvas, 1, (pointer.X, pointer.Y), ScreenValues.Panels(game), ScreenValues.Of(game));
            }
        }
        return (hashes, game.SaveFileNow("language", "2026-12-10"));
    }

    [Fact]
    public void TheToursScreensAreDrawnInThePseudoLanguage()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the pseudo-language's tour needs {why}");
            return;
        }
        var folder = TempFolder();
        try
        {
            var language = Pseudo(folders.Files, folder);
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Written = [], TooltipDelayMs = 0, Language = language,
            };
            var canvas = new FramebufferCanvas(new Framebuffer(1280, 720));
            var (lines, translated) = (0, 0);
            // our own words by key in the pack's, as the host gives them (MenuHost: the pack's words over the English, each said)
            var ours = MenuTexts.English.Over(language.OwnWords, language.Said);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var (hovered, blind) = (new HashSet<string>(StringComparer.Ordinal), new List<string>());
            foreach (var stop in TourFixture.Stops(folders.Files, folders.Fixtures, ours, painter.Lines, painter.BookTextWidth))
            {
                painter.Written!.Clear();
                Paint(painter, stop, canvas);
                var shown = painter.Written.Where(l => !l.Outline && l.Text.Any(char.IsLetter)).ToList();
                if (Hovered(stop) is { } hover)
                {
                    // what the element under the pointer shows is drawn, in the pack's words: its info bar line and its help's first line
                    string Words(string english) => (language.Overlay.Try(english) ?? english).Trim(' ');
                    var help = hover.Help.Length == 0 ? "" : Words(hover.Help).Split('~')[0];
                    if (!shown.Any(l => l.Text.Trim(' ') == Words(hover.Line)) || (help.Length > 0 && !shown.Any(l => l.Kind == "window" && help.StartsWith(l.Text.Trim(' '), StringComparison.Ordinal))))
                    {
                        blind.Add($"{stop.Name}: \"{hover.Line}\" / \"{hover.Help}\"");
                    }
                    hovered.Add(stop.Name + (help.Length > 0 ? " (help)" : ""));
                }
                lines += shown.Count;
                translated += shown.Count(l => l.Text.Any(c => c > '~'));
                names.UnionWith(stop.Members.Concat(stop.World?.Members ?? []).Select(m => m.Name));
                if (stop.Name == "sheet-journal-entry")
                {
                    // the entry's page: laid out by its paragraphs translated whole, broken into the page's rows (each line the pack's)
                    var page = shown.Where(l => l.Box.Left == JournalPageLeft && l.Box.Top >= WW.Core.Screens.JournalBook.TextTop).ToList();
                    Assert.NotEmpty(page);
                    Assert.All(page, l => Assert.Contains(l.Text, c => c > '~'));
                }
            }
            // our own menus' words are not the game's (stage 2 keys them); the game's lines are the pack's
            Console.WriteLine($"pseudo-language tour: {translated} of {lines} lines drawn in the pack's words; not reached: "
                + string.Join(" | ", language.Overlay.Unrecognised.Take(60)));
            // the run's log of what still showed English (the untranslated log a player's run writes), when asked: WW_TOUR_UNTRANSLATED=FILE
            if (Environment.GetEnvironmentVariable("WW_TOUR_UNTRANSLATED") is { Length: > 0 } log)
            {
                File.WriteAllText(log, language.Untranslated() ?? "");
            }
            Assert.True(translated > lines / 3, $"only {translated} of {lines} lines were drawn in the pack's words");
            // the hover's texts are drawn where the pointer rests: one stop of each of creation's pickers at least, the help of those that have one
            Assert.Empty(blind);
            Assert.Superset(HoverStops, hovered);
            // a guildmaster's "NAME: line" is reached by its two sides, a shop strip's lower-cased name by its key: neither is counted as no key's
            Assert.DoesNotContain(language.Overlay.Unrecognised, t => t.StartsWith("Gareth: ", StringComparison.Ordinal) || t == "katana");
            // what the log lists as no key's is the player's own: the members' names (the joined lines, the journal and the typed words are reached or kept)
            var written = (language.Untranslated() ?? "").ReplaceLineEndings().Split(Environment.NewLine).ToList();
            var unreached = written.SkipWhile(l => !l.StartsWith("# Texts no key reached", StringComparison.Ordinal)).Skip(1).TakeWhile(l => !l.StartsWith('#'));
            Assert.All(unreached, t => Assert.Contains(t.TrimEnd(':'), names));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ThePseudoLanguagesJournalGetsMorePagesAndNothingIsCut()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the pseudo-language's journal needs {why}");
            return;
        }
        var folder = TempFolder();
        try
        {
            var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false })
            {
                TooltipDelayMs = 0, Language = Pseudo(folders.Files, folder),
            };
            var words = new GivenWords(painter);
            var english = JournalPages(folders, null);
            var pseudo = JournalPages(folders, words.Lines);
            Console.WriteLine($"the tour's journal entry: {english.Count} pages in English, {pseudo.Count} in the pseudo-language");
            // about a third longer: more pages than the English's (the tour's entry has two or more)
            Assert.True(english.Count >= 2, $"{english.Count} English pages");
            Assert.True(pseudo.Count > english.Count, $"{pseudo.Count} pages in the pseudo-language, {english.Count} in English");
            Assert.All(pseudo.SelectMany(p => p), l => Assert.Contains(l, c => c > '~'));
            // every line the pack's words gave is on a page, and the last page ends with the entry's last paragraph (the English's last line ends it)
            var drawn = pseudo.SelectMany(p => p).ToHashSet();
            Assert.All(words.Given.SelectMany(g => g.Lines), l => Assert.Contains(l, drawn));
            Assert.EndsWith(english[^1][^1].TrimEnd(), words.Given[^1].English.TrimEnd(), StringComparison.Ordinal);
            Assert.Equal(words.Given[^1].Lines[^1], pseudo[^1][^1]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // the pack's words of the painter, each paragraph it was given and the lines it gave noted
    private sealed class GivenWords(SkinPainter painter)
    {
        public List<(string English, IReadOnlyList<string> Lines)> Given { get; } = [];

        public IReadOnlyList<string> Lines(string english, bool heading, int width)
        {
            var lines = painter.Lines(english, heading, width);
            Given.Add((english, lines));
            return lines;
        }
    }

    // the tour's journal entry (the first member's sheet, the journal's tab, the quests, Gareth) turned page by page to its last: each page's lines, laid
    // out in the words given (none: the English)
    private static List<List<string>> JournalPages((DirectoryGameFiles Files, string Fixtures) folders, Func<string, bool, int, IReadOnlyList<string>>? words)
    {
        const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
        var save = File.ReadAllBytes(Path.Combine(folders.Fixtures, "save100-game00.sav"));
        var game = new WalkGame(LevelLoader.LoadSave(save, folders.Files)) { JournalWords = words };
        var clicks = new Dictionary<uint, (short X, short Y, PointerButtons Buttons)>
        {
            [3] = (590, 45, PointerButtons.RightPressed | PointerButtons.RightHeld), [9] = (258, 102, Left), [14] = (450, 215, Left), [18] = (450, 215, Left),
        };
        var pages = new List<List<string>>();
        var number = "";
        for (uint frame = 0; frame < 22 + (4 * 80); frame++)
        {
            var (x, y, buttons) = clicks.TryGetValue(frame, out var c) ? c : frame >= 22 && frame % 4 == 2 ? ((short)378, (short)209, Left) : ((short)450, (short)420, PointerButtons.None);
            game.Frame(new FrameInput(frame, TurnMs, 0, x, y, ScenePick.None) { Pointer = buttons });
            if (frame >= 21 && frame % 4 == 1)
            {
                var texts = ScreenValues.Of(game).Texts;
                if (texts.GetValueOrDefault("journal.page", "") == number)
                {
                    break;      // the arrow turned no further: the last page
                }
                number = texts.GetValueOrDefault("journal.page", "");
                pages.Add([.. texts.Where(t => t.Key.StartsWith("journal.text.", StringComparison.Ordinal) || t.Key.StartsWith("journal.head.", StringComparison.Ordinal))
                    .OrderBy(t => int.Parse(t.Key[(t.Key.LastIndexOf('.') + 1)..], System.Globalization.CultureInfo.InvariantCulture)).Select(t => t.Value)]);
            }
        }
        return pages;
    }

    // the journal page's lines' left (the skin's journal.text.N boxes)
    private const int JournalPageLeft = 131;

    // the stops whose pointer rests on an element with a line of its own (and its help): each of creation's pickers, the others the tour points at
    private static readonly HashSet<string> HoverStops = new(StringComparer.Ordinal)
    {
        "creation-race-human (help)", "creation-sex-male (help)", "creation-likeness-first", "creation-role-warrior (help)", "creation-abilities-will (help)",
        "creation-skills-first (help)", "creation-spells-school", "creation-spells-page",
    };

    // the info bar's line and the help (empty without one) of the element of a 2D stop the pointer rests on, as the painter picks them (SkinHover's
    // Pointed: the last element holding the point with a value of its own, else the screen's line); null for a world stop or one without a pointer
    private static (string Line, string Help)? Hovered(TourStop stop)
    {
        if (stop.World is not null || stop.Pointer is not { } at)
        {
            return null;
        }
        var elements = stop.Frame.ElementSpan.ToArray().Where(e => at.X >= e.Left && at.X <= e.Right && at.Y >= e.Top && at.Y <= e.Bottom)
            .Select(e => $"{ScreenCommandNames.Of(stop.Frame.Kind, e.Command)}@{e.Left.ToString(CultureInfo.InvariantCulture)},{e.Top.ToString(CultureInfo.InvariantCulture)}").Reverse().ToList();
        string Of(string suffix, string fallback) =>
            elements.Select(k => stop.Values.Text(k + suffix)).FirstOrDefault(t => t.Length > 0) ?? stop.Values.Text(fallback);
        var line = Of(".hover", "infobar");
        return line.Length == 0 ? null : (line, Of(".help", "help"));
    }

    // a stop painted with the pointer where it rests, so what shows only on hover is drawn (the info bar's line, the text window's help, the tooltip, the
    // target's name). The painter takes the pointer in canvas pixels: a stop with one is painted first without it, for the placement the painter chose
    // for its screen on this canvas (its regions, its width), its lines dropped (kept when asked: the boxes' measure takes the screen's own lines too),
    // then again with the stop's point mapped onto the canvas by it
    private static void Paint(SkinPainter painter, TourStop stop, FramebufferCanvas canvas, bool keepUnpointed = false)
    {
        void With((float X, float Y)? pointer)
        {
            if (stop.World is { } overlay)
            {
                painter.World(overlay, canvas, 1, pointer);
            }
            else
            {
                painter.Screen(stop.Frame, canvas, 1, pointer, stop.Members, stop.Values);
            }
        }
        With(null);
        if (stop.Pointer is { } at)
        {
            if (!keepUnpointed)
            {
                painter.Written?.Clear();
            }
            With(painter.Placement!.ToCanvas(at.X, at.Y));
        }
    }

    [Fact]
    public void TheShippedBoxesHoldNoGameText()
    {
        var boxes = LanguageTools.Boxes();
        if (boxes.Count == 0)
        {
            TestSettings.NotRun("NOT RUN: no boxes shipped (WW_WRITE_TEXT_BOXES=1 writes them from the tour)");
            return;
        }
        Assert.All(boxes.Values, b =>
        {
            Assert.Null(b.Arguments);
            Assert.Matches("^[a-z]+:[0-9A-Za-z./:*-]+$", b.Key);
            Assert.True(b.Room > 0 && b.English >= 0, b.Key);
        });
    }

    [Fact]
    public void TheBoxesAreMeasuredOnTheTour()
    {
        // a writer, not a check: it runs only when asked (the shipped boxes are checked by the tests above)
        if (Environment.GetEnvironmentVariable("WW_WRITE_TEXT_BOXES") != "1")
        {
            return;
        }
        if (TourFixture.Folders(out _) is not { } folders)
        {
            TestSettings.NotRun("NOT RUN: WW_WRITE_TEXT_BOXES=1 needs the tour's fixtures to write the shipped boxes");
            return;
        }
        var overlay = new TextOverlay(LanguageTools.English(folders.Files), LanguagePack.Load("en", "English", []).Localizer, "en");
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false }) { Written = [], TooltipDelayMs = 0 };
        var canvas = new FramebufferCanvas(new Framebuffer(640, 480));
        var boxes = new List<TextBox>();
        foreach (var stop in TourFixture.Stops(folders.Files, folders.Fixtures))
        {
            painter.Written!.Clear();
            Paint(painter, stop, canvas, keepUnpointed: true);
            foreach (var line in painter.Written.Where(l => !l.Outline && l.Font.Length > 0))
            {
                if (overlay.Recognise(line.Text) is { Segment: -1 } known)
                {
                    var windowed = line.Kind is "dialog" or "window";
                    // the options book's lists and our page's rows widen for a pack's words: their room the widest the page can give them
                    var room = (stop.Game is OptionsScreen book && book.LargestBox(line.Text) is { } largest ? largest : line.Box.Right - line.Box.Left) + 1;
                    boxes.Add(new TextBox(known.Key, (int)MathF.Ceiling(line.Rect.X1 - line.Rect.X0), room, windowed, line.Font, null)
                    {
                        Screens = [stop.Name],
                    });
                }
            }
        }
        var path = Path.Combine(SourceFolder(), "..", "..", "src", "WW.Host.Common", "Languages", "text-boxes.json");
        TextBoxes.Write(path, TextBoxes.Strip(TextBoxes.Merge(boxes)));
        Console.WriteLine($"{boxes.Count} lines measured, {TextBoxes.Read(path).Count} boxes written to {path}");
    }
}

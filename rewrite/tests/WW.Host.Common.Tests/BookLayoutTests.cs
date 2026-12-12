using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The options book's page of ours laid out for the shown language (rewrite/packaging/the project's design notes): with a pack, each value box
/// as wide as its widest choice as drawn and each label given its room within the page's columns, the original pages' drop lists widened as far as their
/// rows have room; in English the original-style places as before.
/// </summary>
// new: no original counterpart; a check of the drawing
[Collection("tours")]
public sealed class BookLayoutTests
{
    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "ww-book-" + Guid.NewGuid().ToString("N"));

    // the pseudo-language's pack of the game's English, written to a folder and read as the program reads a pack
    private static LanguageOverlay Pseudo(DirectoryGameFiles files, string folder)
    {
        Assert.Equal(PackCheck.Clean, LanguageTools.Template(folder, files, pseudo: true, TextWriter.Null));
        var overlay = LanguageOverlay.Load(Pack.Read(folder, ProductVersion.Text), files, _ => { });
        Assert.NotNull(overlay);
        return overlay;
    }

    // a painter of the classic skin over the game's files, in a lettering, with a pack or none
    private static SkinPainter Painter(DirectoryGameFiles files, TextMode mode, LanguageOverlay? language) =>
        new(new SkinPictures(Skin.Classic, new InterfaceAssets(files) { AddedGlyphs = language?.Glyphs }) { Report = false })
        {
            TextMode = mode, Language = language, Written = [], TooltipDelayMs = 0,
        };

    // the options book's stops in the pack's words (our own words as the host gives them), laid out by the painter's measure when there is a pack
    private static IEnumerable<TourStop> BookStops(DirectoryGameFiles files, SkinPainter painter, LanguageOverlay? language) =>
        ScreenTour.Options(files, language is null ? null : MenuTexts.English.Over(language.OwnWords, language.Said),
            language is null ? null : painter.BookTextWidth);

    // the text elements' kinds (OptionsText): a drop list's box, a label
    private const int DropBox = 1, Label = 3;

    // the page of ours' elements with their texts (read while the frame is the book's latest)
    private static List<(ScreenElementKind Kind, int Argument, int Left, int Right, int Top, int Bottom, string Text)> Elements(IEnumerable<TourStop> stops)
    {
        var frame = stops.First(s => s.Name == "options-ours").Frame;
        var found = new List<(ScreenElementKind, int, int, int, int, int, string)>();
        foreach (var e in frame.ElementSpan)
        {
            found.Add((e.Kind, e.Argument, e.Left, e.Right, e.Top, e.Bottom, frame.TextOf(e).ToString()));
        }
        return found;
    }

    [Fact]
    public void ThePseudoLanguagesPageOfOursGivesEachTextItsRoomAndTheEnglishKeepsItsPlaces()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the options book's page in the pseudo-language needs {why}");
            return;
        }
        var folder = TempFolder();
        try
        {
            var language = Pseudo(folders.Files, folder);
            var painter = Painter(folders.Files, TextMode.Original, language);
            var ours = Elements(BookStops(folders.Files, painter, language));
            var texts = ours.Where(e => e.Kind == ScreenElementKind.Text && e.Text.Length > 0).ToArray();
            var (boxes, labels) = (texts.Where(e => e.Argument == DropBox).ToArray(), texts.Where(e => e.Argument == Label).ToArray());
            Assert.Equal(14, boxes.Length);
            Assert.Equal(14, labels.Length);
            // every value as drawn within its box's room (its text 4 pixels in from each side), every label within its room: nothing is narrowed
            Assert.All(boxes, b => Assert.True(painter.BookTextWidth(b.Text) <= b.Right - b.Left - 8, $"{b.Text}: {painter.BookTextWidth(b.Text)} in {b.Right - b.Left - 8}"));
            Assert.All(labels, l => Assert.True(painter.BookTextWidth(l.Text) <= l.Right - l.Left, $"{l.Text}: {painter.BookTextWidth(l.Text)} in {l.Right - l.Left}"));
            // within the page, the arrows before its end
            Assert.All(ours.Where(e => e.Kind == ScreenElementKind.Button && e.Left >= 100 && e.Top >= 150 && e.Bottom <= 340), e => Assert.True(e.Right <= 532, $"{e.Left}..{e.Right}"));
            // the original's graphics and game pages: each list's value within its box, or the box as wide as its row has room
            foreach (var stop in BookStops(folders.Files, painter, language).Where(s => s.Name is "options-graphics" or "options-game"))
            {
                var elements = stop.Frame.ElementSpan.ToArray();
                foreach (var arrow in elements.Where(e => e.Kind == ScreenElementKind.Button && ScreenCommandNames.Of(ScreenKind.Options, e.Command) == "DropArrow"))
                {
                    var box = elements.First(e => e.Kind == ScreenElementKind.Text && e.Argument == DropBox && e.Right == arrow.Left && e.Top == arrow.Top);
                    var text = stop.Frame.TextOf(box).ToString();
                    Assert.True(painter.BookTextWidth(text) <= box.Right - box.Left - 8 || arrow.Right == Core.Screens.ClassicOptionsBook.DropListEnds[arrow.Argument] - 6,
                        $"{stop.Name} list {arrow.Argument}: {text} {painter.BookTextWidth(text)} in {box.Right - box.Left - 8}");
                }
            }
            // the English page: the original-style places whatever the painter (no measure given)
            var english = Elements(ScreenTour.Options(folders.Files));
            Assert.Equal([108, 330], english.Where(e => e.Kind == ScreenElementKind.Text && e.Argument == Label).Select(e => e.Left).Distinct().Order());
            Assert.Equal([186, 408], english.Where(e => e.Kind == ScreenElementKind.Text && e.Argument == DropBox).Select(e => e.Left).Distinct().Order());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The options book's pages drawn for judging (English, the pseudo-language, the pack at <c>WW_FIT_PACK</c>) when asked: <c>WW_BOOK_RENDERS=DIR</c>.</summary>
    [Fact]
    public void TheBooksPagesAreDrawnForJudgingWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WW_BOOK_RENDERS") is not { Length: > 0 } renders || TourFixture.Folders(out _) is not { } folders)
        {
            return;
        }
        Directory.CreateDirectory(renders);
        var folder = TempFolder();
        try
        {
            var languages = new List<(string Name, LanguageOverlay? Overlay)> { ("en", null), ("pseudo", Pseudo(folders.Files, folder)) };
            if (Environment.GetEnvironmentVariable("WW_FIT_PACK") is { Length: > 0 } packFolder)
            {
                languages.Add(("pack", LanguageOverlay.Load(Pack.Read(packFolder, ProductVersion.Text), folders.Files, _ => { })));
            }
            foreach (var (name, overlay) in languages)
            {
                foreach (var mode in new[] { TextMode.Original, TextMode.Hd })
                {
                    var painter = Painter(folders.Files, mode, overlay);
                    foreach (var stop in BookStops(folders.Files, painter, overlay).Where(s => s.Name is "options-ours" or "options-graphics" or "options-game"))
                    {
                        var picture = new Framebuffer(1280, 960);
                        painter.Screen(stop.Frame, new FramebufferCanvas(picture), 1, null, stop.Members, stop.Values);
                        File.WriteAllBytes(Path.Combine(renders, $"{name}-{stop.Name}-{mode}.png"), PngWriter.Encode(1280, 960, picture.Rgba));
                    }
                }
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}

using WW.Runner.Menus;
using static WW.Launcher.LauncherScreen;

namespace WW.Launcher.Tests;

// new: v14e (GitHub issue #1, a Russian pack's launcher): the rows scroll instead of squeezing, the display face's small capitals in every script, the buttons'
// room for a pack's longer words
public sealed class LauncherRowsAndLettersTests
{
    private const uint Gold = 0xE3B64F;

    // the launcher drawn in a pack's words over the English (the pack "xx")
    private static (LauncherScreen Screen, Canvas Canvas) Drawn(string language, IReadOnlyDictionary<string, string>? words = null, int width = 1280, int height = 720)
    {
        var texts = MenuTexts.English.Over(words ?? new Dictionary<string, string>());
        var context = Machines.Context(Machines.WithGame() with { Packs = new PackSettings { Language = language } }) with
        {
            Languages = [("xx", "Test")],
            TextsIn = id => id == "xx" ? texts : MenuTexts.English,
        };
        var screen = new LauncherScreen(new LauncherModel(context), context, new ScriptedSurface(width, height));
        var canvas = new Canvas(width, height);
        screen.Render(canvas);
        return (screen, canvas);
    }

    /// <summary>
    /// The Display page has more rows than its room holds (twelve and the Advanced heading): it shows as many as fit, each at least as high as the label face's
    /// line (the tallest accented capital to the deepest descender), and scrolls. Down through every row keeps the row in focus shown, Up brings the first row
    /// back, the wheel scrolls a row a step (the focus stays on a row shown), a hidden row cannot be clicked, and a gold scroll mark stands beside the rows.
    /// The Files page fits and does not scroll.
    /// </summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(960, 540)]
    [InlineData(1920, 1080)]
    [InlineData(1024, 768)]
    public void APageWithMoreRowsThanFitScrollsAndKeepsTheSelectionInView(int width, int height)
    {
        var context = Machines.Context(Machines.WithGame()) with { Languages = [("xx", "Test")] };     // the Language row too: 12 rows and the heading
        var screen = new LauncherScreen(new LauncherModel(context), context, new ScriptedSurface(width, height));
        var canvas = new Canvas(width, height);
        void Send(LauncherInput input)
        {
            screen.Handle(input);
            screen.Render(canvas);
        }
        screen.Render(canvas);
        Assert.False(screen.Scrolls, "the Files page scrolls");
        Send(new KeyPressed(LauncherKey.Tab));
        Assert.Equal("Display", screen.Page);
        Assert.True(screen.Scrolls, "the Display page does not scroll");
        Assert.InRange(screen.ShownRows.Count, 2, screen.RowCount - 1);
        var scale = Math.Min(width / (double)DesignWidth, height / (double)DesignHeight);
        var line = new TextFace(Assets.Strong, (float)Math.Max(6, Math.Round(25 * scale)), null).LineHeight;
        foreach (var i in screen.ShownRows)
        {
            Assert.True(screen.Area(Kind.Row, i).Height >= line, $"row {i}: {screen.Area(Kind.Row, i).Height} high, its letters need {line}");
        }
        if (width == DesignWidth && height == DesignHeight)
        {
            Assert.Equal(Gold, canvas.Pixels[(240 * width) + 1197] & 0xFFFFFF);               // the scroll mark's lit part at the top
        }
        for (var i = 0; i < screen.RowCount; i++)
        {
            Assert.Equal((Kind.Row, i), screen.Focus);
            Assert.Contains(i, screen.ShownRows);
            Send(new KeyPressed(LauncherKey.Down));
        }
        Assert.Equal(Kind.Play, screen.Focus.Kind);
        Assert.True(screen.ScrollTop > 0);
        Assert.Contains(screen.RowCount - 1, screen.ShownRows);
        if (width == DesignWidth && height == DesignHeight)
        {
            Assert.NotEqual(Gold, canvas.Pixels[(240 * width) + 1197] & 0xFFFFFF);            // the lit part went down with the rows
        }
        for (var i = 0; i < screen.RowCount; i++)
        {
            Send(new KeyPressed(LauncherKey.Up));
            Assert.Contains(screen.Focus.Index, screen.ShownRows);
        }
        Assert.Equal((Kind.Row, 0), screen.Focus);
        Assert.Equal(0, screen.ScrollTop);
        // the wheel: towards the player shows later rows, the focus leaving the top for the first row shown; away goes back, never above the first
        Send(new WheelTurned(-1));
        Assert.Equal(1, screen.ScrollTop);
        Assert.Contains(screen.Focus.Index, screen.ShownRows);
        Assert.Empty(screen.Areas(Kind.Row, 0, Part.Body));                                          // a hidden row is not drawn and cannot be clicked
        Send(new WheelTurned(5));
        Assert.Equal(0, screen.ScrollTop);
        Send(new WheelTurned(-99));
        Assert.Contains(screen.RowCount - 1, screen.ShownRows);
    }

    /// <summary>
    /// The tabs, the headings and the Play button are drawn in the display face (Cinzel: capitals and small capitals), which has no Cyrillic: a Cyrillic tab
    /// label is drawn in small capitals as the English is, made of EB Garamond Bold's capitals (a capital as tall as Cinzel's capitals, a small letter as
    /// tall as its small capitals, on the same baseline), not in the plain text face's lowercase.
    /// </summary>
    [Fact]
    public void ACyrillicTabLabelIsDrawnInSmallCapitals()
    {
        var face = new TextFace(Assets.Display, 60, new TextFace(Assets.Text, 60, null));
        (int Top, int Bottom) Ink(string text)
        {
            var canvas = new Canvas(200, 120);
            face.Draw(canvas, text, 20, 10, 0xFFFFFF);
            var rows = Enumerable.Range(0, 120).Where(y => Enumerable.Range(0, 200).Any(x => (canvas.Pixels[(y * 200) + x] & 0xFFFFFF) != 0)).ToList();
            return (rows[0], rows[^1]);
        }
        Assert.False(Assets.Display.Has('а'), "Cinzel has Cyrillic now: the test means nothing");
        var (capital, small, latinCapital, latinSmall) = (Ink("А"), Ink("а"), Ink("A"), Ink("x"));     // А а A x
        Assert.InRange(capital.Top - latinCapital.Top, -1, 1);
        Assert.InRange(capital.Bottom - latinCapital.Bottom, -1, 1);
        Assert.InRange(small.Top - latinSmall.Top, -1, 1);
        Assert.InRange(small.Bottom - latinSmall.Bottom, -1, 1);
        // and the tab: "Файлы" in a pack's words is as tall as "Files" in the English (its small letters are not the text face's lowercase)
        var english = TabInk("xx");                                                              // the English words, drawn as a pack's
        var pack = TabInk("xx", new Dictionary<string, string> { ["launcher.page.files"] = "файлы" });
        Assert.InRange(pack.Top - english.Top, -1, 1);
        Assert.InRange(pack.Bottom - english.Bottom, -2, 2);
    }

    // the rows the first tab's label inks (right of its icon)
    private static (int Top, int Bottom) TabInk(string language, IReadOnlyDictionary<string, string>? words = null)
    {
        var (screen, canvas) = Drawn(language, words);
        var tab = screen.Area(Kind.Tab, 0);
        var blank = Drawn(language, new Dictionary<string, string>(words ?? new Dictionary<string, string>()) { ["launcher.page.files"] = " " }).Canvas;
        var rows = Enumerable.Range(tab.Y, tab.Height)
            .Where(y => Enumerable.Range(tab.X + 60, tab.Width - 60).Any(x => canvas.Pixels[(y * canvas.Width) + x] != blank.Pixels[(y * canvas.Width) + x])).ToList();
        return (rows[0], rows[^1]);
    }

    /// <summary>
    /// A pack's long button word: the English is drawn as before (a pack of the English words draws the same picture); Save and quit grows to the left for
    /// "Сохранить и выйти" (the notice gives it the room, the button keeps its right edge); a word longer than a button grows to is narrowed and stays inside
    /// its button with a margin each side (two such words differ only there).
    /// </summary>
    [Fact]
    public void ALongButtonTextFitsItsButton()
    {
        Assert.Equal(Drawn("").Canvas.Pixels, Drawn("xx").Canvas.Pixels);
        var english = Drawn("").Screen.Area(Kind.Quit);
        var grown = Drawn("xx", new Dictionary<string, string> { ["launcher.button.quit"] = "Сохранить и выйти" })
            .Screen.Area(Kind.Quit);
        Assert.True(grown.Width > english.Width, "Save and quit did not grow for a longer word");
        Assert.Equal(english.Right, grown.Right);
        foreach (var (key, kind) in new[] { ("launcher.button.play", Kind.Play), ("launcher.button.quit", Kind.Quit) })
        {
            var (a, canvasA) = Drawn("xx", new Dictionary<string, string> { [key] = "Zzyzzyva zyzzogeton zymurgy zyzzyvas zyxt" });
            var (b, canvasB) = Drawn("xx", new Dictionary<string, string> { [key] = "Mmmmmmmm mmmmmmmmmm mmmmmmm mmmmmmmmm mmmm" });
            var button = a.Area(kind);
            Assert.Equal(button, b.Area(kind));
            for (var i = 0; i < canvasA.Pixels.Length; i++)
            {
                if (canvasA.Pixels[i] != canvasB.Pixels[i])
                {
                    var (x, y) = (i % canvasA.Width, i / canvasA.Width);
                    Assert.True(x >= button.X + 18 && x < button.Right - 18 && y >= button.Y && y < button.Bottom, $"{kind}: the long word reaches ({x}, {y}), outside {button} less its margin");
                }
            }
        }
    }
}

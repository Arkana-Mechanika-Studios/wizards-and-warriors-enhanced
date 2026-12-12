using WW.Launcher;
using WW.Runner.Menus;
using static WW.Launcher.LauncherScreen;

namespace WW.Launcher.Tests;

// new: the launcher's look (TrueType text, art slots with their stand-ins) and the GOG hint (after Darklands Restoration's LauncherLayoutTests, for this screen)
public sealed class LauncherLookTests
{
    private const string GogKey = @"SOFTWARE\WOW6432Node\GOG.com\Games\" + GameFolders.GogId + "|path";
    private const string Moved = @"D:\Moved Away\Wizards and Warriors";

    [Fact]
    public void GogListingAFolderThatHoldsNoGameIsReportedGone()
    {
        var registry = new Dictionary<string, string> { [GogKey] = Moved };
        Assert.Equal(Moved, GameFolders.GogListedGone(Machines.Machine(registry: registry)));
    }

    [Fact]
    public void GogListingAFolderThatHoldsTheGameIsNotGone()
    {
        var registry = new Dictionary<string, string> { [GogKey] = Machines.Game };
        Assert.Null(GameFolders.GogListedGone(Machines.Machine([Machines.Game], registry)));
        Assert.Null(GameFolders.GogListedGone(Machines.Machine()));                                  // GOG lists nothing
        Assert.Null(GameFolders.GogListedGone(Machines.Machine(registry: new Dictionary<string, string> { [GogKey] = "  " })));
    }

    [Fact]
    public void TheFilesPageSaysWhereGogListsTheGameWhenItIsNoLongerThere()
    {
        var context = Machines.Context(reason: LauncherReason.GameNotFound, gogGone: Moved) with { CheckGameFolder = _ => null };
        var surface = new ScriptedSurface();
        var screen = new LauncherScreen(new LauncherModel(context), context, surface);
        screen.Render(new Canvas(surface.Size.Width, surface.Size.Height));
        Assert.Equal("Files", screen.Page);
        var text = string.Join(" ", screen.NoticeLines);
        Assert.Contains("GOG lists the game at " + Moved + ", which is no longer there", text);
        Assert.Contains("Browse to where it is now", text);
        Assert.DoesNotContain(screen.NoticeLines, l => l.Contains('\u2026'));
    }

    [Fact]
    public void TheHintIsNotShownWhenTheGameIsFound()
    {
        var context = Machines.Context(Machines.WithGame(), reason: LauncherReason.Asked, gogGone: Moved);
        var surface = new ScriptedSurface();
        var screen = new LauncherScreen(new LauncherModel(context), context, surface);
        screen.Render(new Canvas(surface.Size.Width, surface.Size.Height));
        Assert.Empty(screen.NoticeLines);
    }

    [Fact]
    public void TheFontsAreEmbeddedAndHaveTheLettersTheLauncherWrites()
    {
        foreach (var font in new[] { Assets.Display, Assets.Text, Assets.Italic, Assets.Strong })
        {
            Assert.All("WIZARDS & WARRIORS Browse\u2026 Save and quit \u2039 \u203A \u2013 0123456789", c => Assert.True(font.Has(c) || c == ' ', $"no glyph for U+{(int)c:X4}"));
        }
        Assert.NotSame(Assets.Display, Assets.Strong);                                              // Cinzel, not the fallback
    }

    [Fact]
    public void TextIsMeasuredInRealPixelsAndGrowsWithItsSize()
    {
        var small = new TextFace(Assets.Strong, 20, null);
        var large = new TextFace(Assets.Strong, 40, null);
        Assert.InRange(large.Measure("Display"), small.Measure("Display") * 19 / 10, small.Measure("Display") * 21 / 10);
        Assert.True(small.LineHeight > 20);
    }

    [Fact]
    public void ArtSlotsWithoutArtAreDrawnInCode()
    {
        // only the background painting is embedded (a 256-colour palette PNG, read by Png): every other slot answers null and the launcher still draws a whole picture
        var painting = Assets.Art("background");
        Assert.Equal((1672, 941), (painting!.Width, painting.Height));
        Assert.Equal(0xFF000000u, painting.At(800, 400) & 0xFF000000u); // opaque
        foreach (var slot in new[] { "card-settings", "plate-small", "plate-stone", "plate-red", "icon-files", "fleuron" })
        {
            Assert.Null(Assets.Art(slot));
        }
        var context = Machines.Context();
        var pixels = LauncherPicture.Draw(context, 1280, 720);
        Assert.Equal(1280 * 720, pixels.Length);
        Assert.All(pixels, p => Assert.Equal(0xFF000000u, p & 0xFF000000u));                          // opaque
        Assert.True(pixels.Distinct().Count() > 500);
    }

    [Fact]
    public void ABrokenArtFileIsRefusedNotDrawn()
    {
        Assert.Throws<InvalidDataException>(() => Png.Read([1, 2, 3, 4, 5, 6, 7, 8, 9]));
    }

    [Fact]
    public void EveryPageDrawsTheSamePictureWhateverTheSurfaceSizeUpToTheScale()
    {
        // the design is 1280 x 720: at 2560 x 1440 the controls sit at exactly twice the places they have at 1280 x 720
        var context = Machines.Context(found: [Machines.Game]);
        var model = new LauncherModel(context);
        var (a, b) = (new LauncherScreen(model, context, new ScriptedSurface()), new LauncherScreen(model, context, new ScriptedSurface()));
        a.Render(new Canvas(1280, 720));
        b.Render(new Canvas(2560, 1440));
        Assert.Equal(a.Area(Kind.Play).X * 2, b.Area(Kind.Play).X);
        Assert.Equal(a.Area(Kind.Row, 0, Part.Browse).Bottom * 2, b.Area(Kind.Row, 0, Part.Browse).Bottom);
    }

    [Fact]
    public void ALongPathIsCutAtItsStartInTheFieldNotThroughIt()
    {
        var face = new TextFace(Assets.Text, 24, null);
        var path = @"D:\A very long folder name\another long folder name\and one more of them\Wizards and Warriors";
        var fitted = Fit(face, path, 400, fromEnd: true);
        Assert.StartsWith("\u2026", fitted);
        Assert.EndsWith("Wizards and Warriors", fitted);
        Assert.True(face.Measure(fitted) <= 400);
        Assert.Equal("short", Fit(face, "short", 400, fromEnd: true));
    }

    /// <summary>A language pack's word wider than its room is drawn narrowed across to the room, its height kept; a word that fits is drawn as it is.</summary>
    [Fact]
    public void APacksWordWiderThanItsRoomIsNarrowedToIt()
    {
        var face = new TextFace(Assets.Strong, 25, null);
        const string Long = "Zzyzzyva zyzzogeton zymurgy";
        var room = face.Measure(Long) * 3 / 4;
        var fitted = face.FittedTo(Long, room);
        Assert.InRange(fitted.Measure(Long), room * 9 / 10, room);
        Assert.Equal(face.LineHeight, fitted.LineHeight);
        Assert.Same(face, face.FittedTo("Play", room));
    }

    /// <summary>
    /// With a language pack, a button's word wider than the button stays inside it (the picture outside the button is the same as with a short word); the
    /// English launcher is drawn as before (the same picture with a pack of the English words).
    /// </summary>
    [Fact]
    public void APacksLongButtonWordStaysInsideItsButton()
    {
        Canvas Drawn(string language, string play)
        {
            var words = MenuTexts.English.Over(new Dictionary<string, string> { ["launcher.button.play"] = play });
            var context = Machines.Context(Machines.WithGame() with { Packs = new PackSettings { Language = language } }) with
            {
                Languages = [("xx", "Test")],
                TextsIn = id => id == "xx" ? words : MenuTexts.English,
            };
            var canvas = new Canvas(1280, 720);
            new LauncherScreen(new LauncherModel(context), context, new ScriptedSurface()).Render(canvas);
            return canvas;
        }
        var english = Drawn("", "Play");
        Assert.Equal(english.Pixels, Drawn("xx", "Play").Pixels);
        var (shortWord, longWord) = (Drawn("xx", "Abc"), Drawn("xx", "Zzyzzyva zyzzogeton zymurgy zyzzyvas"));
        var context = Machines.Context(Machines.WithGame());
        var screen = new LauncherScreen(new LauncherModel(context), context, new ScriptedSurface());
        screen.Render(new Canvas(1280, 720));
        var play = screen.Area(Kind.Play);
        for (var y = play.Y; y < play.Bottom; y++)
        {
            for (var x = 0; x < 1280; x++)
            {
                if (x < play.X || x >= play.X + play.Width)
                {
                    Assert.True(shortWord.Pixels[(y * 1280) + x] == longWord.Pixels[(y * 1280) + x], $"the long word reaches ({x}, {y}) outside the button");
                }
            }
        }
    }
}

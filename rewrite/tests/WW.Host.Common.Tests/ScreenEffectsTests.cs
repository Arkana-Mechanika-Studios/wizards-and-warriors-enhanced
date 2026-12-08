using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The original's screen changes drawn by the skin (menu.c's WipeUp_, FadeOut_, FadeIn_; CreateShadeIcon16_): the building's wipe grows from the click to the
/// town's view part over the hub, the main menu fades to black in 32 paintings, the hub fades in from black in 8, and the shade of an icon is its shape grown by
/// a pixel in the shade's colour. Without Effects (the tour's and the tests' pictures) a screen is painted at rest.
/// </summary>
// new: tests of SkinPainter.Effects.cs and SkinPictures.Shade; replaces nothing in the original
public sealed class ScreenEffectsTests
{
    /// <summary>WipeUp_'s rectangles: 18 x 18 at the click first, each holding the one before, all inside (100, 0) to (540, 374), the last a step short of it.</summary>
    [Fact]
    public void TheWipeGrowsFromTheClickToTheTownsView()
    {
        var rects = SkinPainter.WipeRects(320, 200);
        Assert.Equal(48, rects.Length);
        Assert.Equal((320, 200, 338, 218), rects[0]);
        for (var i = 1; i < rects.Length; i++)
        {
            var (a, b) = (rects[i - 1], rects[i]);
            Assert.True(b.Left <= a.Left && b.Top <= a.Top && b.Right >= a.Right && b.Bottom >= a.Bottom, $"step {i}");
            Assert.True(b.Left >= 100 && b.Top >= 0 && b.Right <= 540 && b.Bottom <= 374, $"step {i}");
        }
        // after 47 widenings by 1/48 of each side's distance: (104, 4) to (535, 370)
        Assert.Equal((104, 4, 535, 370), rects[^1]);
        // a click at the view's corner grows the other way only
        Assert.Equal((100, 0, 118, 18), SkinPainter.WipeRects(100, 0)[0]);
    }

    /// <summary>The building's first paintings after the hub's show the hub with the building's backdrop in the wipe's rectangle; after the wipe, the building.</summary>
    [Fact]
    public void TheBuildingGrowsOverTheHubThenShowsWhole()
    {
        if (Pictures() is not { } pictures)
        {
            return;
        }
        var buffer = new ScreenFrameBuffer();
        var still = Painted(new SkinPainter(pictures), buffer.Frame(ScreenKind.Building, ShipyardState, 0, []), null);
        var hub = Painted(new SkinPainter(pictures), buffer.Frame(ScreenKind.TownHub, 1, 0, []), null);
        var now = 0.0;                                                                              // new: Tools 1: the test's clock, not the wall's
        var painter = new SkinPainter(pictures) { Effects = true, EffectsClockMs = () => now };
        Painted(painter, buffer.Frame(ScreenKind.TownHub, 1, 0, []), null);
        Painted(painter, buffer.Frame(ScreenKind.Building, ShipyardState, 0, []), (320, 200));     // the click's place starts the wipe
        var wiping = Painted(painter, buffer.Frame(ScreenKind.Building, ShipyardState, 0, []), null);
        Assert.Equal(Pixel(still, 329, 209), Pixel(wiping, 329, 209));                              // inside the first rectangles: the yard
        Assert.Equal(Pixel(hub, 150, 50), Pixel(wiping, 150, 50));                                  // outside: the hub
        Assert.NotEqual(Pixel(hub, 150, 50), Pixel(still, 150, 50));
        now = 96;                                                                                   // past the 48 steps of 2 ms
        var after = Painted(painter, buffer.Frame(ScreenKind.Building, ShipyardState, 0, []), null);
        Assert.Equal(Pixel(still, 150, 50), Pixel(after, 150, 50));
    }

    /// <summary>
    /// START THE GAME's fade: each pass takes 1 level of 31 off red and blue, 2 of 63 off green; black after 32. The hub then fades in in 8. A pass each 1/60 s
    /// of the wall's time: painted at 60 Hz, a pass a painting.
    /// </summary>
    [Fact]
    public void TheMenuFadesToBlackAndTheHubFadesIn()
    {
        if (Pictures() is not { } pictures || FrontScreen.Open(Files()!) is not { } front)
        {
            return;
        }
        var now = 0.0;
        var painter = new SkinPainter(pictures) { Effects = true, EffectsClockMs = () => now };
        var logo = front.Logo();
        Framebuffer Paint()
        {
            var picture = Painted(painter, logo, null);
            now += PassMs;
            return picture;
        }
        var still = Paint();
        var (x, y) = Brightest(still);
        painter.FadeOut();
        var first = Paint();
        Assert.Equal(Sub(Pixel(still, x, y), (8, 8, 8)), Pixel(first, x, y));
        for (var i = 1; i < 31; i++)
        {
            Assert.True(painter.FadingOut);
            Paint();
        }
        var last = Paint();
        Assert.False(painter.FadingOut);
        Assert.Equal((0, 0, 0), Pixel(last, x, y));
        painter.FadeInNext();
        Assert.Equal((0, 0, 0), Pixel(Paint(), x, y));
        for (var i = 1; i < 4; i++)
        {
            Paint();
        }
        var half = Paint();                                                                          // the fifth painting: 4/8
        var (r, g, b) = Pixel(still, x, y);
        Assert.Equal(((byte)(r * 0.5f), (byte)(g * 0.5f), (byte)(b * 0.5f)), Pixel(half, x, y));
        for (var i = 5; i < 8; i++)
        {
            Paint();
        }
        Assert.Equal(Pixel(still, x, y), Pixel(Paint(), x, y));
        // without effects (the tour) nothing fades
        var plain = new SkinPainter(pictures);
        plain.FadeOut();
        Assert.False(plain.FadingOut);
    }

    /// <summary>The fade to black lasts the same wall time painted at 60 Hz and at 144 Hz: 32 passes of 1/60 s, not 32 paintings (original-register.md 8.20).</summary>
    [Fact]
    public void TheFadeTakesTheSameTimeAt60And144Hertz()
    {
        if (Pictures() is not { } pictures || FrontScreen.Open(Files()!) is not { } front)
        {
            return;
        }
        double Lasts(double hertz)
        {
            var now = 0.0;
            var painter = new SkinPainter(pictures) { Effects = true, EffectsClockMs = () => now };
            painter.FadeOut();
            while (painter.FadingOut)
            {
                Painted(painter, front.Logo(), null);
                now += 1000.0 / hertz;
            }
            return now;
        }
        var (at60, at144) = (Lasts(60), Lasts(144));
        Assert.InRange(at60, 31 * PassMs, 33 * PassMs);
        Assert.InRange(at144, 31 * PassMs, 33 * PassMs);
    }

    private const double PassMs = 1000.0 / 60;

    /// <summary>CreateShadeIcon16_: a pixel of the icon sets the 3 x 3 block around it in a mask two pixels wider and taller, drawn in 0x4182.</summary>
    [Fact]
    public void AnIconsShadeIsItsShapeGrownByAPixel()
    {
        var rgba = new byte[3 * 2 * 4];
        rgba[3] = 255;                                     // the icon's (0, 0) only
        var icon = new SkinImage(new TextureImage(3, 2, rgba), 0, 0, 3, 2);
        var shade = new SkinPictures(Skin.Classic, new InterfaceAssets(new NoGame())) { Report = false }.Shade(icon);
        Assert.Equal((5, 4), (shade.Width, shade.Height));
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                var at = ((y * 5) + x) * 4;
                var set = x < 3 && y < 3;
                Assert.Equal(set ? (66, 48, 16, 255) : (0, 0, 0, 0),
                    (shade.Image.Rgba[at], shade.Image.Rgba[at + 1], shade.Image.Rgba[at + 2], shade.Image.Rgba[at + 3]));
            }
        }
    }

    private const int ShipyardState = 6;                   // the shipyard's game state: its backdrop at (100, 0)

    private static IGameFiles? Files()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the screens' pictures need WW_GAME_DIR");
            return null;
        }
        return new DirectoryGameFiles(game);
    }

    private static SkinPictures? Pictures() => Files() is { } files ? new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false } : null;

    private static Framebuffer Painted(SkinPainter painter, ScreenFrame frame, (float X, float Y)? pointer)
    {
        var picture = new Framebuffer(640, 480);
        painter.Screen(frame, new FramebufferCanvas(picture), 1, pointer, []);
        return picture;
    }

    private static (int R, int G, int B) Pixel(Framebuffer picture, int x, int y)
    {
        var at = ((y * picture.Width) + x) * 4;
        return (picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]);
    }

    private static (int R, int G, int B) Sub((int R, int G, int B) a, (int R, int G, int B) b) =>
        (Math.Max(0, a.R - b.R), Math.Max(0, a.G - b.G), Math.Max(0, a.B - b.B));

    // the picture's brightest pixel (a fade's steps show on it)
    private static (int X, int Y) Brightest(Framebuffer picture)
    {
        var (best, at) = (-1, (0, 0));
        for (var i = 0; i < picture.Width * picture.Height; i++)
        {
            var sum = picture.Rgba[i * 4] + picture.Rgba[(i * 4) + 1] + picture.Rgba[(i * 4) + 2];
            if (sum > best)
            {
                (best, at) = (sum, (i % picture.Width, i / picture.Width));
            }
        }
        return at;
    }

    private sealed class NoGame : IGameFiles
    {
        public bool Exists(string name) => false;

        public byte[] Read(string name) => throw new FileNotFoundException(name);
    }
}

/// <summary>The options book's top right box shows the member's view of the world when the book opens over the world, and stays black over the hub.</summary>
// new: tests of SkinPainter.Book.cs (ConFig_Display_'s gWVFlag); replaces nothing in the original
public sealed class BookViewTests
{
    [Fact]
    public void TheBooksBoxShowsTheWorldOnlyOverTheWorld()
    {
        var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(new NoFiles())) { Report = false };
        var buffer = new ScreenFrameBuffer();
        var world = new SkinPainter(pictures);
        world.World(WalkOverlay.Empty, new ViewCanvas(), 1, null);
        var overWorld = new ViewCanvas();
        world.Screen(buffer.Frame(ScreenKind.Options, 2, 0, []), overWorld, 1, null, []);
        Assert.Equal(1, overWorld.Views);
        var hub = new SkinPainter(pictures);
        hub.Screen(buffer.Frame(ScreenKind.TownHub, 1, 0, []), new ViewCanvas(), 1, null, []);
        var overHub = new ViewCanvas();
        hub.Screen(buffer.Frame(ScreenKind.Options, 2, 0, []), overHub, 1, null, []);
        Assert.Equal(0, overHub.Views);
    }

    // a canvas that only counts the world views asked of it
    private sealed class ViewCanvas : ICanvas
    {
        public int Views { get; private set; }

        public int Width => 640;

        public int Height => 480;

        public void Clear((byte R, byte G, byte B) colour)
        {
        }

        public void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour)
        {
        }

        public void Shade(int x, int y, int width, int height, (byte R, byte G, byte B) colour)
        {
        }

        public void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount)
        {
        }

        public void Dim(int x0, int y0, int x1, int y1, float keep)
        {
        }

        public void Write(string text, int x, int y, (byte R, byte G, byte B) colour)
        {
        }

        public void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling)
        {
        }

        public void View(float x0, float y0, float x1, float y1) => Views++;
    }

    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}

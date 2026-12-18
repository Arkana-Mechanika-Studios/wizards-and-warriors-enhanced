using WW.TestSupport;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common.Tests;

/// <summary>
/// The skin: the classic skin's keys all resolve against the player's game files; a picture that cannot be read is drawn plainly with a message; a
/// replacement skin lays its own image over a key; the placement maps the window to the 640 x 480 screen and back, anchored panels included.
/// </summary>
// new: tests of Skin, SkinPictures, SkinPainter, UiPlacement; replaces nothing in the original
public sealed class SkinTests
{
    /// <summary>Every picture, font, the pointer and the panoramas the classic skin names are in the game folder and read, for every number the screens use.</summary>
    [Fact]
    public void TheClassicSkinsKeysAllResolveAgainstTheGameFiles()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the classic skin's keys need WW_GAME_DIR");
            return;
        }
        var pictures = new SkinPictures(Skin.Classic, new InterfaceAssets(new DirectoryGameFiles(game))) { Report = false };
        foreach (var (key, source) in Skin.Classic.Pictures)
        {
            // a numbered key is asked for the numbers the screens give it: the portraits of the user's party, the bar's ramp 1 to 5, the three towns
            // a mana ball is asked for its rows (1 to 33), the spell page's grey for each school's bit; the game room's start towns 0 to 2 (ICTOWN0U.BMP ...)
            int[] numbers = source.Bottom ? [1, 33] : source.MaskFile.Length > 0 ? [1, 2, 4, 8, 16, 32, 63]
                : !source.File.Contains('{', StringComparison.Ordinal) ? [0] : source.Movie ? [1, 2, 3] : key == "portrait" ? [0, 8, 9, 12, 13]
                : key.StartsWith("mp.town.", StringComparison.Ordinal) ? [0, 1, 2] : [1, 2, 3, 4, 5];
            foreach (var number in numbers)
            {
                Assert.True(pictures.Picture(key, number, frame: 63) is not null, $"the picture {key} {number} ({source.File}) does not resolve");
            }
        }
        foreach (var key in Skin.Classic.Fonts.Keys)
        {
            Assert.NotNull(pictures.Font(key));
        }
        Assert.NotNull(pictures.Pointer());
        // every pointer by what a click does, from its own file (a pointer the skin cannot read would fall back to the plain one with a message)
        foreach (var name in Skin.Classic.Pointers.Keys.Where(k => k != SkinPainter.HeldValue))
        {
            Assert.NotNull(pictures.Pointer(name));
        }
        Assert.Empty(pictures.Missing);
        // every picture a screen's rules, backdrops and value parts name is a key of the skin; a key numbered by a variant (the special ball's operation, 0 to 4)
        // is every one of them
        foreach (var (name, screen) in Skin.Classic.Screens)
        {
            var rules = screen.Elements.SelectMany(r => new[] { r.Up, r.Over, r.Down }.Concat(r.Icon is { } icon ? icon.Sets.Values : Enumerable.Empty<string>()));
            var parts = screen.Icons.Concat(screen.MemberIcons).Concat(screen.SteeredIcons).SelectMany(i => i.Sets.Values);
            var named = screen.Backdrop.Select(p => p.Picture).Concat(screen.Sets.Values.SelectMany(s => s.Select(p => p.Picture)))
                .Concat(screen.DialogBackdrops.Values.SelectMany(s => s.Select(p => p.Picture))).Concat(rules).Concat(parts).Append(screen.DeadPortrait).Where(k => k.Length > 0)
                .SelectMany(k => k.Contains("{0}", StringComparison.Ordinal) ? Enumerable.Range(0, 5).Select(v => k.Replace("{0}", $"{v}", StringComparison.Ordinal)) : new[] { k });
            Assert.All(named, k => Assert.True(Skin.Classic.Pictures.ContainsKey(k), $"{name}: {k}"));
        }
        // every font a value's text names is a font of the skin
        var styles = Skin.Classic.Screens.Values.SelectMany(s => s.Labels.Concat(s.MemberLabels).Concat(s.SteeredLabels).Concat(s.Elements.SelectMany(r => r.Labels)))
            .Select(l => l.Text.Font).Where(f => f.Length > 0);
        Assert.All(styles, f => Assert.True(Skin.Classic.Fonts.ContainsKey(f), f));
    }

    /// <summary>The dialog window pulled up (size 1) lays the window's top over the 3D view's lower part, as the original's ClearDialogWindow_; size 0 leaves the view.</summary>
    [Fact]
    public void ThePulledUpDialogWindowCoversTheViewsLowerPart()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the classic skin's pictures need WW_GAME_DIR");
            return;
        }
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(new DirectoryGameFiles(game))) { Report = false });
        Framebuffer Paint(int size)
        {
            var picture = new Framebuffer(640, 480);
            painter.World(WalkOverlay.Empty with { DialogWindow = size }, new FramebufferCanvas(picture), 1, null);
            return picture;
        }

        var (small, pulled) = (Paint(0), Paint(1));

        var covered = ((300 * 640) + 300) * 4;           // inside the window's top (100, 289), above the small window (374)
        Assert.NotEqual(small.Rgba[covered..(covered + 3)], pulled.Rgba[covered..(covered + 3)]);
        Assert.Equal(small.Rgba[..(289 * 640 * 4)], pulled.Rgba[..(289 * 640 * 4)]);     // above the window's top nothing changes
    }

    /// <summary>A picture missing from the game folder: its element is drawn plainly (the plain box's colour where the picture would be) and the skin says which.</summary>
    [Fact]
    public void AMissingPictureFallsBackToThePlainDrawingWithAMessage()
    {
        var skin = Skin.Parse("""
            { "name": "test", "pictures": { "ball": { "file": "NOPE.BMP" } },
              "screens": { "World": { "elements": [ { "command": "Mode", "up": "ball" } ] } } }
            """, "");
        var pictures = new SkinPictures(skin, new InterfaceAssets(new NoFiles())) { Report = false };
        var painter = new SkinPainter(pictures);
        var picture = new Framebuffer(640, 480);
        var overlay = WalkOverlay.Empty with { Interface = [new OverlayElement(10, 10, 40, 40, "", false) { Command = "Mode", Argument = 0, Kind = "Button" }] };

        painter.World(overlay, new FramebufferCanvas(picture), 1, null);

        var at = ((20 * 640) + 20) * 4;
        Assert.Equal((90, 80, 60), (picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]));
        Assert.Contains(pictures.Missing, m => m.Contains("NOPE.BMP", StringComparison.Ordinal));
    }

    /// <summary>
    /// A value's picture or a pointer the game folder lacks: the value's picture is left out (its element keeps its text) and the pointer is the skin's
    /// plain one, each named on the console once; a tooltip's name comes from the names file, a screen's own entry before the shared one.
    /// </summary>
    [Fact]
    public void MissingValuePicturesAndPointersFallBackWithAMessage()
    {
        var skin = Skin.Parse("""
            { "name": "test", "pointer": "plain",
              "pictures": { "plain": { "file": "NOPOINT.PTR", "pointer": true }, "fight": { "file": "NOFIGHT.PTR", "pointer": true },
                            "icon": { "file": "NOICON{0}.BMP" } },
              "pointers": { "Fight": "fight" },
              "screens": { "World": { "icons": [ { "value": "ready.icon", "sets": { "item": "icon" }, "x": 10, "y": 10 } ] } } }
            """, "") with { NameTable = Skin.ParseNames("""{ "*": { "Mode": "A ball" }, "World": { "Mode:1": "Sorcery" } }""") };
        var pictures = new SkinPictures(skin, new InterfaceAssets(new NoFiles())) { Report = false };
        var painter = new SkinPainter(pictures);
        var picture = new Framebuffer(640, 480);
        var overlay = WalkOverlay.Empty with { Pointer = "Fight", Values = new PanelValues { Pictures = new Dictionary<string, IReadOnlyList<PanelPicture>> { ["ready.icon"] = [new("item", 7)] } } };

        painter.World(overlay, new FramebufferCanvas(picture), 1, (100, 100));

        Assert.Null(pictures.Pointer("Fight"));
        Assert.Contains(pictures.Missing, m => m.Contains("NOFIGHT.PTR", StringComparison.Ordinal));
        Assert.Contains(pictures.Missing, m => m.Contains("NOICON7.BMP", StringComparison.Ordinal));
        Assert.Equal("Sorcery", skin.NameOf("World", "Mode", 1));
        Assert.Equal("A ball", skin.NameOf("World", "Mode", 0));
        Assert.Null(skin.NameOf("World", "Option", 20));
    }

    /// <summary>A replacement skin's file lays an image of its own over one key; the classic skin's other keys stay.</summary>
    [Fact]
    public void AReplacementSkinLaysItsOwnImageOverAKey()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ww-ui1-skin-" + Environment.ProcessId);
        Directory.CreateDirectory(folder);
        // a 3 x 2 bitmap of 32 bits: red, opaque (blue, green, red, alpha a pixel, rows from the bottom)
        var file = new byte[54 + (3 * 2 * 4)];
        (file[0], file[1]) = ((byte)'B', (byte)'M');
        BitConverter.GetBytes(54).CopyTo(file, 10);
        BitConverter.GetBytes(40).CopyTo(file, 14);
        BitConverter.GetBytes(3).CopyTo(file, 18);
        BitConverter.GetBytes(2).CopyTo(file, 22);
        BitConverter.GetBytes((short)32).CopyTo(file, 28);
        for (var i = 54; i < file.Length; i += 4)
        {
            (file[i + 2], file[i + 3]) = (255, 255);
        }
        File.WriteAllBytes(Path.Combine(folder, "ball.bmp"), file);
        File.WriteAllText(Path.Combine(folder, "skin.json"), """{ "name": "red", "pictures": { "mode0.up": { "image": "ball.bmp" } } }""");

        var skin = Skin.Load(Path.Combine(folder, "skin.json"), Skin.Classic);
        var image = new SkinPictures(skin, new InterfaceAssets(new NoFiles())) { Report = false }.Picture("mode0.up");

        Assert.Equal("red", skin.Name);
        Assert.Equal(Skin.Classic.Pictures.Count, skin.Pictures.Count);
        Assert.NotNull(image);
        Assert.Equal((3, 2, 255), (image.Width, image.Height, image.Image.Rgba[0]));
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>A centred screen maps a window pixel to the 640 x 480 screen and back, at whole-number and smooth scales.</summary>
    [Theory]
    [InlineData(1280, 960, false, 2f)]
    [InlineData(1920, 1080, false, 2f)]
    [InlineData(1920, 1080, true, 2.25f)]
    [InlineData(800, 600, true, 1.25f)]
    public void ACentredScreenMapsBothWays(int width, int height, bool smooth, float scale)
    {
        var place = new UiPlacement(width, height, 1, smooth ? UiScaling.Smooth : UiScaling.Integer, []);

        Assert.Equal(scale, place.Scale);
        foreach (var (x, y) in new[] { (0, 0), (320, 240), (639, 479), (101, 375) })
        {
            var (cx, cy) = place.ToCanvas(x + 0.5f, y + 0.5f);
            Assert.Equal((x, y), place.ToScreen(cx, cy));
        }
    }

    /// <summary>
    /// The world's anchored panels at 16:9: the left column at the window's left, the right column at its right, the dialog window at the bottom's middle; a
    /// pixel of the 3D view between them goes onto the view's part of the 640 x 480 screen, so a click there is a click into the view.
    /// </summary>
    /// <summary>
    /// The town's wide hub: a 1920 x 1080 window has room for 212 columns beyond 640 at 2.25 (even); the screen 852 wide is centred whole and maps both ways;
    /// a 4:3 window has none and the anchored world's screen offers none.
    /// </summary>
    [Fact]
    public void AWideScreenIsCentredWholeAtTheSameScale()
    {
        var narrow = new UiPlacement(1920, 1080, 1, UiScaling.Smooth, []);
        Assert.Equal(212, narrow.Room);
        Assert.Equal(0, new UiPlacement(1440, 1080, 1, UiScaling.Smooth, []).Room);
        Assert.Equal(0, new UiPlacement(1920, 1080, 1, UiScaling.Smooth, Skin.Classic.Screen("World").Regions).Room);
        var wide = narrow.Widened(narrow.Room);

        Assert.Equal((852, 2.25f), (wide.Columns, wide.Scale));
        Assert.Equal(((1920 - (852 * 2.25f)) / 2, 0f), wide.ToCanvas(0, 0));
        foreach (var (x, y) in new[] { (0, 0), (426, 240), (851, 479), (740, 10) })
        {
            var (cx, cy) = wide.ToCanvas(x + 0.5f, y + 0.5f);
            Assert.Equal((x, y), wide.ToScreen(cx, cy));
        }
        Assert.Same(wide, wide.Widened(212));
    }

    [Fact]
    public void TheWorldsPanelsAreAnchoredAndTheViewFillsTheRest()
    {
        var world = Skin.Classic.Screen("World");
        var place = new UiPlacement(1920, 1080, 1, UiScaling.Smooth, world.Regions);

        Assert.Equal((0f, 0f), place.ToCanvas(0, 0));
        Assert.Equal((1920f - (100 * 2.25f), 0f), place.ToCanvas(540, 0));
        Assert.Equal((960f - (220 * 2.25f), 1080f - (106 * 2.25f)), place.ToCanvas(100, 374));
        Assert.Equal((10, 200), place.ToScreen(10 * 2.25f, 200 * 2.25f));
        Assert.Equal((630, 470), place.ToScreen(1920 - (10 * 2.25f), 470 * 2.25f));
        Assert.Equal((320, 460), place.ToScreen(960, 1080 - (20 * 2.25f)));
        var (vx, vy) = place.ToScreen(960, 400);
        Assert.InRange(vx, 100, 539);
        Assert.InRange(vy, 0, 373);
        // the window's middle is the view's middle
        Assert.Equal(320, place.ToScreen(960, 300).X);
    }

    // a game folder with no files
    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}

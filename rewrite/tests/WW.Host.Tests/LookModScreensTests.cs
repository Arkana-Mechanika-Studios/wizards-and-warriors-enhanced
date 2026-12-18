using System.IO.Compression;
using WW.Host.Sdl;
using WW.Runner.Menus;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// Look mods on every screen (issue #1; the project's design notes): the program, scripted, its settings ticking a look mod of
/// its <c>--packs</c> folder (the game's own portraits with every face pixel pure green, made here from the game folder), draws the mod's portraits on
/// creation's likeness page and on the made member's page before any game is loaded, and in the party panel of a new game from the starting save and of a
/// save continued from the saves folder; with the mod not ticked, or no packs at all, the likeness page is the game's, pixel for pixel. Each picture is the
/// screenshot of a problem report made at a scripted turn or frame (<c>--report-at</c>), the picture the window last presented. The picture tour draws the
/// ticked look mod too.
/// </summary>
// new: tests MenuHost.LookFiles (the menus' drawing), MenuHost.Played (a scripted run keeps the ticked looks) and ProgramFlow's looks, through the SDL host
public sealed class LookModScreensTests
{
    private const string ModId = "greenface";

    // the plain main menu's New game (creation at once); race human, sex male: the likeness page
    private static readonly string[] ToLikeness = ["--plain-menus", "--menu-keys", "start:enter", "--menu-clicks", "161,192;280,244", "--report-at", "t200", "--frames", "260"];

    // on to the name page: the likeness, the warrior, the seven ability points, the abilities done, three skills, the skills done (the made member's portrait
    // above; a scripted run types no name, so the inn is not reached)
    private static readonly string[] ToNamePage = ["--plain-menus", "--menu-keys", "start:enter", "--menu-clicks",
        "161,192;280,244;161,192;201,244;180,233;180,233;180,233;180,233;180,233;180,233;180,233;81,266;175,189;175,206;175,223;81,266", "--report-at", "t670", "--frames", "700"];

    // the plain main menu's first entry (New game with a starting save, or Continue with a save in the folder): the walk, its report at frame 100, the menu's
    // quit at 200
    private static readonly string[] ToWalk = ["--plain-menus", "--menu-keys", "start:enter;200:up,enter,up,enter", "--report-at", "100"];

    /// <summary>The likeness page draws the ticked look mod's portraits; not ticked, or without packs, it is the game's own, the same pixels.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ALookModDrawsOnTheLikenessPageAndNoModLeavesItsPixels()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        try
        {
            var ticked = Shot(f, "ticked", [ModId], packs: true, ToLikeness);
            var unticked = Shot(f, "unticked", [], packs: true, ToLikeness);
            var none = Shot(f, "none", [], packs: false, ToLikeness);
            Assert.True(Green(ticked, 0, 640) > 5000, $"the likeness page shows {Green(ticked, 0, 640)} green pixels with the look mod ticked");
            Assert.Equal(0, Green(unticked, 0, 640));
            Assert.Equal(none.Rgb, unticked.Rgb);
            Assert.NotEqual(none.Rgb, ticked.Rgb);
        }
        finally
        {
            Directory.Delete(f.Root, recursive: true);
        }
    }

    /// <summary>
    /// The made member's portrait on the creation's last page, and the party panel (the window's right column) of a new game from the starting save and of
    /// a save continued from the saves folder, draw the ticked look mod.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ALookModDrawsOnTheMadeMemberAndInTheNewAndTheLoadedGamesPartyPanel()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        try
        {
            var made = Shot(f, "made", [ModId], packs: true, ToNamePage);
            Assert.True(Green(made, 100, 170) > 1000, $"the made member's portrait shows {Green(made, 100, 170)} green pixels");
            var started = Shot(f, "started", [ModId], packs: true, [.. ToWalk, "--new-game", f.Save]);
            Assert.True(Green(started, 540, 640) > 5000, $"the new game's party panel shows {Green(started, 540, 640)} green pixels");
            var saves = Path.Combine(f.Root, "continued", "saves");
            Directory.CreateDirectory(saves);
            File.Copy(f.Save, Path.Combine(saves, "game00.sav"));
            var continued = Shot(f, "continued", [ModId], packs: true, ToWalk);
            Assert.True(Green(continued, 540, 640) > 5000, $"the continued save's party panel shows {Green(continued, 540, 640)} green pixels");
        }
        finally
        {
            Directory.Delete(f.Root, recursive: true);
        }
    }

    /// <summary>The picture tour (<c>--menu-pictures</c>) draws the settings' ticked look mod too: its likeness page is the program's.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ThePictureTourDrawsTheTickedLookMod()
    {
        if (Folders() is not { } f)
        {
            return;
        }
        try
        {
            var settings = Path.Combine(f.Root, "tour.json");
            SettingsFile.Write(settings, new GameSettings { Packs = new PackSettings { Mods = [ModId] } });
            var pictures = Path.Combine(f.Root, "tour");
            HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", settings, "--game", f.Game, "--menu-pictures", pictures, "--tour", "creation", "--size", "640x480",
                "--packs", f.Packs);
            var likeness = HostPng.Read(Path.Combine(pictures, "creation-likeness.png"));
            Assert.True(Green(likeness, 0, 640) > 5000, $"the tour's likeness page shows {Green(likeness, 0, 640)} green pixels");
        }
        finally
        {
            Directory.Delete(f.Root, recursive: true);
        }
    }

    // the game folder, the starting save, and a new folder with the look mod's pack made from the game's portraits; null (NOT RUN) without the game
    private static (string Game, string Save, string Root, string Packs)? Folders()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(Path.Combine(game, "portrait")) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the look mod's screens need WW_GAME_DIR and the fixture save");
            return null;
        }
        var root = Directory.CreateTempSubdirectory("ww-lookscreens-").FullName;
        var packs = Path.Combine(root, "packs");
        var mod = Path.Combine(packs, "mods", ModId);
        Directory.CreateDirectory(Path.Combine(mod, "textures", "portrait"));
        File.WriteAllText(Path.Combine(mod, "mod.json"),
            $$"""{ "format": 1, "id": "{{ModId}}", "name": "Green faces", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["textures"] }""");
        foreach (var file in Directory.GetFiles(Path.Combine(game, "portrait")).Where(p => Path.GetFileName(p).StartsWith("pchead", StringComparison.OrdinalIgnoreCase)))
        {
            File.WriteAllBytes(Path.Combine(mod, "textures", "portrait", Path.GetFileName(file).ToUpperInvariant()), Greened(File.ReadAllBytes(file)));
        }
        return (game, save, root, packs);
    }

    // a 24-bit BMP with every pixel that is not black made pure green (black, the portraits' see-through, kept)
    private static byte[] Greened(byte[] bmp)
    {
        var (offset, width, height) = (BitConverter.ToInt32(bmp, 10), BitConverter.ToInt32(bmp, 18), Math.Abs(BitConverter.ToInt32(bmp, 22)));
        Assert.Equal(24, BitConverter.ToInt16(bmp, 28));
        var row = ((width * 3) + 3) & ~3;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var at = offset + (y * row) + (x * 3);
                if (bmp[at] != 0 || bmp[at + 1] != 0 || bmp[at + 2] != 0)
                {
                    (bmp[at], bmp[at + 1], bmp[at + 2]) = (0, 255, 0);
                }
            }
        }
        return bmp;
    }

    // one scripted run of the program over settings ticking those mods (with the packs folder or none): the screenshot of the report it made
    private static (int Width, int Height, byte[] Rgb) Shot((string Game, string Save, string Root, string Packs) f, string name, string[] mods, bool packs, string[] script)
    {
        var folder = Path.Combine(f.Root, name);
        Directory.CreateDirectory(folder);
        var settings = Path.Combine(folder, "settings.json");
        SettingsFile.Write(settings, new GameSettings { Packs = new PackSettings { Mods = mods } });
        string[] arguments = ["--settings", settings, "--game", f.Game, "--saves", Path.Combine(folder, "saves"), "--renderer", "cpu", "--size", "640x480", "--no-sound",
            .. packs ? new[] { "--packs", f.Packs } : [], .. script];
        HostProcess.Output("WW.Host.Sdl.dll", true, arguments);
        var zip = Assert.Single(Directory.GetFiles(Path.Combine(folder, "reports"), "ww-report-*.zip"));
        var png = Path.Combine(folder, "screenshot.png");
        using (var opened = ZipFile.OpenRead(zip))
        {
            opened.GetEntry("screenshot.png")!.ExtractToFile(png);
        }
        return HostPng.Read(png);
    }

    // the pure green pixels (the mod's faces) between columns from and to
    private static int Green((int Width, int Height, byte[] Rgb) picture, int from, int to)
    {
        var count = 0;
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = from; x < to; x++)
            {
                var at = ((y * picture.Width) + x) * 3;
                count += picture.Rgb[at] < 60 && picture.Rgb[at + 1] > 200 && picture.Rgb[at + 2] < 60 ? 1 : 0;
            }
        }
        return count;
    }
}

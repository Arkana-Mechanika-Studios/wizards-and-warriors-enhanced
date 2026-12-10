using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// A town building's picture stays inside the town's view, (100, 0) to (540, 374), as the original draws it (gMyClip set to the view around
/// D6_Bitmap_Draw16_): the original's inn and shipyard pictures (460 x 380) and a translated picture larger still leave the right panel with the party's
/// portraits and the bottom bar as they are (GitHub issue #1: the inn's picture ran over the portraits).
/// </summary>
// new: tests of SkinPainter.CutAtView; orig: TInnReq_ (pccreate.c), WorkBankReq_ (townhall.c)
public sealed class TownPictureFrameTests
{
    private const int ViewLeft = 100, ViewTop = 0, ViewRight = 540, ViewBottom = 374;
    private const int ShipyardState = 6;                   // the shipyard's game state: SHOPYARD at (100, 0)
    private static readonly (byte R, byte G, byte B) Solid = (12, 200, 34);

    /// <summary>With the original's files, the inn's and the shipyard's pictures (460 x 380) leave every pixel outside the view as a picture that fits it does.</summary>
    [Theory]
    [InlineData(ScreenKind.Inn, 0, "SHOPINN.BMP")]
    [InlineData(ScreenKind.Building, ShipyardState, "SHOPYARD.BMP")]
    public void TheOriginalsLargerPictureStaysInItsFrame(ScreenKind kind, int set, string file)
    {
        if (GameFiles() is not { } files)
        {
            return;
        }
        var fitting = Painted(new Replaced(files, file, Bmp(ViewRight - ViewLeft, ViewBottom - ViewTop)), kind, set);
        var original = Painted(files, kind, set);
        AssertSameOutsideTheView(fitting, original, file);
    }

    /// <summary>A location picture wider and taller than its frame (a translated game's) is cut at the view: drawn inside it, nothing of it outside.</summary>
    [Theory]
    [InlineData(ScreenKind.Inn, 0, "SHOPINN.BMP")]
    [InlineData(ScreenKind.Building, ShipyardState, "SHOPYARD.BMP")]
    [InlineData(ScreenKind.Building, 12, "SHOPTVRN.BMP")]
    public void ALocationPictureWiderThanItsFrameStaysInsideIt(ScreenKind kind, int set, string file)
    {
        if (GameFiles() is not { } files)
        {
            return;
        }
        var fitting = Painted(new Replaced(files, file, Bmp(ViewRight - ViewLeft, ViewBottom - ViewTop)), kind, set);
        var wide = Painted(new Replaced(files, file, Bmp(520, 420)), kind, set);
        AssertSameOutsideTheView(fitting, wide, file);
        Assert.Equal(Solid, Pixel(wide, ViewRight - 1, 100));
        Assert.Equal(Solid, Pixel(wide, ViewLeft, 100));
    }

    private static void AssertSameOutsideTheView(Framebuffer expected, Framebuffer actual, string file)
    {
        for (var y = 0; y < expected.Height; y++)
        {
            for (var x = 0; x < expected.Width; x++)
            {
                if (x is >= ViewLeft and < ViewRight && y is >= ViewTop and < ViewBottom)
                {
                    continue;
                }
                Assert.True(Pixel(expected, x, y) == Pixel(actual, x, y), $"{file}: the pixel at ({x}, {y}) outside the view changed");
            }
        }
    }

    private static Framebuffer Painted(IGameFiles files, ScreenKind kind, int set)
    {
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false });
        var picture = new Framebuffer(640, 480);
        painter.Screen(new ScreenFrameBuffer().Frame(kind, set, 0, []), new FramebufferCanvas(picture), 1, null, []);
        return picture;
    }

    private static (byte R, byte G, byte B) Pixel(Framebuffer picture, int x, int y)
    {
        var at = ((y * picture.Width) + x) * 4;
        return (picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]);
    }

    // a 24-bit BMP of one colour, rows bottom up and padded to 4 bytes, as the game's pictures are stored
    private static byte[] Bmp(int width, int height)
    {
        var stride = ((width * 3) + 3) & ~3;
        var bytes = new byte[54 + (stride * height)];
        void Int(int at, int value) => BitConverter.TryWriteBytes(bytes.AsSpan(at, 4), value);
        (bytes[0], bytes[1]) = ((byte)'B', (byte)'M');
        Int(2, bytes.Length);
        Int(10, 54);
        Int(14, 40);
        Int(18, width);
        Int(22, height);
        (bytes[26], bytes[28]) = (1, 24);
        Int(34, stride * height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var at = 54 + (y * stride) + (x * 3);
                (bytes[at], bytes[at + 1], bytes[at + 2]) = (Solid.B, Solid.G, Solid.R);
            }
        }
        return bytes;
    }

    // the game's files with one picture replaced (a translated game's own picture)
    private sealed class Replaced(IGameFiles files, string name, byte[] bytes) : IGameFiles
    {
        public bool Exists(string path) => Is(path) || files.Exists(path);

        public byte[] Read(string path) => Is(path) ? bytes : files.Read(path);

        private bool Is(string path) => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase);
    }

    private static IGameFiles? GameFiles()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the town's pictures need WW_GAME_DIR");
            return null;
        }
        return new DirectoryGameFiles(game);
    }
}

using System.Buffers.Binary;
using System.Text;
using WW.Content.Text;
using WW.Content.Textures;
using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Localization;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// A language pack's pictures (rewrite/packaging/the project's design notes): the converter places a keyboard-coded translation's changed
/// 24-bit pictures as <c>textures/NAME.png</c> (identical ones skipped, others named in CONVERTED.txt), the pack check reads them as a mod's, and the chosen
/// pack's picture is drawn in place of the game's: the options book's graphics page differs from the English only where the picture was changed, the game's own
/// picture through the pack draws the English exactly, and without the pack nothing changes. Made-up pictures and texts, or a picture made from the game copy's
/// own and changed in a rectangle (never written to the repository).
/// </summary>
// new: not in the original; tests TranslationPictures, KeyboardTranslation's pictures, LanguageOverlay.Pictures and PicturesOverFiles
[Collection("tours")]
public sealed class TranslatedPictureTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ww-pictures-" + Guid.NewGuid().ToString("N"));

    // the rectangle the test redraws in the graphics page (its pixels from the top-left)
    private const int Left = 40, Top = 20, Width = 30, Height = 12;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void TheConverterPlacesTheTranslationsChangedPicturesAndNamesTheRest()
    {
        var (game, coded) = (Path.Combine(_root, "game"), Path.Combine(_root, "coded"));
        Strings(game, "Hello");
        Strings(coded, "Ghbdtn");
        // a page masked by no skin, a button the classic skin loads masked (pure green see-through), one the same as the game's, an 8-bit one, another file
        Bitmap(game, "config/cfg_gfx.bmp", 24, (x, y) => (10, 20, 30));
        Bitmap(coded, "config/cfg_gfx.bmp", 24, (x, y) => x < 2 ? (200, 100, 50) : (10, 20, 30));
        Bitmap(game, "config/slider.bmp", 24, (x, y) => (1, 2, 3));
        Bitmap(coded, "config/slider.bmp", 24, (x, y) => x == 0 ? (0, 255, 0) : (9, 9, 9));
        Bitmap(game, "config/next_up.bmp", 24, (x, y) => (5, 5, 5));
        Bitmap(coded, "config/next_up.bmp", 24, (x, y) => (5, 5, 5));
        Bitmap(game, "awrd000.bmp", 8, (x, y) => (0, 0, 0));
        Bitmap(coded, "awrd000.bmp", 8, (x, y) => (1, 1, 1));
        File.WriteAllBytes(Path.Combine(game, "palmdrop.p16"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(coded, "palmdrop.p16"), [3, 2, 1]);
        var table = Path.Combine(_root, "table.txt");
        File.WriteAllText(table, "п = G\r\nр = h\r\nи = b\r\nв = d\r\nе = t\r\nт = n\r\n", Encoding.UTF8);
        var pack = Path.Combine(_root, "pack");
        var output = new StringWriter();
        Assert.Equal(KeyboardTranslation.Written, KeyboardTranslation.Run(coded, new FolderGameFiles(game), table, null, pack, "ru", output));
        Assert.Contains("Pictures: 2 placed in the pack (textures/), 1 the same as the game's (skipped), 1 changed but not placed (awrd000.bmp).", output.ToString(),
            StringComparison.Ordinal);
        var (w, h, rgba) = PngReader.Read(File.ReadAllBytes(Path.Combine(pack, "textures", "config", "cfg_gfx.png")));
        Assert.Equal((4, 3), (w, h));
        Assert.Equal<byte>([200, 100, 50, 255, 200, 100, 50, 255, 10, 20, 30, 255], rgba[..12]);       // the translation's pixels as drawn
        var button = PngReader.Read(File.ReadAllBytes(Path.Combine(pack, "textures", "config", "slider.png"))).Rgba;
        Assert.Equal<byte>([0, 0, 0, 0, 9, 9, 9, 255], button[..8]);                                    // see-through where the game's masked load is
        Assert.False(File.Exists(Path.Combine(pack, "textures", "config", "next_up.png")));
        var note = File.ReadAllText(Path.Combine(pack, KeyboardTranslation.Note));
        Assert.Contains("config/cfg_gfx.bmp\ttextures/config/cfg_gfx.png\n", note, StringComparison.Ordinal);
        Assert.Contains("awrd000.bmp\tnot a 24-bit bitmap", note, StringComparison.Ordinal);
        Assert.Contains("\npalmdrop.p16\n", note, StringComparison.Ordinal);
        Assert.DoesNotContain("D6STRING", note, StringComparison.OrdinalIgnoreCase);                    // the texts it read are converted, not listed
        // the pack: textures among its capabilities (read from its files), its pictures checked whole against the game's names
        var read = Pack.Read(pack, ProductVersion.Text);
        Assert.True(read.Usable);
        Assert.Contains("textures", read.Manifest!.Capabilities);
        output = new StringWriter();
        Assert.NotEqual(PackCheck.Refused, PackCheck.Run(pack, ProductVersion.Text, output, game: new FolderGameFiles(game)));
        Assert.DoesNotContain("textures/", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ALanguagePacksPicturesAreCheckedAsAModsAre()
    {
        var game = Path.Combine(_root, "game");
        Bitmap(game, "config/cfg_gfx.bmp", 24, (x, y) => (1, 1, 1));
        var pack = Path.Combine(_root, "pack");
        Directory.CreateDirectory(Path.Combine(pack, "text", "ru"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), "{ \"language\": \"ru\", \"name\": \"t\" }");
        File.WriteAllText(Path.Combine(pack, "text", "ru", "strings.ftl"), "str-1 = Привет\n");
        Directory.CreateDirectory(Path.Combine(pack, "textures", "config"));
        File.WriteAllBytes(Path.Combine(pack, "textures", "config", "cfg_gfx.png"), PngWriter.Encode(2, 2, new byte[16]));
        File.WriteAllBytes(Path.Combine(pack, "textures", "nothing.png"), PngWriter.Encode(1, 1, new byte[4]));
        var output = new StringWriter();
        Assert.Equal(PackCheck.Warnings, PackCheck.Run(pack, ProductVersion.Text, output, game: new FolderGameFiles(game)));
        Assert.Contains("textures/nothing.png: the game has no picture named nothing: nothing shows it", output.ToString(), StringComparison.Ordinal);
        File.WriteAllBytes(Path.Combine(pack, "textures", "nothing.png"), [1, 2, 3, 4]);
        Assert.Equal(PackCheck.Refused, PackCheck.Run(pack, ProductVersion.Text, new StringWriter()));
    }

    [Fact]
    public void TheChosenPacksPictureIsDrawnInPlaceOfTheGamesOnly()
    {
        if (TestSettings.ExistingGameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: the translated graphics page needs the game folder (WW_GAME_DIR)");
            return;
        }
        var files = new DirectoryGameFiles(folder);
        const string Page = "config/cfg_gfx.bmp";
        var english = Draw(files, null);
        // the game's own picture through a pack: the same pixels as the English (no colour changes on the way)
        var same = Draw(files, MakePack("same", files.Read(Page), files));
        Assert.Equal(english, same);
        // the picture changed in a rectangle (made from the game copy's own, here only): the page differs only there
        var changed = files.Read(Page);
        Redraw(changed);
        var translated = Draw(files, MakePack("changed", changed, files));
        if (Environment.GetEnvironmentVariable("WW_PICTURE_RENDERS") is { Length: > 0 } renders)
        {
            // for judging: the page before (the English) and with the pack's changed picture
            Directory.CreateDirectory(renders);
            File.WriteAllBytes(Path.Combine(renders, "options-graphics-before.png"), PngWriter.EncodeRgba(1280, 960, english));
            File.WriteAllBytes(Path.Combine(renders, "options-graphics-after.png"), PngWriter.EncodeRgba(1280, 960, translated));
        }
        var (count, box) = Difference(english, translated);
        Console.WriteLine($"the pack's picture changes {count} pixels in {box}");
        Assert.True(count > 0, "the pack's picture is drawn");
        // the picture is drawn at twice its size in the 1280 x 960 picture: the changed rectangle covers at most its doubled size (a pixel's edge either side)
        Assert.True(box.Right - box.Left <= (2 * Width) + 2 && box.Bottom - box.Top <= (2 * Height) + 2, $"the difference spans {box}");
        // without the pack the page is the English as before
        Assert.Equal(english, Draw(files, null));
    }

    // a language pack of one text and the graphics page's picture (its bytes a bitmap of the game's format), loaded as the program loads it
    private LanguageOverlay MakePack(string name, byte[] bitmap, IGameFiles game)
    {
        var pack = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(pack, "text", "ru"));
        Directory.CreateDirectory(Path.Combine(pack, "textures", "config"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), "{ \"language\": \"ru\", \"name\": \"" + name + "\" }");
        File.WriteAllText(Path.Combine(pack, "text", "ru", "strings.ftl"), "str-1 = Привет\n");
        var image = InterfaceAssets.TrueColourPicture(bitmap, "page", null)!;
        File.WriteAllBytes(Path.Combine(pack, "textures", "config", "cfg_gfx.png"), PngWriter.EncodeRgba(image.Width, image.Height, image.Rgba.ToArray()));
        var overlay = LanguageOverlay.Load(Pack.Read(pack, ProductVersion.Text), game, _ => { });
        Assert.NotNull(overlay);
        Assert.Single(overlay.Pictures);
        return overlay;
    }

    // the options book's graphics page at 1280 x 960 in the original lettering, with a pack's pictures or none (the texts stay English: the page's words
    // are drawn by the painter given no language, so only the pictures differ)
    private static byte[] Draw(DirectoryGameFiles files, LanguageOverlay? pack)
    {
        var shown = pack?.Over(files) ?? files;
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(shown)) { Report = false })
        {
            TextMode = TextMode.Original, Written = [], TooltipDelayMs = 0,
        };
        var stop = ScreenTour.Options(shown).First(s => s.Name == "options-graphics");
        var picture = new Framebuffer(1280, 960);
        painter.Screen(stop.Frame, new FramebufferCanvas(picture), 1, null, stop.Members, stop.Values);
        return picture.Rgba;
    }

    // how many pixels differ and the box they lie in
    private static (int Count, (int Left, int Top, int Right, int Bottom) Box) Difference(byte[] a, byte[] b)
    {
        var (count, left, top, right, bottom) = (0, int.MaxValue, int.MaxValue, -1, -1);
        for (var i = 0; i < a.Length; i += 4)
        {
            if (a.AsSpan(i, 4).SequenceEqual(b.AsSpan(i, 4)))
            {
                continue;
            }
            var (x, y) = (i / 4 % 1280, i / 4 / 1280);
            (count, left, top, right, bottom) = (count + 1, Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
        }
        return (count, (left, top, right, bottom));
    }

    // a 24-bit bitmap's rectangle (Left, Top, Width, Height) painted in a colour none of it has
    private static void Redraw(byte[] bitmap)
    {
        var (start, width, height) = (BinaryPrimitives.ReadInt32LittleEndian(bitmap.AsSpan(10)), BinaryPrimitives.ReadInt32LittleEndian(bitmap.AsSpan(18)),
            BinaryPrimitives.ReadInt32LittleEndian(bitmap.AsSpan(22)));
        var stride = ((width * 3) + 3) & ~3;
        for (var y = Top; y < Top + Height; y++)
        {
            for (var x = Left; x < Left + Width; x++)
            {
                var at = start + (stride * (height - 1 - y)) + (3 * x);
                (bitmap[at], bitmap[at + 1], bitmap[at + 2]) = (3, 250, 251);
            }
        }
    }

    // a made-up 4 x 3 bitmap of 24 bits (or of 8, through a colour table of one colour) whose pixels the function gives (red, green, blue)
    private static void Bitmap(string folder, string path, int bits, Func<int, int, (int R, int G, int B)> colour)
    {
        const int W = 4, H = 3;
        var table = bits == 8 ? 4 * 256 : 0;
        var stride = ((W * (bits / 8)) + 3) & ~3;
        var start = 54 + table;
        var bytes = new byte[start + (stride * H)];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), start);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), W);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), H);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(28), (ushort)bits);
        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                var (r, g, b) = colour(x, y);
                if (bits == 8)
                {
                    (bytes[54], bytes[55], bytes[56]) = ((byte)b, (byte)g, (byte)r);
                    continue;
                }
                var at = start + (stride * (H - 1 - y)) + (3 * x);
                (bytes[at], bytes[at + 1], bytes[at + 2]) = ((byte)b, (byte)g, (byte)r);
            }
        }
        var full = Path.Combine(folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
    }

    // D6STRING.DAT of one text (number 1): a count, (number, offset) pairs, the zero-ended texts
    private static void Strings(string folder, string text)
    {
        Directory.CreateDirectory(folder);
        var bytes = new List<byte>(BitConverter.GetBytes(1));
        bytes.AddRange(BitConverter.GetBytes(1));
        bytes.AddRange(BitConverter.GetBytes(12));
        bytes.AddRange(Encoding.Latin1.GetBytes(text));
        bytes.Add(0);
        File.WriteAllBytes(Path.Combine(folder, TextReaders.StringFile), [.. bytes]);
    }
}

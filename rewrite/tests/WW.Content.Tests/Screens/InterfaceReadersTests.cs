using System.Text;
using WW.Content.Screens;
using WW.Content.Text;

namespace WW.Content.Tests.Screens;

/// <summary>
/// The readers of the interface's files: the 24-bit and 8-bit pictures with the masked loads' colour, the fonts' glyphs, the pointers' descriptions and the
/// town's panorama movie; on made-up files, then on every such file of the game folder.
/// </summary>
// new: tests of RgbPictureReader, FontGlyphReader, PointerReader, TownPanorama; replaces nothing in the original
public sealed class InterfaceReadersTests
{
    /// <summary>A 2 x 2 24-bit picture: rows come top first, the padding is skipped, the mask's green is see-through and black stays opaque.</summary>
    [Fact]
    public void TwentyFourBitRowsComeTopFirstAndTheMaskIsSeeThrough()
    {
        // rows of 2 pixels (6 bytes) padded to 8; the file's first row is the bottom one; pixels are blue, green, red
        var file = Bitmap(24, 2, 2, [], [0, 0, 0, 0, 255, 0, 0, 0, /* bottom: black, green */ 255, 0, 0, 0, 0, 255, 0, 0 /* top: blue, red */]);

        var masked = RgbPictureReader.Read(file, "test", RgbPictureReader.Green);
        var plain = RgbPictureReader.Read(file, "test");

        Assert.Equal((2, 2), (masked.Width, masked.Height));
        Assert.Equal([0, 0, 255, 255, 255, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 0], masked.Rgba);
        Assert.Equal(255, plain.Rgba[15]);                   // without a mask the green pixel is opaque
    }

    /// <summary>An 8-bit picture takes its colours from its own table (the pointers').</summary>
    [Fact]
    public void EightBitPicturesTakeTheirTablesColours()
    {
        byte[] table = [0, 255, 0, 0, /* index 0: green */ 10, 20, 30, 0 /* index 1: (30, 20, 10) */];
        var file = Bitmap(8, 2, 1, table, [1, 0, 0, 0]);

        var picture = RgbPictureReader.Read(file, "test", RgbPictureReader.Green);

        Assert.Equal([30, 20, 10, 255, 0, 0, 0, 0], picture.Rgba);
    }

    /// <summary>A font: the header's height, kind and spacing, each glyph's width and its rows of a byte a pixel.</summary>
    [Fact]
    public void AFontsGlyphsAreRowsOfBytes()
    {
        const int height = 2, widest = 3, charBytes = 2 + (widest * height);
        var file = new byte[14 + (128 * charBytes)];
        BitConverter.GetBytes((short)widest).CopyTo(file, 0);
        BitConverter.GetBytes((short)height).CopyTo(file, 2);
        BitConverter.GetBytes((short)1).CopyTo(file, 4);
        BitConverter.GetBytes((short)-1).CopyTo(file, 8);
        BitConverter.GetBytes((short)charBytes).CopyTo(file, 12);
        var a = 14 + ('A' * charBytes);
        BitConverter.GetBytes((short)2).CopyTo(file, a);
        new byte[] { 1, 2, 3, 4 }.CopyTo(file, a + 2);

        var font = FontGlyphReader.Read(file, "test");

        Assert.Equal((FontGlyphKind.Colour, 2, -1), (font.Kind, font.Height, font.Spacing));
        Assert.Equal(2, font.Glyphs['A'].Width);
        Assert.Equal([1, 2, 3, 4], font.Glyphs['A'].Pixels);
        Assert.Equal(0, font.Glyphs['B'].Width);
        Assert.Equal(2 - 1 + (0 - 1), font.Width("AB"));
    }

    /// <summary>A pointer's description: the picture, the pointing pixel, the frames and their times.</summary>
    [Fact]
    public void APointerNamesItsPictureAndFrames()
    {
        var text = "vtarget.bmp\r\n14\r\n14\r\n2\r\n30\r\n30\r\n2\r\n0 60\r\n1 70\r\n\r\n";

        var pointer = PointerReader.Read(Encoding.ASCII.GetBytes(text), "test");

        Assert.Equal(new PointerFile("vtarget.bmp", 14, 14, 30, 30, pointer.Steps), pointer);
        Assert.Equal([(0, 60), (1, 70)], pointer.Steps);
        Assert.Throws<ContentFormatException>(() => PointerReader.Read(Encoding.ASCII.GetBytes("x.bmp\r\n1\r\n"), "short"));
    }

    /// <summary>Every font, every pointer and every 24-bit picture of the game folder reads; every font has its 128 glyphs.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheGamesInterfaceFilesRead()
    {
        foreach (var path in GameFiles.Find("D6FNT*.FNT"))
        {
            Assert.Equal(128, FontGlyphReader.Read(File.ReadAllBytes(path), path).Glyphs.Count);
        }
        foreach (var path in GameFiles.Find("*.ptr"))
        {
            var pointer = PointerReader.Read(File.ReadAllBytes(path), path);
            var picture = Path.Combine(Path.GetDirectoryName(path)!, pointer.Picture);
            Assert.True(File.Exists(picture), $"{path} names {pointer.Picture}");
            var image = RgbPictureReader.Read(File.ReadAllBytes(picture), picture, PointerReader.Key);
            Assert.True(image.Width >= pointer.FrameWidth && image.Height >= pointer.FrameHeight, path);
        }
        var read = 0;
        foreach (var path in GameFiles.Find("*.bmp", recursive: true))
        {
            var bytes = File.ReadAllBytes(path);
            if (RgbPictureReader.IsRgb(bytes) && bytes[28] == 24)
            {
                RgbPictureReader.Read(bytes, path, RgbPictureReader.Green);
                read++;
            }
        }
        Assert.True(GameFiles.Directory is null || read > 1000, $"{read} 24-bit pictures read");
    }

    /// <summary>The towns' panoramas decode: 64 frames of 440 x 374 shown, mostly not black, the last frame differing from the first.</summary>
    [Fact]
    public void TheTownsPanoramasDecode()
    {
        foreach (var path in GameFiles.Find("townhub*.avi", recursive: true))
        {
            var movie = new TownPanorama(File.ReadAllBytes(path), path);
            var first = movie.View(0);
            var last = movie.View(movie.FrameCount - 1);
            Assert.Equal(64, movie.FrameCount);
            Assert.Equal(TownPanorama.ViewWidth * TownPanorama.ViewHeight * 4, first.Length);
            var lit = Enumerable.Range(0, first.Length / 4).Count(i => first[4 * i] + first[(4 * i) + 1] + first[(4 * i) + 2] > 60);
            Assert.True(lit > first.Length / 4 * 3 / 4, $"{path}: {lit} lit pixels");
            Assert.NotEqual(first, last);
        }
    }

    // a bitmap file: the 14-byte file header, the 40-byte information header, the colour table, the rows
    private static byte[] Bitmap(short bits, int width, int height, byte[] table, byte[] rows)
    {
        var start = 54 + table.Length;
        var file = new byte[start + rows.Length];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BitConverter.GetBytes(start).CopyTo(file, 10);
        BitConverter.GetBytes(40).CopyTo(file, 14);
        BitConverter.GetBytes(width).CopyTo(file, 18);
        BitConverter.GetBytes(height).CopyTo(file, 22);
        BitConverter.GetBytes(bits).CopyTo(file, 28);
        table.CopyTo(file, 54);
        rows.CopyTo(file, start);
        return file;
    }
}

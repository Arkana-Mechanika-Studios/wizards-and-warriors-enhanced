using WW.Content.Textures;
using WW.TestSupport;

namespace WW.Content.Tests.Textures;

/// <summary>
/// The PNG reader of a mod's pictures: RGBA, RGB with a see-through colour, a 4-bit palette with alpha and
/// 16-bit grey read back to the pixels written, through every row filter; a file that is not a PNG, an interlaced one and one past 8192 pixels a side are
/// refused with why.
/// </summary>
// new: tests PngReader; replaces nothing in the original
public sealed class PngReaderTests
{
    [Fact]
    public void RgbaReadsBackThroughEveryFilter()
    {
        byte[] pixels = [10, 20, 30, 255, 40, 50, 60, 0, 70, 80, 90, 128, 1, 2, 3, 4, 200, 201, 202, 203, 9, 8, 7, 6];
        foreach (var filter in new byte[] { 0, 1, 2, 3, 4 })
        {
            var (w, h, rgba) = PngReader.Read(Png(3, 2, 6, 8, Rows(pixels, 12, 2, 4, filter)));
            Assert.Equal((3, 2), (w, h));
            Assert.Equal(pixels, rgba);
        }
    }

    [Fact]
    public void RgbTakesItsSeeThroughColourFromTrns()
    {
        byte[] pixels = [1, 2, 3, 9, 9, 9];
        var (_, _, rgba) = PngReader.Read(Png(2, 1, 2, 8, Rows(pixels, 6, 1, 3, 0), trns: [0, 9, 0, 9, 0, 9]));
        Assert.Equal(new byte[] { 1, 2, 3, 255, 9, 9, 9, 0 }, rgba);
    }

    [Fact]
    public void AFourBitPaletteTakesItsColoursAndAlpha()
    {
        // two pixels a byte: colours 1 and 0
        var (_, _, rgba) = PngReader.Read(Png(2, 1, 3, 4, [0, 0x10], plte: [5, 6, 7, 50, 60, 70], trns: [0]));
        Assert.Equal(new byte[] { 50, 60, 70, 255, 5, 6, 7, 0 }, rgba);
    }

    [Fact]
    public void SixteenBitGreyKeepsItsHighByte()
    {
        var (_, _, rgba) = PngReader.Read(Png(1, 1, 0, 16, [0, 0xAB, 0xCD]));
        Assert.Equal(new byte[] { 0xAB, 0xAB, 0xAB, 255 }, rgba);
    }

    [Fact]
    public void WhatIsNotAPngThisReaderTakesIsRefusedWithWhy()
    {
        Assert.Equal("it is not a PNG file", Assert.Throws<ContentFormatException>(() => PngReader.Read("BM not a png at all, a bitmap's start............"u8)).Message);
        Assert.Equal("it is interlaced: save it without interlacing",
            Assert.Throws<ContentFormatException>(() => PngReader.Read(Png(1, 1, 6, 8, [0, 1, 2, 3, 4], interlaced: true))).Message);
        Assert.Equal("it is 9000 x 1 pixels: at most 8192 a side", Assert.Throws<ContentFormatException>(() => PngReader.Header(Png(9000, 1, 6, 8, [0]))).Message);
        Assert.StartsWith("its pixels cannot be read", Assert.Throws<ContentFormatException>(() => PngReader.Read(Png(4, 4, 6, 8, [0, 1]))).Message);
    }

    // rows of bytes each with its filter byte, the filter applied (the reader undoes it)
    private static byte[] Rows(byte[] pixels, int stride, int height, int bpp, byte filter)
    {
        var rows = new byte[(stride + 1) * height];
        for (var y = 0; y < height; y++)
        {
            rows[y * (stride + 1)] = filter;
            for (var x = 0; x < stride; x++)
            {
                int a = x >= bpp ? pixels[(y * stride) + x - bpp] : 0, b = y > 0 ? pixels[((y - 1) * stride) + x] : 0;
                var c = x >= bpp && y > 0 ? pixels[((y - 1) * stride) + x - bpp] : 0;
                var p = a + b - c;
                var paeth = Math.Abs(p - a) <= Math.Abs(p - b) && Math.Abs(p - a) <= Math.Abs(p - c) ? a : Math.Abs(p - b) <= Math.Abs(p - c) ? b : c;
                var predicted = filter switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => paeth, _ => 0 };
                rows[(y * (stride + 1)) + 1 + x] = (byte)(pixels[(y * stride) + x] - predicted);
            }
        }
        return rows;
    }

    private static byte[] Png(int width, int height, byte colourType, byte depth, byte[] rows, byte[]? plte = null, byte[]? trns = null, bool interlaced = false) =>
        TestPng.Make(width, height, colourType, depth, rows, plte, trns, interlaced);
}

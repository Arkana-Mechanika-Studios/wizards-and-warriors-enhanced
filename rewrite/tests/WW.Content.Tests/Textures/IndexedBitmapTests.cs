using WW.Content.Terrain;
using WW.Content.Textures;

namespace WW.Content.Tests.Textures;

/// <summary>The 8-bit BMP reader: rows turned top first and their padding skipped, as <c>Bitmap_LoadFromBMP</c> reads them; the terrain's wall pictures at their sizes.</summary>
// new: test of IndexedBitmapReader; replaces nothing in the original
public sealed class IndexedBitmapTests
{
    /// <summary>A 3 x 2 picture: the file's first row is the picture's bottom row, each row padded to 4 bytes.</summary>
    [Fact]
    public void RowsComeTopFirstWithoutPadding()
    {
        const int pixelsAt = 64;
        var file = new byte[pixelsAt + 8];
        BitConverter.GetBytes(pixelsAt).CopyTo(file, 10);
        BitConverter.GetBytes(3).CopyTo(file, 18);
        BitConverter.GetBytes(2).CopyTo(file, 22);
        byte[] bottom = [4, 5, 6, 0xEE], top = [1, 2, 3, 0xEE];
        bottom.CopyTo(file, pixelsAt);
        top.CopyTo(file, pixelsAt + 4);

        var bitmap = IndexedBitmapReader.Parse(file);

        Assert.Equal((3, 2), (bitmap.Width, bitmap.Height));
        Assert.Equal([1, 2, 3, 4, 5, 6], bitmap.Indices.ToArray());
        Assert.Equal(6, bitmap[2, 1]);
    }

    /// <summary>Rows that would run past the file's end are refused.</summary>
    [Fact]
    public void ATruncatedFileIsRefused()
    {
        var file = new byte[70];
        BitConverter.GetBytes(64).CopyTo(file, 10);
        BitConverter.GetBytes(8).CopyTo(file, 18);
        BitConverter.GetBytes(8).CopyTo(file, 22);
        Assert.Throws<ContentFormatException>(() => IndexedBitmapReader.Parse(file));
    }

    /// <summary>The seven wall pictures of the forest and of the jungle read at 128 x 512 (walls) and 128 x 128 (canopies), and their shade tables exist.</summary>
    [Fact]
    public void TheTerrainWallPicturesRead()
    {
        if (GameFiles.Find("SPOKE00.TMR").Count == 0)
        {
            return;
        }
        foreach (var spoke in new[] { 0, 11 })
        {
            for (var slot = 0; slot < TerrainWallFiles.Count; slot++)
            {
                var bitmap = IndexedBitmapReader.Parse(File.ReadAllBytes(Path.Combine(GameFiles.Directory!, TerrainWallFiles.Picture(spoke, slot))));
                var canopy = slot is TerrainWallFiles.TreeCanopy or TerrainWallFiles.CastleCanopy;
                Assert.Equal((128, canopy ? 128 : 512), (bitmap.Width, bitmap.Height));
                Assert.True(File.Exists(Path.Combine(GameFiles.Directory!, TerrainWallFiles.Palette(spoke, slot))));
            }
        }
    }
}

using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

// new: public issue 5. The low bits of a water face can name an ordinary building texture.
public sealed class WaterSurfaceTests
{
    [Theory]
    [InlineData("ttoada", 1202)]
    [InlineData("tsunkenb", 1352)]
    [InlineData("cryptb", 716)]
    public void WaterFacesShareTheAnimatedPictureAndBlendFromOneSide(string name, int count)
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: water surfaces need a game folder");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));
        var building = assets.Building(name)!;
        var picture = assets.Water;
        Assert.Equal((128, 128), (picture.Width, picture.Height));
        var faces = building.ModelBatches.SelectMany(model => model).Where(b => ReferenceEquals(b.Texture, picture)).ToList();
        Assert.Equal(count, faces.Count);
        Assert.All(faces, face => Assert.Equal(MeshStyle.Translucent | MeshStyle.OneSided, face.Style & ~MeshStyle.InteriorOnly));
        Assert.Contains(building.Batches, b => b.Style == MeshStyle.None && !ReferenceEquals(b.Texture, picture));
        var before = picture.Rgba.ToArray();
        assets.AdvanceWater(500);
        Assert.False(before.AsSpan().SequenceEqual(faces[0].Texture.Rgba));
    }

    [Fact]
    public void APartialGameFolderKeepsItsFallbackColourAtEveryStep()
    {
        var fallback = new TextureImage(1, 1, [26, 56, 66, 255]);
        var water = new WaterSurface(fallback);
        Assert.Equal(0, water.Advance(1000));
        Assert.Same(fallback, water.Picture);
    }

    [Fact]
    public void RipplesMoveAcrossTheOtherAxisAndRepeatAfterFourSeconds()
    {
        var pixels = new byte[128 * 128 * 4];
        for (var y = 0; y < 128; y++)
        {
            for (var x = 0; x < 128; x++)
            {
                var at = (y * 128 + x) * 4;
                (pixels[at], pixels[at + 1]) = ((byte)x, (byte)y);
            }
        }
        var water = new WaterSurface(new TextureImage(128, 128, pixels));
        var first = water.Picture.Rgba.ToArray();
        // The quarter turn at x=32 moves y by eight. The opposite turn at y=96 moves x back eight.
        Assert.Equal(8, first[32 * 4 + 1]);
        Assert.Equal(120, first[96 * 128 * 4]);
        Assert.Equal(0, water.Advance(62));
        Assert.Equal(1, water.Advance(63));
        Assert.Equal(16, water.Advance(1000));
        Assert.Equal(8, water.Picture.Rgba[0]);
        Assert.Equal(8, water.Picture.Rgba[1]);
        Assert.Equal(0, water.Advance(4000));
        Assert.Equal(first, water.Picture.Rgba);
    }
}

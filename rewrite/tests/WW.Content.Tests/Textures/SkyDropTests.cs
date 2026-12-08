using WW.Content.Textures;

namespace WW.Content.Tests.Textures;

/// <summary>The sky's panorama band (<c>skydrop.m2k</c>) reads to its exact end, and its colours fall inside the table it says it uses.</summary>
// new: test of the sky band reader against the player's files; replaces nothing in the original
public sealed class SkyDropTests
{
    /// <summary>Every <c>.m2k</c> parses; every pixel's index is below the colours the file says it uses.</summary>
    [Fact]
    public void EverySkyDropParses()
    {
        foreach (var path in GameFiles.Find("*.m2k"))
        {
            var sky = SkyDropReader.Parse(File.ReadAllBytes(path));
            Assert.Equal(sky.Width * sky.Height, sky.Indices.Length);
            Assert.InRange(sky.ColoursUsed, 1, SkyDrop.TableSize);
            foreach (var index in sky.Indices.Span)
            {
                Assert.True(index < sky.ColoursUsed, $"{path}: index {index} past the {sky.ColoursUsed} colours used");
            }
        }
    }

    /// <summary>A file whose size does not fit its width and height is refused.</summary>
    [Fact]
    public void AWrongSizeIsRefused()
    {
        var file = new byte[12 + 4096 + 10];
        BitConverter.GetBytes(4).CopyTo(file, 0);
        BitConverter.GetBytes(2).CopyTo(file, 4);
        Assert.Throws<ContentFormatException>(() => SkyDropReader.Parse(file));
    }
}

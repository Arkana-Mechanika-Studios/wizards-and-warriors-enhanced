using WW.Content.ExeTables;
using WW.Content.Textures;

namespace WW.Content.Tests.ExeTables;

/// <summary>
/// The effect cache's names read from the player's deep6.exe (game copy), and the frame counts of the sets they name: every named set is a file of the game, an
/// animated texture set with frames; the switch's default (item 0x0D) has no name.
/// </summary>
// new: replaces nothing in the original; tests EffectCacheTables (FXC_GetFilename_'s names) and AnimatedTextureHeader (Anim_Load_'s head)
public sealed class EffectCacheTablesTests
{
    private const int NoName = 0x0D;

    /// <summary>The 94 items: 93 names, each an existing <c>efxgfx</c> set with at least one frame; item 0x0D none; the first and last as the switch's cases say.</summary>
    [Fact]
    public void EveryNamedSetIsAGameFileWithFrames()
    {
        var exes = GameFiles.Find("deep6.exe");
        if (exes.Count == 0)
        {
            return;
        }
        var names = EffectCacheTables.FileNames(ExeImage.Open(File.ReadAllBytes(exes[0])));
        Assert.Equal(EffectCacheTables.Items, names.Count);
        Assert.Equal("", names[NoName]);
        Assert.Equal("efxgfx/dragfire.ant", names[0]);
        Assert.Equal("efxgfx/particle/spore.ant", names[EffectCacheTables.Items - 1]);
        foreach (var (name, item) in names.Select((n, i) => (n, i)).Where(p => p.i != NoName))
        {
            var path = Path.Combine(GameFiles.Directory!, name);
            Assert.True(File.Exists(path), $"item {item:X}: {name} is missing");
            var frames = AnimatedTextureHeader.FrameCount(File.ReadAllBytes(path));
            Assert.True(frames > 0, $"item {item:X}: {name} has {frames} frames");
        }
    }

    /// <summary>The head: the plain and the compressed magic both give the word after them; anything else is not a set.</summary>
    [Fact]
    public void TheHeadGivesTheFrameCount()
    {
        Assert.Equal(10, AnimatedTextureHeader.FrameCount([0x20, 0x54, 0x4E, 0x41, 10, 0, 0, 0]));
        Assert.Equal(7, AnimatedTextureHeader.FrameCount([0x20, 0x54, 0x4E, 0x43, 7, 0, 0, 0]));
        Assert.Null(AnimatedTextureHeader.FrameCount([0x20, 0x54, 0x4E, 0x42, 7, 0, 0, 0]));
        Assert.Null(AnimatedTextureHeader.FrameCount([0x20, 0x54, 0x4E]));
    }
}

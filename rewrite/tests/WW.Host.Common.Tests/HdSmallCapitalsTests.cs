using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// The HD text's small capitals in every script (v14e, GitHub issue #1): a font of the original's whose lowercase places hold small capitals (the shop and
/// guild lists, font 54) draws EB Garamond's small capitals; the face has none for Cyrillic, so a Cyrillic small letter is drawn as its capital at the small
/// capitals' height, in a run of its own, never as the plain lowercase. Latin keeps the face's real small capitals; a capital stays a capital.
/// </summary>
// new: v14e; a Russian pack's shop strip showed its lockpick label in lowercase where the English shows "LVL 1 LOCKPICK" in small capitals
public sealed class HdSmallCapitalsTests
{
    [Fact]
    public void ACyrillicSmallLetterIsDrawnAsASmallCapital()
    {
        var font = SmallCapitalsBlocks();
        Assert.True(FontLook.Of(font).SmallCaps, "the test font does not read as small capitals");
        var place = new UiPlacement(1280, 960, 1, UiScaling.Sharp, []);
        LaidLine Laid(string text) => TextLayout.Line(FontSet.Default, "list", font, [(text, (255, 255, 255))],
            new LineFit(20, 100, "Left", 600, (20, 100, 620, 115)), place, false)!;
        var face = FontSet.Default.Of("list")!.Face;
        Assert.InRange(face.SmallCapitalHeight, 0.6f, 0.9f);

        // "Кинжал": the capital К in the capitals' run, "инжал" as the capitals ИНЖАЛ at the small capitals' size, on the same baseline
        var mixed = Laid("Кинжал");
        var capitals = Laid("КИНЖАЛ");
        Assert.Equal(2, mixed.Runs.Count);
        Assert.Equal(capitals.Runs[0].Glyphs.Skip(1), mixed.Runs[1].Glyphs);
        Assert.Equal(capitals.Runs[0].Size * face.SmallCapitalHeight, mixed.Runs[1].Size, 3);
        Assert.Equal(mixed.Runs[0].Baseline, mixed.Runs[1].Baseline);
        Assert.True(mixed.Runs[1].Pens[0] > mixed.Runs[0].Pens[^1], "the small capitals do not follow the capital");
        Assert.True(mixed.Width < capitals.Width, "the small capitals are as wide as capitals");

        // Latin: the face's own small capitals, one run (no capital glyph swapped in)
        var latin = Laid("Dagger");
        Assert.Single(latin.Runs);
        Assert.NotEqual(Laid("DAGGER").Runs[0].Glyphs.Skip(1), latin.Runs[0].Glyphs.Skip(1));
    }

    // a bitmap font of blocks whose capitals stand two rows taller than its small letters: FontLook reads its lowercase places as small capitals
    private static FontImage SmallCapitalsBlocks()
    {
        const int GlyphWidth = 9, Height = 12, Count = 128;
        var stripWidth = Count * (GlyphWidth + 1);
        var rgba = new byte[stripWidth * Height * 4];
        for (var c = 0; c < Count; c++)
        {
            for (var y = char.IsAsciiLetterLower((char)c) ? 4 : 2; y <= 9; y++)
            {
                for (var x = 0; x < GlyphWidth; x++)
                {
                    var at = ((y * stripWidth) + (c * (GlyphWidth + 1)) + x) * 4;
                    (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 255, 255, 255);
                }
            }
        }
        return new FontImage(new TextureImage(stripWidth, Height, rgba), [.. Enumerable.Range(0, Count).Select(c => c * (GlyphWidth + 1))],
            [.. Enumerable.Repeat(GlyphWidth, Count)], Height, 1);
    }
}

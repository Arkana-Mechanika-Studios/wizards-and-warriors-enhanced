using WW.Content.Textures;

namespace WW.Content.Tests.Textures;

/// <summary>
/// Parses every <c>.p16</c> shade table and <c>.pal</c> palette, and checks the SDK's claim about how shade rows are computed
/// (<c>row s = base colour x (s + 1) / 32</c>, which is also what the original's Pal16_Calculate does) against the real files.
/// </summary>
// new: test of the shade table / palette readers against the player's files; replaces nothing in the original
public sealed class ShadeTableTests
{
    /// <summary>Every <c>.p16</c> in the game folder (recursive) is exactly one table.</summary>
    [Fact]
    public void EveryP16Parses()
    {
        foreach (var path in GameFiles.Find("*.p16", recursive: true))
        {
            Assert.Equal(ShadeTable.Rows * ShadeTable.Columns, ShadeTableReader.Parse(File.ReadAllBytes(path)).Rgb565.Length);
        }
    }

    /// <summary>The default palette files have the size the original reads (0x2300) and the base colours are 6-bit-ish VGA values or 8-bit.</summary>
    [Fact]
    public void EveryPalParses()
    {
        foreach (var path in GameFiles.Find("*.pal"))
        {
            var palette = GamePaletteReader.Parse(File.ReadAllBytes(path));
            Assert.Equal(768, palette.BaseColors.Length);
            Assert.Equal(8192, palette.ShadeLookup.Length);
        }
    }

    /// <summary>
    /// The shade rows of every .p16 follow the formula (each of the 256 colours has a base colour that reproduces all 32 rows),
    /// except the hand-made gradients of water and particle effects, which fit it only in part.
    /// </summary>
    [Fact]
    public void P16RowsFollowTheEngineFormulaExceptHandMadeGradients()
    {
        foreach (var path in GameFiles.Find("*.p16", recursive: true))
        {
            var table = ShadeTableReader.Parse(File.ReadAllBytes(path));
            var handMade = path.Contains("particle", StringComparison.OrdinalIgnoreCase) || path.EndsWith("water.p16", StringComparison.OrdinalIgnoreCase);
            var misfits = Enumerable.Range(0, 256).Count(i => !FitsEveryChannel(table, i, (c, s) => c * (s + 1) / 32));
            Assert.True(handMade ? misfits > 0 : misfits == 0, $"{path}: {misfits} colours do not fit the formula");
        }
    }

    /// <summary>
    /// Palettes inside .twd files: every colour fits either the engine formula or the variant <c>base x s / 32</c> (row 0 black);
    /// the SDK says 43 of 435 palettes use the variant.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void WadPalettesFitTheFormulaOrItsVariant()
    {
        foreach (var path in GameFiles.Find("*.twd"))
        {
            foreach (var table in TextureWadReader.Parse(File.ReadAllBytes(path)).Palettes)
            {
                for (var i = 0; i < ShadeTable.Columns; i++)
                {
                    Assert.True(
                        FitsEveryChannel(table, i, (c, s) => c * (s + 1) / 32) || FitsEveryChannel(table, i, (c, s) => c * s / 32),
                        $"{path}: colour {i} fits neither formula");
                }
            }
        }
    }

    /// <summary>True when one base value per channel (0..255) reproduces the 32 stored rows of colour <paramref name="index"/>.</summary>
    private static bool FitsEveryChannel(ShadeTable table, int index, Func<int, int, int> shadeOf)
    {
        // RGB565 channel extractors and the shifts that truncate an 8-bit value to that channel
        return ChannelFits(table, index, 11, 0x1F, 3, shadeOf)
            && ChannelFits(table, index, 5, 0x3F, 2, shadeOf)
            && ChannelFits(table, index, 0, 0x1F, 3, shadeOf);
    }

    private static bool ChannelFits(ShadeTable table, int index, int shift, int mask, int truncate, Func<int, int, int> shadeOf)
    {
        for (var c = 0; c < 256; c++)
        {
            var fits = true;
            for (var s = 0; s < ShadeTable.Rows && fits; s++)
            {
                fits = shadeOf(c, s) >> truncate == ((table.Color(s, index) >> shift) & mask);
            }
            if (fits)
            {
                return true;
            }
        }
        return false;
    }
}

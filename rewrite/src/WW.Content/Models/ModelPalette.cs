namespace WW.Content.Models;

/// <summary>How a model stores its palette (the byte after the file header).</summary>
// orig: Model_Read_ (model.c) the palette-type switch
public enum ModelPaletteKind
{
    /// <summary>32 shade rows of 256 RGB565 colours (row 31 = full brightness). Almost every model.</summary>
    Shaded16 = 0,

    /// <summary>256 RGB888 colours, remapped into a shared reduced palette at load (the player-character models).</summary>
    Rgb24 = 1,

    /// <summary>The 64-byte name of a shared palette file in <c>models/refpal/</c>; no retail model uses it.</summary>
    Shared = 2,

    /// <summary>Same layout and handling as <see cref="Shaded16"/>. UNCERTAIN: why a second number exists; no retail model uses it.</summary>
    Shaded16Alternate = 3,
}

/// <summary>
/// A model's palette as stored. Exactly one of the three contents is filled, by <see cref="Kind"/>. At load the original
/// forces colour 0 of every shade row to black (transparent on masked polygons) and applies the gamma setting; neither is
/// applied here.
/// </summary>
/// <param name="Kind">Storage kind.</param>
/// <param name="Shades">For the shaded kinds: 32 x 256 RGB565 colours, row-major by shade (index = shade * 256 + colour); else empty.</param>
/// <param name="Colors">For <see cref="ModelPaletteKind.Rgb24"/>: 256 x (r, g, b) bytes; colour 0 is the key colour; else empty.</param>
/// <param name="SharedName">For <see cref="ModelPaletteKind.Shared"/>: the palette file name; else empty.</param>
// orig: Model_Read_ (model.c) palette block
public sealed record ModelPalette(ModelPaletteKind Kind, IReadOnlyList<ushort> Shades, IReadOnlyList<byte> Colors, string SharedName)
{
    /// <summary>Number of shade rows of the shaded kinds.</summary>
    public const int ShadeRows = 32;

    /// <summary>Colours per palette row.</summary>
    public const int ColorCount = 256;
}

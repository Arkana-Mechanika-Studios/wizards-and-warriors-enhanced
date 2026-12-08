using System.Globalization;
using WW.Content.Models;

namespace WW.Runner.Assets;

/// <summary>
/// A model dressed in overlays (a member's likeness, beard and the costumes of what it wears), named for a host as the model's file with the overlays'
/// numbers after a <c>#</c> (<c>models/pc/HM.mdl#30.29.4</c>), so a dressed model is one more model to the scene's model table and the renderers.
/// </summary>
// orig: Model_AddOverlay_, Model_DoneOverlays_, Model_PaintOverlay_ (model.c); SetPCCostume_ and PCMSetCostume_ lay them
public static class ModelCostume
{
    private const char Mark = '#', Separator = '.';

    /// <summary>The likeness's base overlay: its colours become the model's own (a human's likeness 7 and 8).</summary>
    // orig: Model_AddOverlay_ (model.c): overlay 0x1E's palette is read into the first slot of the palettes to reduce (the model's own)
    public const int BaseOverlay = 0x1E;

    /// <summary>The name of <paramref name="file"/> dressed in <paramref name="overlays"/> (in the order they are laid); the file itself for none.</summary>
    public static string Name(string file, IReadOnlyList<int> overlays) =>
        overlays.Count == 0 ? file : file + Mark + string.Join(Separator, overlays.Select(o => o.ToString(CultureInfo.InvariantCulture)));

    /// <summary>A model name's file and its overlays (none for a plain file name).</summary>
    public static (string File, IReadOnlyList<int> Overlays) Split(string name)
    {
        var mark = name.IndexOf(Mark, StringComparison.Ordinal);
        return mark < 0 ? (name, []) : (name[..mark], [.. name[(mark + 1)..].Split(Separator).Select(s => int.Parse(s, CultureInfo.InvariantCulture))]);
    }

    /// <summary>
    /// The model's first part's textures as RGBA, at full brightness, with the overlays laid in order: each piece's non-zero indices over its texture, in the
    /// overlay's own colours (a model of 24-bit colours) or the model's (a model of 16-bit shades); <see cref="BaseOverlay"/>'s colours are the model's own.
    /// An overlay the part has none of is passed over, as the original passes it.
    /// </summary>
    /// <remarks>
    /// The original, drawing in 8 bits, reduces the model's colours and the overlays' to one palette (<c>Palmap_Reduce_</c>) and maps every texture into
    /// it; our renderer keeps each texel's own colour.
    /// </remarks>
    // orig: Model_DoneOverlays_ (model.c) for a model whose +0x6CC is 1 (24-bit colours); Model_PaintOverlay_ (model.c) for the rest
    public static TextureImage?[] Dress(Model model, IReadOnlyList<int> overlays, Func<ModelTexture, IReadOnlyList<byte>?, TextureImage> image)
    {
        var part = model.Parts[0];
        var laid = overlays.Select(n => ModelOverlay.Of(part, model.Palette.Kind, n)).OfType<ModelOverlay>().ToList();
        var baseColours = overlays.Contains(BaseOverlay) && ModelOverlay.Of(part, model.Palette.Kind, BaseOverlay) is { Palette.Count: > 0 } likeness ? likeness.Palette : null;
        var textures = part.Textures.Select(t => image(t, baseColours)).ToArray();
        var colour = new byte[4];
        foreach (var overlay in laid)
        {
            foreach (var piece in overlay.Pieces)
            {
                if (piece.Texture >= textures.Length)
                {
                    continue;
                }
                var target = textures[piece.Texture];
                for (var y = 0; y < piece.Height && piece.Y + y < target.Height; y++)
                {
                    for (var x = 0; x < piece.Width && piece.X + x < target.Width; x++)
                    {
                        var index = piece.Pixels[(y * piece.Width) + x];
                        if (index == 0)
                        {
                            continue;
                        }
                        Colour(model.Palette, overlay.Palette, index, colour);
                        colour.CopyTo(target.Rgba, (((piece.Y + y) * target.Width) + piece.X + x) * 4);
                    }
                }
            }
        }
        return textures;
    }

    // an overlay's index in its own colours, or the model's at full brightness
    private static void Colour(ModelPalette palette, IReadOnlyList<byte> own, byte index, byte[] rgba)
    {
        if (own.Count > 0)
        {
            (rgba[0], rgba[1], rgba[2], rgba[3]) = (own[index * 3], own[(index * 3) + 1], own[(index * 3) + 2], 255);
        }
        else if (palette.Shades.Count > 0)
        {
            Rgb565.Write(palette.Shades[((ModelPalette.ShadeRows - 1) * ModelPalette.ColorCount) + index], 255, rgba, 0);
        }
    }
}

namespace WW.Content.Models;

/// <summary>One piece of an overlay: a rectangle of colour indices laid on one texture of the part, index 0 leaving the texture as it is.</summary>
/// <param name="Texture">The texture of the part it is laid on.</param>
/// <param name="X">The first column in the texture.</param>
/// <param name="Y">The first row in the texture.</param>
/// <param name="Width">The rectangle's width.</param>
/// <param name="Height">The rectangle's height.</param>
/// <param name="Pixels">Width x height colour indices, row by row.</param>
// orig: Model_PaintOverlay_ (model.c)
// the piece as it reads it: a byte (the texture), two words (the column and the row), two dwords (the width and the height), the indices
public sealed record OverlayPiece(int Texture, int X, int Y, int Width, int Height, IReadOnlyList<byte> Pixels);

/// <summary>
/// One overlay of a model's part (a costume, a likeness, a beard): the pieces laid on its textures and, in a model of 24-bit colours, the 256 colours its
/// indices name. The overlays of a part are numbered by their place in the part's list (an item's costume byte names one).
/// </summary>
/// <param name="Pieces">The pieces, in the order they are laid.</param>
/// <param name="Palette">For a model of 24-bit colours, 256 x (r, g, b); else empty (the indices are the model's own colours).</param>
// orig: Model_AddOverlay_, Model_PaintOverlay_, Model_DoneOverlays_ (model.c)
// the part's list: its count at +0x10, its offsets in the file at +0x18
public sealed record ModelOverlay(IReadOnlyList<OverlayPiece> Pieces, IReadOnlyList<byte> Palette)
{
    private const int PaletteBytes = 3 * ModelPalette.ColorCount;

    /// <summary>
    /// Overlay <paramref name="number"/> of a part, read from its raw record; null past the part's list (the original lays nothing then). A model of 24-bit
    /// colours (<see cref="ModelPaletteKind.Rgb24"/>) has the overlay's colours after its pieces.
    /// </summary>
    /// <exception cref="ContentFormatException">The record's pieces or palette run past its end.</exception>
    // orig: Model_AddOverlay_ (model.c): nothing for a number not below the count; the palette read after the pieces when the model's +0x6CC is 1
    public static ModelOverlay? Of(ModelPart part, ModelPaletteKind kind, int number)
    {
        if (number < 0 || number >= part.TextureExtras.Count)
        {
            return null;
        }
        var r = new ByteReader(part.TextureExtras[number].ToArray(), "MDL overlay");
        var pieces = new OverlayPiece[r.ReadByte()];
        for (var i = 0; i < pieces.Length; i++)
        {
            var texture = r.ReadByte();
            var x = r.ReadUInt16();
            var y = r.ReadUInt16();
            var width = r.ReadInt32();
            var height = r.ReadInt32();
            if (width < 0 || height < 0 || (long)width * height > r.Remaining)
            {
                throw r.Fail($"overlay {number} piece {i} of {width} x {height} runs past the record");
            }
            pieces[i] = new OverlayPiece(texture, x, y, width, height, r.ReadBytes(width * height));
        }
        if (kind != ModelPaletteKind.Rgb24)
        {
            return new ModelOverlay(pieces, []);
        }
        if (r.Remaining < PaletteBytes)
        {
            throw r.Fail($"overlay {number} has no palette after its pieces");
        }
        return new ModelOverlay(pieces, r.ReadBytes(PaletteBytes));
    }
}

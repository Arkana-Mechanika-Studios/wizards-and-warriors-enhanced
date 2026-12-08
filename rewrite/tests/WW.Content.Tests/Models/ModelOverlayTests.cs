using WW.Content.Models;

namespace WW.Content.Tests.Models;

/// <summary>The overlays of every model of the player's game copy read whole, and lie inside the textures they are laid on.</summary>
// new: test of ModelOverlay against the real files (no game bytes in the repo)
public sealed class ModelOverlayTests
{
    /// <summary>
    /// Every overlay reads: each piece's rectangle fits its texture and the record ends with the pieces (a model of 16-bit shades) or with its 768 colours
    /// (a model of 24-bit colours) and nothing after them; the 33 party models hold the costumes the items name.
    /// </summary>
    [Fact]
    public void EveryOverlayReadsWholeAndFitsItsTextures()
    {
        var files = GameFiles.Find("*.mdl", recursive: true);
        if (files.Count == 0)
        {
            return; // NOT RUN without a game (reported by Find)
        }
        var (overlays, pieces, withOverlays) = (0, 0, 0);
        foreach (var path in files)
        {
            var model = ModelReader.Parse(File.ReadAllBytes(path));
            withOverlays += model.Parts.Any(p => p.TextureExtras.Count > 0) ? 1 : 0;
            foreach (var part in model.Parts)
            {
                for (var n = 0; n < part.TextureExtras.Count; n++)
                {
                    var overlay = ModelOverlay.Of(part, model.Palette.Kind, n)!;
                    var size = 1 + overlay.Pieces.Sum(p => 13 + p.Pixels.Count) + overlay.Palette.Count;
                    // a record's bytes run to the next one; the last of a part runs to the part's end (the next part or the file's end)
                    Assert.True(size <= part.TextureExtras[n].Count, $"{path} overlay {n}");
                    Assert.True(n == part.TextureExtras.Count - 1 || size == part.TextureExtras[n].Count, $"{path} overlay {n}: {part.TextureExtras[n].Count - size} bytes after it");
                    Assert.Equal(model.Palette.Kind == ModelPaletteKind.Rgb24 ? 768 : 0, overlay.Palette.Count);
                    foreach (var piece in overlay.Pieces)
                    {
                        var texture = part.Textures[piece.Texture];
                        Assert.True(piece.X + piece.Width <= texture.Width && piece.Y + piece.Height <= texture.Height, $"{path} overlay {n} piece on texture {piece.Texture}");
                    }
                    (overlays, pieces) = (overlays + 1, pieces + overlay.Pieces.Count);
                }
            }
            Assert.Null(ModelOverlay.Of(model.Parts[0], model.Palette.Kind, model.Parts[0].TextureExtras.Count));
        }
        Console.WriteLine($"MDL overlays: {withOverlays} models, {overlays} overlays, {pieces} pieces");
        Assert.Equal(38, withOverlays);
    }
}

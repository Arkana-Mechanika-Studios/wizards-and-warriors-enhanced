using WW.Content.Textures;

namespace WW.Runner.Assets;

// orig: Card_UpdateLiquid_ (cardctrl.c) uses the last palette row.
internal static class WadPicture
{
    public static TextureImage Of(TextureWad wad, WadTexture texture, Func<WadTexture, TextureImage, TextureImage>? picture)
    {
        const int fullBrightness = 31;
        var palette = wad.Palettes[texture.PaletteIndex];
        var indices = texture.Mips[0].Span;
        var rgba = new byte[texture.Width * texture.Height * 4];
        for (var i = 0; i < indices.Length; i++)
        {
            Rgb565.Write(palette.Color(fullBrightness, indices[i]), 255, rgba, i * 4);
        }
        var image = new TextureImage(texture.Width, texture.Height, rgba);
        return picture?.Invoke(texture, image) ?? image;
    }
}

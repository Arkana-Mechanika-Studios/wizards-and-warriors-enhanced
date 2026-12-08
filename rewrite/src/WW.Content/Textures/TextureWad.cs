using System.Text;

namespace WW.Content.Textures;

/// <summary>One texture of a level's wad: a name, the index of its shade table, and its mip chain of 8-bit pixel indices.</summary>
/// <param name="Name">Library id such as "020522wall-top"; copied by the original but never compared.</param>
/// <param name="NameResidue">Bytes after the name's terminating NUL inside the 64-byte field: stale editor leftovers (for example "bmp"), empty when the name fills the field. Kept so the wad can be written back exactly.</param>
/// <param name="PaletteIndex">Index into <see cref="TextureWad.Palettes"/>.</param>
/// <param name="Width">Width of mip 0 in pixels (128 in every shipped file).</param>
/// <param name="Height">Height of mip 0 (128; one shipped texture has 127).</param>
/// <param name="Mips">Mip 0 first; level k has (Width >> k) x (Height >> k) bytes, row by row. One level when the wad has no mip chain.</param>
// orig: Texlist_LoadBSPWadfile_ (texlist.c)
public sealed record WadTexture(string Name, ReadOnlyMemory<byte> NameResidue, int PaletteIndex, int Width, int Height, IReadOnlyList<ReadOnlyMemory<byte>> Mips);

/// <summary>A level's texture wad (<c>.twd</c>): the shade tables and the textures that pick one each.</summary>
/// <param name="HasMipChain">True for the -666 format with four mip levels per texture (all shipped files).</param>
/// <param name="Palettes">The shade tables of this wad.</param>
/// <param name="Textures">The textures; a BSP face's texinfo indexes this list.</param>
// orig: Texlist_LoadBSPWadfile_ (texlist.c)
public sealed record TextureWad(bool HasMipChain, IReadOnlyList<ShadeTable> Palettes, IReadOnlyList<WadTexture> Textures);

/// <summary>Reads a <c>.twd</c> texture wad.</summary>
// orig: Texlist_LoadBSPWadfile_ (texlist.c)
public static class TextureWadReader
{
    private const int MipChainMarker = -666;
    private const int MipLevels = 4;
    private const int NameBytes = 64;

    // the original's master table limits (code behaviour, not layout), used here only to reject nonsense counts
    private const int MaxPalettes = 512;
    private const int MaxTextures = 1024;

    /// <summary>
    /// Parses a whole file. Layout: optional int32 -666, int32 palette count, int32 texture count, the shade tables,
    /// then per texture name[64], int16 palette, int32 width, int32 height and the mips. The file must end exactly there.
    /// </summary>
    public static TextureWad Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "TWD");
        var first = reader.ReadInt32();
        var hasMips = first == MipChainMarker;
        var paletteCount = hasMips ? reader.ReadInt32() : first;
        var textureCount = reader.ReadInt32();
        if (paletteCount is < 0 or > MaxPalettes || textureCount is < 0 or > MaxTextures)
        {
            throw reader.Fail($"implausible counts: {paletteCount} palettes, {textureCount} textures");
        }

        var palettes = new ShadeTable[paletteCount];
        for (var i = 0; i < palettes.Length; i++)
        {
            palettes[i] = ShadeTable.Read(reader);
        }

        var levels = hasMips ? MipLevels : 1;
        var textures = new WadTexture[textureCount];
        for (var i = 0; i < textures.Length; i++)
        {
            textures[i] = ReadTexture(reader, levels, paletteCount);
        }
        if (reader.Remaining != 0)
        {
            throw reader.Fail($"{reader.Remaining} unexpected bytes after the last texture");
        }
        return new TextureWad(hasMips, palettes, textures);
    }

    private static WadTexture ReadTexture(ByteReader reader, int levels, int paletteCount)
    {
        var nameField = reader.ReadBytes(NameBytes);
        var terminator = Array.IndexOf(nameField, (byte)0);
        var name = Encoding.ASCII.GetString(nameField, 0, terminator < 0 ? NameBytes : terminator);
        ReadOnlyMemory<byte> residue = terminator < 0 ? ReadOnlyMemory<byte>.Empty : nameField.AsMemory(terminator + 1);
        var palette = reader.ReadInt16();
        var width = reader.ReadInt32();
        var height = reader.ReadInt32();
        if (palette < 0 || palette >= paletteCount || width <= 0 || height <= 0 || width > 4096 || height > 4096)
        {
            throw reader.Fail($"texture '{name}': palette {palette} of {paletteCount}, size {width}x{height}");
        }
        var mips = new ReadOnlyMemory<byte>[levels];
        for (var k = 0; k < levels; k++)
        {
            mips[k] = reader.ReadBytes((width >> k) * (height >> k));
        }
        return new WadTexture(name, residue, palette, width, height, mips);
    }
}
